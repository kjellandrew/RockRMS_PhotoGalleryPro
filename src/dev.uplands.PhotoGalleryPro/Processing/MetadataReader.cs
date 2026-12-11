using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using System.Xml;
using System.Xml.Linq;

using SixLabors.ImageSharp;
using SixLabors.ImageSharp.Metadata.Profiles.Exif;
using SixLabors.ImageSharp.Metadata.Profiles.Iptc;

namespace dev.uplands.PhotoGalleryPro.Processing
{
    /// <summary>
    /// What a photo says about itself. Empty fields mean "not found".
    /// </summary>
    internal sealed class PhotoMetadata
    {
        public string Description { get; set; }

        /// <summary>0–5. 0 when absent or rejected (-1).</summary>
        public int Rating { get; set; }

        /// <summary>Lowercase, single-spaced, no commas, no duplicates, at most 50.</summary>
        public List<string> Keywords { get; set; } = new List<string>();

        public DateTime? DateTaken { get; set; }
    }

    /// <summary>
    /// Reads description, rating, keywords and date taken from XMP, then IPTC, then EXIF.
    /// The XMP rules are the v1 gallery's (content.lava parseXmp), now on the server.
    /// Reads headers only; never decodes pixels.
    /// </summary>
    internal static class MetadataReader
    {
        public const int MaxKeywords = 50;
        public const int MaxKeywordLength = 100;

        private static readonly XNamespace NsRdf = "http://www.w3.org/1999/02/22-rdf-syntax-ns#";
        private static readonly XNamespace NsDc = "http://purl.org/dc/elements/1.1/";
        private static readonly XNamespace NsXmp = "http://ns.adobe.com/xap/1.0/";
        private static readonly XNamespace NsPs = "http://ns.adobe.com/photoshop/1.0/";
        private static readonly XNamespace NsExif = "http://ns.adobe.com/exif/1.0/";
        private static readonly XNamespace NsXml = "http://www.w3.org/XML/1998/namespace";
        private static readonly XNamespace NsMicrosoftPhoto = "http://ns.microsoft.com/photo/1.0/";

        private static readonly Regex XmpPacket = new Regex( "<x:x[am]pmeta[\\s\\S]*?</x:x[am]pmeta>", RegexOptions.Compiled );

        // Camera defaults written into EXIF ImageDescription; not a real description.
        private static readonly HashSet<string> CameraDefaultDescriptions = new HashSet<string>( StringComparer.OrdinalIgnoreCase )
        {
            "OLYMPUS DIGITAL CAMERA", "SONY DSC", "DIGITAL CAMERA", "DCIM", "Default", "Untitled", "KODAK Digital Still Camera",
            "Exif_JPEG_PICTURE", "LEICA DIGITAL CAMERA", "Created with GIMP", "SAMSUNG", "MINOLTA DIGITAL CAMERA", "image"
        };

        public static PhotoMetadata Read( string path )
        {
            var result = new PhotoMetadata();

            var xmp = ReadXmp( path );
            IptcProfile iptc = null;
            ExifProfile exif = null;

            try
            {
                using ( var stream = File.OpenRead( path ) )
                {
                    var info = Image.Identify( RenditionBuilder.Configuration, stream );
                    if ( info != null )
                    {
                        iptc = info.Metadata.IptcProfile;
                        exif = info.Metadata.ExifProfile;
                        if ( xmp == null )
                        {
                            xmp = info.Metadata.XmpProfile?.GetDocument();
                        }
                    }
                }
            }
            catch ( Exception )
            {
                // Unreadable headers: whatever XMP was found still counts.
            }

            // Description
            result.Description = FirstNonEmpty(
                XmpText( xmp, NsDc + "description" ),
                XmpText( xmp, NsDc + "title" ),
                XmpText( xmp, NsPs + "Headline" ),
                IptcText( iptc, IptcTag.Caption ),
                IptcText( iptc, IptcTag.Headline ),
                IptcText( iptc, IptcTag.Name ),
                ExifDescription( exif ) );

            // Rating: XMP xmp:Rating (Lightroom, Bridge, cameras; -1 = rejected), then the
            // Windows fields: XMP MicrosoftPhoto:Rating (percent) and EXIF Rating (0–5).
            double rating;
            if ( double.TryParse( XmpText( xmp, NsXmp + "Rating" ), NumberStyles.Float, CultureInfo.InvariantCulture, out rating ) )
            {
                result.Rating = ClampRating( rating );
            }
            else if ( double.TryParse( XmpText( xmp, NsMicrosoftPhoto + "Rating" ), NumberStyles.Float, CultureInfo.InvariantCulture, out rating ) )
            {
                // Windows writes 1, 25, 50, 75, 99 for 1–5 stars.
                result.Rating = rating <= 0 ? 0 : ClampRating( Math.Floor( rating / 25d ) + 1 );
            }
            else
            {
                var exifRating = exif?.GetValue( ExifTag.Rating )?.Value;
                if ( exifRating.HasValue )
                {
                    result.Rating = ClampRating( exifRating.Value );
                }
            }

            // Keywords: XMP dc:subject, then IPTC Keywords
            var keywords = XmpList( xmp, NsDc + "subject" );
            if ( iptc != null )
            {
                keywords = keywords.Concat( iptc.GetValues( IptcTag.Keywords ).Select( v => v.Value ) );
            }

            foreach ( var raw in keywords )
            {
                var keyword = NormalizeKeyword( raw );
                if ( keyword.Length > 0 && keyword.Length <= MaxKeywordLength && !result.Keywords.Contains( keyword ) && result.Keywords.Count < MaxKeywords )
                {
                    result.Keywords.Add( keyword );
                }
            }

            // Date taken
            result.DateTaken =
                ParseExifDate( exif?.GetValue( ExifTag.DateTimeOriginal )?.Value )
                ?? ParseIsoDate( XmpText( xmp, NsExif + "DateTimeOriginal" ) )
                ?? ParseIsoDate( XmpText( xmp, NsPs + "DateCreated" ) )
                ?? ParseIptcDate( IptcText( iptc, IptcTag.CreatedDate ), IptcText( iptc, IptcTag.CreatedTime ) )
                ?? ParseExifDate( exif?.GetValue( ExifTag.DateTimeDigitized )?.Value )
                ?? ParseIsoDate( XmpText( xmp, NsXmp + "CreateDate" ) );

            return result;
        }

        /// <summary>
        /// Keywords are lowercase by policy: commas become spaces, whitespace collapses.
        /// Same rule as v1 (content.lava normalizeKeyword, update.lava).
        /// </summary>
        public static string NormalizeKeyword( string value )
        {
            if ( string.IsNullOrWhiteSpace( value ) )
            {
                return string.Empty;
            }

            return Regex.Replace( value.Replace( ',', ' ' ), "\\s+", " " ).Trim().ToLowerInvariant();
        }

        #region XMP

        /// <summary>
        /// XMP packet from the raw file: first 2 MB, then the last 1 MB (some formats put it at the end).
        /// Same search as v1, which also finds packets ImageSharp does not expose.
        /// </summary>
        private static XDocument ReadXmp( string path )
        {
            try
            {
                const int head = 2 * 1024 * 1024;
                const int tail = 1024 * 1024;

                using ( var stream = File.OpenRead( path ) )
                {
                    var packet = FindPacket( stream, 0, head );
                    if ( packet == null && stream.Length > head )
                    {
                        packet = FindPacket( stream, Math.Max( head, stream.Length - tail ), tail );
                    }

                    if ( packet == null )
                    {
                        return null;
                    }

                    // Untrusted XML: no DTDs, no external resources.
                    var settings = new XmlReaderSettings { DtdProcessing = DtdProcessing.Prohibit, XmlResolver = null };
                    using ( var reader = XmlReader.Create( new StringReader( packet ), settings ) )
                    {
                        return XDocument.Load( reader );
                    }
                }
            }
            catch ( Exception )
            {
                return null;
            }
        }

        private static string FindPacket( Stream stream, long offset, int length )
        {
            stream.Position = offset;
            var buffer = new byte[( int ) Math.Min( length, stream.Length - offset )];
            var read = 0;
            while ( read < buffer.Length )
            {
                var n = stream.Read( buffer, read, buffer.Length - read );
                if ( n == 0 )
                {
                    break;
                }

                read += n;
            }

            var match = XmpPacket.Match( Encoding.UTF8.GetString( buffer, 0, read ) );
            return match.Success ? match.Value : null;
        }

        /// <summary>
        /// Text of an rdf:Alt (x-default first), the first item of an rdf:Bag/Seq, a plain
        /// element, or an attribute on rdf:Description. Same rule as v1's xmpText.
        /// </summary>
        private static string XmpText( XDocument xmp, XName name )
        {
            if ( xmp == null )
            {
                return string.Empty;
            }

            var element = xmp.Descendants( name ).FirstOrDefault();
            if ( element == null )
            {
                var attribute = xmp.Descendants( NsRdf + "Description" )
                    .Select( d => d.Attribute( name ) )
                    .FirstOrDefault( a => a != null );
                return attribute == null ? string.Empty : attribute.Value.Trim();
            }

            var items = element.Descendants( NsRdf + "li" ).ToList();
            if ( items.Count == 0 )
            {
                return element.Value.Trim();
            }

            var preferred = items.FirstOrDefault( li => ( string ) li.Attribute( NsXml + "lang" ) == "x-default" );
            return ( preferred ?? items[0] ).Value.Trim();
        }

        private static IEnumerable<string> XmpList( XDocument xmp, XName name )
        {
            if ( xmp == null )
            {
                return Enumerable.Empty<string>();
            }

            var element = xmp.Descendants( name ).FirstOrDefault();
            return element == null
                ? Enumerable.Empty<string>()
                : element.Descendants( NsRdf + "li" ).Select( li => li.Value ).ToList();
        }

        #endregion

        #region IPTC and EXIF

        private static string IptcText( IptcProfile iptc, IptcTag tag )
        {
            if ( iptc == null )
            {
                return string.Empty;
            }

            var value = iptc.GetValues( tag ).Select( v => v.Value ).FirstOrDefault( v => !string.IsNullOrWhiteSpace( v ) );
            return value == null ? string.Empty : value.Trim();
        }

        private static string ExifDescription( ExifProfile exif )
        {
            var value = exif?.GetValue( ExifTag.ImageDescription )?.Value;
            if ( string.IsNullOrWhiteSpace( value ) )
            {
                return string.Empty;
            }

            value = value.Trim().TrimEnd( '\0' ).Trim();
            return CameraDefaultDescriptions.Contains( value ) ? string.Empty : value;
        }

        #endregion

        #region Dates

        /// <summary>EXIF: "yyyy:MM:dd HH:mm:ss" (camera local time).</summary>
        private static DateTime? ParseExifDate( string value )
        {
            if ( string.IsNullOrWhiteSpace( value ) )
            {
                return null;
            }

            DateTime date;
            return DateTime.TryParseExact( value.Trim().TrimEnd( '\0' ), "yyyy:MM:dd HH:mm:ss", CultureInfo.InvariantCulture, DateTimeStyles.None, out date )
                ? PlausibleDate( date )
                : null;
        }

        /// <summary>XMP: ISO 8601, possibly date only, possibly with an offset (kept as the local clock time).</summary>
        private static DateTime? ParseIsoDate( string value )
        {
            if ( string.IsNullOrWhiteSpace( value ) )
            {
                return null;
            }

            DateTimeOffset withOffset;
            if ( DateTimeOffset.TryParse( value.Trim(), CultureInfo.InvariantCulture, DateTimeStyles.AssumeLocal, out withOffset ) )
            {
                return PlausibleDate( withOffset.DateTime );
            }

            return null;
        }

        /// <summary>IPTC: date "yyyyMMdd", time "HHmmss" with an optional offset.</summary>
        private static DateTime? ParseIptcDate( string date, string time )
        {
            DateTime day;
            if ( string.IsNullOrWhiteSpace( date ) || !DateTime.TryParseExact( date.Trim(), "yyyyMMdd", CultureInfo.InvariantCulture, DateTimeStyles.None, out day ) )
            {
                return null;
            }

            DateTime clock;
            if ( !string.IsNullOrWhiteSpace( time ) && time.Trim().Length >= 6
                && DateTime.TryParseExact( time.Trim().Substring( 0, 6 ), "HHmmss", CultureInfo.InvariantCulture, DateTimeStyles.None, out clock ) )
            {
                day = day.Add( clock.TimeOfDay );
            }

            return PlausibleDate( day );
        }

        private static DateTime? PlausibleDate( DateTime date )
        {
            return date.Year >= 1900 && date <= DateTime.Now.AddDays( 2 ) ? date : ( DateTime? ) null;
        }

        #endregion

        private static int ClampRating( double value )
        {
            return Math.Max( 0, Math.Min( 5, ( int ) Math.Round( value, MidpointRounding.AwayFromZero ) ) );
        }

        private static string FirstNonEmpty( params string[] values )
        {
            return values.FirstOrDefault( v => !string.IsNullOrWhiteSpace( v ) ) ?? string.Empty;
        }
    }
}
