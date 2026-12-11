using System;
using System.IO;
using System.Text;

using Rock.Data;
using Rock.Model;
using Rock.Web.Cache;

namespace dev.uplands.PhotoGalleryPro.Processing
{
    /// <summary>
    /// Writes generated files to the "Photo Gallery Resized" File Type through Rock,
    /// which stores the content with the File Type's storage provider (Azure).
    /// </summary>
    internal static class RenditionStore
    {
        public const string Thumbnail = "thumb";
        public const string MidRes = "mid";

        /// <summary>
        /// Saves a rendition and returns its GUID. When <paramref name="existingGuid"/> names a
        /// resized file of the same format, its content is replaced and the GUID stays the same,
        /// so URLs already in use keep working. Otherwise a new file is created; when the caller
        /// then points the original's Image attribute at it, Rock deletes the old file.
        /// </summary>
        public static Guid Save( BinaryFile original, Guid? existingGuid, string rendition, Rendition data )
        {
            var resizedType = BinaryFileTypeCache.Get( new Guid( SystemGuid.ResizedFileType ) );
            if ( resizedType == null )
            {
                throw new InvalidOperationException( "File Type \"Photo Gallery Resized\" is missing." );
            }

            using ( var rockContext = new RockContext() )
            {
                var service = new BinaryFileService( rockContext );

                BinaryFile file = null;
                if ( existingGuid.HasValue )
                {
                    file = service.Get( existingGuid.Value );

                    // Only ever touch files in the resized type, and only replace like with like:
                    // the file name (and so the blob name) carries the extension.
                    if ( file != null && ( file.BinaryFileTypeId != resizedType.Id || file.MimeType != data.MimeType ) )
                    {
                        file = null;
                    }
                }

                if ( file == null )
                {
                    file = new BinaryFile
                    {
                        BinaryFileTypeId = resizedType.Id,
                        IsTemporary = false,
                        FileName = BuildFileName( original.FileName, rendition, data.Extension ),
                        MimeType = data.MimeType,
                        Description = ( rendition == Thumbnail ? "Thumbnail of " : "Mid-res copy of " ) + original.FileName
                    };
                    service.Add( file );
                }

                file.ContentStream = new MemoryStream( data.Content );
                file.Width = data.Width;
                file.Height = data.Height;

                rockContext.SaveChanges();

                Rock.Attribute.Helper.SaveAttributeValue( file.Id, AttributeCache.Get( new Guid( SystemGuid.SourceAttribute ) ), original.Guid.ToString(), rockContext );
                Rock.Attribute.Helper.SaveAttributeValue( file.Id, AttributeCache.Get( new Guid( SystemGuid.RenditionAttribute ) ), rendition, rockContext );

                return file.Guid;
            }
        }

        /// <summary>
        /// The original's base name reduced to ASCII letters, digits, '-' and '_' (at most 80
        /// characters), then "_thumb" or "_mid" and the rendition's extension. Rock's Azure
        /// provider names the blob "{guid}_{FileName}", so the name only needs to be safe, not unique.
        /// </summary>
        private static string BuildFileName( string originalFileName, string rendition, string extension )
        {
            var baseName = Path.GetFileNameWithoutExtension( originalFileName ?? string.Empty );
            var sb = new StringBuilder();
            foreach ( var c in baseName )
            {
                sb.Append( ( c < 128 && char.IsLetterOrDigit( c ) ) || c == '-' || c == '_' ? c : '-' );
            }

            var clean = sb.ToString().Trim( '-' );
            if ( clean.Length > 80 )
            {
                clean = clean.Substring( 0, 80 );
            }

            if ( clean.Length == 0 )
            {
                clean = "photo";
            }

            return clean + "_" + rendition + extension;
        }
    }
}
