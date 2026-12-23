using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Data.Entity;
using System.Linq;
using System.Net;
using System.Net.Http;
using System.Security.Cryptography;
using System.Text;
using System.Web;
using System.Web.Http;

using Rock;
using Rock.Data;
using Rock.Model;
using Rock.Rest.Filters;
using Rock.Web;
using Rock.Web.Cache;

namespace dev.uplands.PhotoGalleryPro.Rest
{
    /// <summary>
    /// Shared event galleries. An editor turns sharing on for an Event Item Occurrence, usually with
    /// a password (occurrence attributes PgpShareEnabled, PgpSharePassword, PgpShareUntil,
    /// PgpShareUnlisted). With no password the photos are open to anyone who has the link (or finds
    /// the event on the photoshare list, unless it's unlisted).
    /// Guests type the password on the photoshare page (no sign-in); Unlock checks it and sets a
    /// signed cookie for that occurrence. Photos and Download need that cookie. The cookie lasts
    /// 3 days and is signed over the password and end date, so changing either, or turning
    /// sharing off, locks everyone out at once. Wrong passwords are limited per visitor.
    /// Guests get the Large (mid-res, or the original when it is 3840 px or smaller) and Medium
    /// (1920 px) copies, never a larger original.
    /// </summary>
    public partial class PhotoGalleryProController
    {
        /// <summary>System setting: the HMAC key for unlock cookies (made on first use; never leaves the server).</summary>
        private const string ShareKeySetting = "dev_uplands.PhotoGalleryPro.ShareKey";

        /// <summary>System setting: the address of the page with the photoshare shortcode (for Copy link).</summary>
        public const string SharePageSetting = "dev_uplands.PhotoGalleryPro.SharePageUrl";

        private const int ShareUnlockDays = 3;
        private const int ShareMaxTries = 10;
        private static readonly TimeSpan ShareTryWindow = TimeSpan.FromMinutes( 15 );
        private static readonly ConcurrentDictionary<string, ShareTries> _shareTries = new ConcurrentDictionary<string, ShareTries>();
        private static readonly object _shareKeyLock = new object();

        private class ShareTries
        {
            public int Count;
            public DateTime WindowStart;
        }

        private class ShareInfo
        {
            public int OccurrenceId;
            public Guid Guid;
            public string Name;
            public bool Enabled;
            public string Password;
            public DateTime? Until;
            public bool Unlisted;

            public bool IsOpen => Enabled && ( !Until.HasValue || RockDateTime.Today <= Until.Value.Date );

            public bool HasPassword => Password.IsNotNullOrWhiteSpace();
        }

        public class ShareUnlockRequest
        {
            public string Event { get; set; }
            public string Password { get; set; }
        }

        public class ShareSettingsRequest
        {
            public string Event { get; set; }
            public bool Enabled { get; set; }
            public string Password { get; set; }
            public string Until { get; set; }
            public bool Unlisted { get; set; }
        }

        public class SharePhotoRow
        {
            public string ImageGuid { get; set; }
            public string ImageVersion { get; set; }
            public int Width { get; set; }
            public int Height { get; set; }
            public string ThumbGuid { get; set; }
            public string ThumbVersion { get; set; }
            public int ThumbWidth { get; set; }
            public int Rating { get; set; }
            public string Description { get; set; }
            public string DownloadName { get; set; }
            public string Keywords { get; set; }
            public string Audiences { get; set; }
        }

        #region Guests

        /// <summary>Checks an event's password; on success sets the unlock cookie.</summary>
        [HttpPost]
        [System.Web.Http.Route( "Share/Unlock" )]
        [Rock.SystemGuid.RestActionGuid( SystemGuid.ShareUnlockRestAction )]
        public HttpResponseMessage ShareUnlock( [FromBody] ShareUnlockRequest request )
        {
            var occurrenceGuid = ( request?.Event ?? string.Empty ).AsGuidOrNull();
            if ( !occurrenceGuid.HasValue )
            {
                return ShareMessage( HttpStatusCode.BadRequest, "Choose an event." );
            }

            using ( var rockContext = new RockContext() )
            {
                var share = GetShare( rockContext, occurrenceGuid.Value );
                if ( share == null || !share.IsOpen )
                {
                    return ShareMessage( HttpStatusCode.NotFound, "These photos aren't shared any more." );
                }

                if ( !share.HasPassword )
                {
                    return Request.CreateResponse( HttpStatusCode.OK, new { Name = share.Name } );
                }

                var tryKey = ClientAddress() + "|" + share.Guid.ToString( "N" );
                var now = RockDateTime.Now;
                var tries = _shareTries.GetOrAdd( tryKey, _ => new ShareTries { WindowStart = now } );
                lock ( tries )
                {
                    if ( now - tries.WindowStart > ShareTryWindow )
                    {
                        tries.Count = 0;
                        tries.WindowStart = now;
                    }

                    if ( tries.Count >= ShareMaxTries )
                    {
                        return ShareMessage( ( HttpStatusCode ) 429, "Too many tries. Wait 15 minutes, then try again." );
                    }
                }

                var typed = ( request.Password ?? string.Empty ).Trim();
                if ( !string.Equals( typed, share.Password.Trim(), StringComparison.OrdinalIgnoreCase ) )
                {
                    lock ( tries )
                    {
                        tries.Count++;
                    }

                    PruneShareTries( now );
                    return ShareMessage( HttpStatusCode.Forbidden, "That's not the password." );
                }

                _shareTries.TryRemove( tryKey, out _ );

                var expires = now.AddDays( ShareUnlockDays );
                if ( share.Until.HasValue && share.Until.Value.Date.AddDays( 1 ) < expires )
                {
                    expires = share.Until.Value.Date.AddDays( 1 );
                }

                var expiresUtc = expires.ToUniversalTime();
                var stamp = new DateTimeOffset( expiresUtc ).ToUnixTimeSeconds();
                var cookie = new HttpCookie( ShareCookieName( share ), stamp + "." + ShareSignature( share, stamp ) )
                {
                    HttpOnly = true,
                    Secure = HttpContext.Current?.Request.IsSecureConnection == true,
                    Path = "/",
                    Expires = expiresUtc,
                    SameSite = SameSiteMode.Lax
                };
                HttpContext.Current?.Response.Cookies.Add( cookie );

                return Request.CreateResponse( HttpStatusCode.OK, new { Name = share.Name } );
            }
        }

        /// <summary>An unlocked event's photos, in the public gallery's row format (photogallery.js).</summary>
        [HttpGet]
        [System.Web.Http.Route( "Share/Photos" )]
        [Rock.SystemGuid.RestActionGuid( SystemGuid.SharePhotosRestAction )]
        public HttpResponseMessage SharePhotos( [FromUri] string @event )
        {
            var occurrenceGuid = ( @event ?? string.Empty ).AsGuidOrNull();
            if ( !occurrenceGuid.HasValue )
            {
                return ShareMessage( HttpStatusCode.BadRequest, "Choose an event." );
            }

            using ( var rockContext = new RockContext() )
            {
                var share = GetShare( rockContext, occurrenceGuid.Value );
                if ( share == null || !share.IsOpen )
                {
                    return ShareMessage( HttpStatusCode.NotFound, "These photos aren't shared any more." );
                }

                if ( share.HasPassword && !IsShareUnlocked( share ) )
                {
                    return ShareMessage( HttpStatusCode.Unauthorized, "Type the password to see these photos." );
                }

                var rows = rockContext.Database.SqlQuery<SharePhotoRow>( SharePhotosSql, share.OccurrenceId ).ToList();
                var response = Request.CreateResponse( HttpStatusCode.OK, new
                {
                    Name = share.Name,
                    Photos = rows.Select( r => new object[]
                    {
                        r.ImageGuid, r.ImageVersion, r.Width, r.Height, r.ThumbGuid, r.ThumbVersion, r.ThumbWidth,
                        r.Rating, r.Description ?? string.Empty, r.Keywords ?? string.Empty, r.Audiences ?? string.Empty,
                        r.DownloadName ?? "photo.jpg"
                    } )
                } );
                response.Headers.CacheControl = new System.Net.Http.Headers.CacheControlHeaderValue { NoStore = true, Private = true };
                return response;
            }
        }

        /// <summary>
        /// Logs a guest download, then redirects to the size: Large (the mid-res copy, or the original
        /// when it is 3840 px or smaller) or Medium (1920 px, only when the photo is larger).
        /// <paramref name="photo"/> is the photo's thumbnail Guid, the id the guest's page has.
        /// </summary>
        [HttpGet]
        [System.Web.Http.Route( "Share/Download" )]
        [Rock.SystemGuid.RestActionGuid( SystemGuid.ShareDownloadRestAction )]
        public HttpResponseMessage ShareDownload( [FromUri] string @event, [FromUri] string photo, [FromUri] string size = "large" )
        {
            var occurrenceGuid = ( @event ?? string.Empty ).AsGuidOrNull();
            var thumbGuid = ( photo ?? string.Empty ).AsGuidOrNull();
            var channel = InteractionChannelCache.Get( new Guid( SystemGuid.DownloadInteractionChannel ) );
            size = ( size ?? string.Empty ).Trim().ToLowerInvariant();
            if ( !occurrenceGuid.HasValue || !thumbGuid.HasValue || channel == null || ( size != "large" && size != "medium" ) )
            {
                return new HttpResponseMessage( HttpStatusCode.BadRequest );
            }

            using ( var rockContext = new RockContext() )
            {
                var share = GetShare( rockContext, occurrenceGuid.Value );
                if ( share == null || !share.IsOpen )
                {
                    return new HttpResponseMessage( HttpStatusCode.NotFound );
                }

                if ( share.HasPassword && !IsShareUnlocked( share ) )
                {
                    return new HttpResponseMessage( HttpStatusCode.Unauthorized );
                }

                var row = rockContext.Database
                    .SqlQuery<SharePhotoRow>( SharePhotosSql.Replace( "/*ONE*/", "AND th.Guid = @p1" ), share.OccurrenceId, thumbGuid.Value )
                    .FirstOrDefault();
                if ( row == null )
                {
                    return new HttpResponseMessage( HttpStatusCode.NotFound );
                }

                int width = row.Width;
                int height = row.Height;
                int longEdge = Math.Max( width, height );
                string url;
                string label;
                if ( size == "medium" )
                {
                    if ( longEdge <= MediumLongEdge )
                    {
                        return new HttpResponseMessage( HttpStatusCode.NotFound );
                    }

                    label = "Medium";
                    width = ( int ) Math.Round( width * ( double ) MediumLongEdge / longEdge );
                    height = ( int ) Math.Round( height * ( double ) MediumLongEdge / longEdge );
                    url = "/GetImage.ashx?guid=" + row.ImageGuid + "&w=" + MediumLongEdge + "&h=" + MediumLongEdge + "&mode=max";
                }
                else
                {
                    label = "Large";
                    url = "/GetFile.ashx?guid=" + row.ImageGuid + "&attachment=true";
                }

                var originalId = rockContext.Database
                    .SqlQuery<int>( "SELECT TOP 1 bf.[Id] FROM [BinaryFile] bf INNER JOIN [AttributeValue] av ON av.[EntityId] = bf.[Id] INNER JOIN [Attribute] a ON a.[Id] = av.[AttributeId] AND a.[Guid] = @p0 WHERE av.[Value] = @p1",
                        new Guid( SystemGuid.ThumbnailAttribute ), thumbGuid.Value.ToString() )
                    .FirstOrDefault();

                new Rock.Transactions.InteractionTransaction( new Rock.Transactions.InteractionTransactionInfo
                {
                    InteractionChannelId = channel.Id,
                    ComponentEntityId = originalId,
                    ComponentName = row.DownloadName,
                    InteractionOperation = "Download",
                    InteractionSummary = "Shared · " + share.Name + " · " + label + " · " + width + " × " + height,
                    InteractionData = "share:" + size,
                    LogCrawlers = true
                } ).Enqueue();

                var response = new HttpResponseMessage( HttpStatusCode.Redirect );
                response.Headers.Location = new Uri( url, UriKind.Relative );
                response.Headers.CacheControl = new System.Net.Http.Headers.CacheControlHeaderValue { NoStore = true, NoCache = true };
                return response;
            }
        }

        #endregion

        #region Editors

        /// <summary>An occurrence's share settings and the share page address, for the gallery's Share dialog.</summary>
        [HttpGet]
        [Authenticate]
        [System.Web.Http.Route( "Share/Settings" )]
        [Rock.SystemGuid.RestActionGuid( SystemGuid.ShareSettingsRestAction )]
        public IHttpActionResult ShareSettings( [FromUri] string @event )
        {
            var person = GetPerson();
            if ( person == null )
            {
                return StatusCode( HttpStatusCode.Unauthorized );
            }

            if ( !CanUse( person ) )
            {
                return StatusCode( HttpStatusCode.Forbidden );
            }

            var occurrenceGuid = ( @event ?? string.Empty ).AsGuidOrNull();
            using ( var rockContext = new RockContext() )
            {
                var share = occurrenceGuid.HasValue ? GetShare( rockContext, occurrenceGuid.Value ) : null;
                if ( share == null )
                {
                    return NotFound();
                }

                return Ok( ShareSettingsReply( share ) );
            }
        }

        /// <summary>Saves an occurrence's share settings (and the share page address when given).</summary>
        [HttpPost]
        [Authenticate]
        [System.Web.Http.Route( "Share/Settings" )]
        [Rock.SystemGuid.RestActionGuid( SystemGuid.ShareSettingsSaveRestAction )]
        public IHttpActionResult ShareSettingsSave( [FromBody] ShareSettingsRequest request )
        {
            var person = GetPerson();
            if ( person == null )
            {
                return StatusCode( HttpStatusCode.Unauthorized );
            }

            if ( !CanUse( person ) )
            {
                return StatusCode( HttpStatusCode.Forbidden );
            }

            var occurrenceGuid = ( request?.Event ?? string.Empty ).AsGuidOrNull();
            if ( !occurrenceGuid.HasValue )
            {
                return BadRequest( "Choose an event." );
            }

            var password = ( request.Password ?? string.Empty ).Trim();
            if ( password.Length > 0 && password.Length < 4 )
            {
                return BadRequest( "Make the password at least 4 characters, or leave it blank for no password." );
            }

            DateTime? until = null;
            if ( request.Until.IsNotNullOrWhiteSpace() )
            {
                until = request.Until.AsDateTime();
                if ( !until.HasValue )
                {
                    return BadRequest( "The end date isn't a date." );
                }
            }

            using ( var rockContext = new RockContext() )
            {
                var occurrence = new EventItemOccurrenceService( rockContext ).Get( occurrenceGuid.Value );
                if ( occurrence == null )
                {
                    return NotFound();
                }

                occurrence.LoadAttributes( rockContext );
                occurrence.SetAttributeValue( AttributeKey.ShareEnabled, request.Enabled ? "True" : "False" );
                occurrence.SetAttributeValue( AttributeKey.SharePassword, password );
                occurrence.SetAttributeValue( AttributeKey.ShareUntil, until.HasValue ? until.Value.ToString( "yyyy-MM-dd" ) : string.Empty );
                occurrence.SetAttributeValue( AttributeKey.ShareUnlisted, request.Unlisted ? "True" : "False" );
                occurrence.SaveAttributeValues( rockContext );

                return Ok( ShareSettingsReply( GetShare( rockContext, occurrenceGuid.Value ) ) );
            }
        }

        private static object ShareSettingsReply( ShareInfo share )
        {
            return new
            {
                Event = share.Guid.ToString().ToLower(),
                share.Name,
                share.Enabled,
                share.Password,
                Until = share.Until.HasValue ? share.Until.Value.ToString( "yyyy-MM-dd" ) : string.Empty,
                share.Unlisted,
                share.IsOpen,
                PageUrl = SystemSettings.GetValue( SharePageSetting ) ?? string.Empty
            };
        }

        public class SharePageRequest
        {
            /// <summary>The full address of the page with {[ photoshare ]}; blank clears it.</summary>
            public string Url { get; set; }
        }

        /// <summary>Saves the address of the shared photos page (setup page, administrators only).</summary>
        [HttpPost]
        [Authenticate]
        [System.Web.Http.Route( "Setup/SharePage" )]
        [Rock.SystemGuid.RestActionGuid( SystemGuid.SetupSharePageRestAction )]
        public IHttpActionResult SetupSharePage( [FromBody] SharePageRequest request )
        {
            var person = GetPerson();
            if ( person == null )
            {
                return StatusCode( HttpStatusCode.Unauthorized );
            }

            if ( !CanSetup( person ) )
            {
                return StatusCode( HttpStatusCode.Forbidden );
            }

            var url = ( request?.Url ?? string.Empty ).Trim();
            if ( url.Length > 0 )
            {
                Uri uri;
                if ( !Uri.TryCreate( url, UriKind.Absolute, out uri ) || ( uri.Scheme != Uri.UriSchemeHttps && uri.Scheme != Uri.UriSchemeHttp ) )
                {
                    return BadRequest( "Give the full address, starting with https://" );
                }
            }

            SystemSettings.SetValue( SharePageSetting, url );
            return Ok( new { Url = url } );
        }

        #endregion

        #region Helpers

        private static ShareInfo GetShare( RockContext rockContext, Guid occurrenceGuid )
        {
            var occurrence = new EventItemOccurrenceService( rockContext ).Queryable().AsNoTracking()
                .Include( o => o.EventItem )
                .FirstOrDefault( o => o.Guid == occurrenceGuid );
            if ( occurrence == null )
            {
                return null;
            }

            occurrence.LoadAttributes( rockContext );
            return new ShareInfo
            {
                OccurrenceId = occurrence.Id,
                Guid = occurrence.Guid,
                Name = occurrence.EventItem?.Name ?? "Event",
                Enabled = occurrence.GetAttributeValue( AttributeKey.ShareEnabled ).AsBoolean(),
                Password = occurrence.GetAttributeValue( AttributeKey.SharePassword ) ?? string.Empty,
                Until = occurrence.GetAttributeValue( AttributeKey.ShareUntil ).AsDateTime(),
                Unlisted = occurrence.GetAttributeValue( AttributeKey.ShareUnlisted ).AsBoolean()
            };
        }

        private static string ShareCookieName( ShareInfo share )
        {
            return "pgpshare_" + share.Guid.ToString( "N" );
        }

        private static bool IsShareUnlocked( ShareInfo share )
        {
            var cookie = HttpContext.Current?.Request.Cookies[ShareCookieName( share )];
            var parts = ( cookie?.Value ?? string.Empty ).Split( '.' );
            if ( parts.Length != 2 || !long.TryParse( parts[0], out var stamp ) )
            {
                return false;
            }

            if ( DateTimeOffset.FromUnixTimeSeconds( stamp ) < DateTimeOffset.UtcNow )
            {
                return false;
            }

            var expected = Encoding.ASCII.GetBytes( ShareSignature( share, stamp ) );
            var actual = Encoding.ASCII.GetBytes( parts[1] );
            if ( expected.Length != actual.Length )
            {
                return false;
            }

            // Constant-time compare
            int diff = 0;
            for ( int i = 0; i < expected.Length; i++ )
            {
                diff |= expected[i] ^ actual[i];
            }

            return diff == 0;
        }

        /// <summary>HMAC over the occurrence, expiry, password and end date: changing either setting voids old cookies.</summary>
        private static string ShareSignature( ShareInfo share, long stamp )
        {
            var payload = share.Guid.ToString( "N" ) + "|" + stamp + "|" + share.Password.Trim() + "|"
                + ( share.Until.HasValue ? share.Until.Value.ToString( "yyyy-MM-dd" ) : string.Empty );
            using ( var hmac = new HMACSHA256( GetShareKey() ) )
            {
                return Convert.ToBase64String( hmac.ComputeHash( Encoding.UTF8.GetBytes( payload ) ) )
                    .TrimEnd( '=' ).Replace( '+', '-' ).Replace( '/', '_' );
            }
        }

        private static byte[] GetShareKey()
        {
            var value = SystemSettings.GetValue( ShareKeySetting );
            if ( value.IsNullOrWhiteSpace() )
            {
                lock ( _shareKeyLock )
                {
                    value = SystemSettings.GetValue( ShareKeySetting );
                    if ( value.IsNullOrWhiteSpace() )
                    {
                        var bytes = new byte[32];
                        using ( var rng = RandomNumberGenerator.Create() )
                        {
                            rng.GetBytes( bytes );
                        }

                        value = Convert.ToBase64String( bytes );
                        SystemSettings.SetValue( ShareKeySetting, value );
                    }
                }
            }

            return Convert.FromBase64String( value );
        }

        private static string ClientAddress()
        {
            var request = HttpContext.Current?.Request;
            if ( request == null )
            {
                return "unknown";
            }

            return Rock.Utility.WebRequestHelper.GetClientIpAddress( new HttpRequestWrapper( request ) ) ?? request.UserHostAddress ?? "unknown";
        }

        private static void PruneShareTries( DateTime now )
        {
            if ( _shareTries.Count < 5000 )
            {
                return;
            }

            foreach ( var pair in _shareTries.ToList() )
            {
                if ( now - pair.Value.WindowStart > ShareTryWindow )
                {
                    _shareTries.TryRemove( pair.Key, out _ );
                }
            }
        }

        private HttpResponseMessage ShareMessage( HttpStatusCode status, string message )
        {
            return Request.CreateResponse( status, new { Message = message } );
        }

        /// <summary>
        /// The occurrence's photos for guests: live, processed, not flagged (Public No included),
        /// the cover first, then oldest first (date taken, else upload). Image = mid-res copy, else the original
        /// (3840 px or smaller). @p0 = occurrence Id; /*ONE*/ narrows it to one thumbnail Guid.
        /// </summary>
        private static readonly string SharePhotosSql = $@"
DECLARE @FileTypeId int = (SELECT Id FROM BinaryFileType WHERE Guid = '{SystemGuid.ProFileType}');
DECLARE @ResizedTypeId int = (SELECT Id FROM BinaryFileType WHERE Guid = '{SystemGuid.ResizedFileType}');
DECLARE @KeywordsAttributeId int = (SELECT Id FROM Attribute WHERE Guid = '{SystemGuid.KeywordsAttribute}');
DECLARE @AudienceAttributeId int = (SELECT Id FROM Attribute WHERE Guid = '{SystemGuid.AudienceAttribute}');
DECLARE @RatingAttributeId int = (SELECT Id FROM Attribute WHERE Guid = '{SystemGuid.RatingAttribute}');
DECLARE @ThumbAttributeId int = (SELECT Id FROM Attribute WHERE Guid = '{SystemGuid.ThumbnailAttribute}');
DECLARE @MidAttributeId int = (SELECT Id FROM Attribute WHERE Guid = '{SystemGuid.MidResAttribute}');
DECLARE @FlagAttributeId int = (SELECT Id FROM Attribute WHERE Guid = '{SystemGuid.FlagReasonAttribute}');
DECLARE @DateTakenAttributeId int = (SELECT Id FROM Attribute WHERE Guid = '{SystemGuid.DateTakenAttribute}');
DECLARE @KeywordTypeId int = (SELECT TOP 1 TRY_CAST(Value AS int) FROM AttributeQualifier WHERE AttributeId = @KeywordsAttributeId AND [Key] = 'definedtype');
DECLARE @AudienceTypeId int = (SELECT TOP 1 TRY_CAST(Value AS int) FROM AttributeQualifier WHERE AttributeId = @AudienceAttributeId AND [Key] = 'definedtype');
DECLARE @BinaryFileEntityTypeId int = (SELECT Id FROM EntityType WHERE Name = 'Rock.Model.BinaryFile');
DECLARE @OccurrenceEntityTypeId int = (SELECT Id FROM EntityType WHERE Name = 'Rock.Model.EventItemOccurrence');

SELECT LOWER(CAST(img.Guid AS varchar(36))) AS ImageGuid, img.Version AS ImageVersion,
       ISNULL(img.Width, 0) AS Width, ISNULL(img.Height, 0) AS Height,
       LOWER(CAST(th.Guid AS varchar(36))) AS ThumbGuid, FORMAT(th.ModifiedDateTime, 'yyyyMMddHHmmss') AS ThumbVersion,
       ISNULL(th.Width, 0) AS ThumbWidth,
       ISNULL(CAST(TRY_CAST(NULLIF(rt.Value, '') AS decimal(9, 2)) AS int), 0) AS Rating,
       ISNULL(bf.Description, '') AS Description,
       CASE WHEN CHARINDEX('.', ISNULL(bf.FileName, '')) > 1
            THEN LEFT(bf.FileName, LEN(bf.FileName) - CHARINDEX('.', REVERSE(bf.FileName)))
            ELSE ISNULL(NULLIF(bf.FileName, ''), 'photo') END
         + CASE WHEN CHARINDEX('.', ISNULL(img.FileName, '')) > 0 THEN RIGHT(img.FileName, CHARINDEX('.', REVERSE(img.FileName))) ELSE '.jpg' END AS DownloadName,
       ISNULL(STUFF((
           SELECT '|' + dv.Value FROM DefinedValue dv
           WHERE dv.DefinedTypeId = @KeywordTypeId
             AND ',' + LOWER(ISNULL(kw.Value, '')) + ',' LIKE '%,' + LOWER(CAST(dv.Guid AS varchar(36))) + ',%'
           ORDER BY dv.Value
           FOR XML PATH(''), TYPE).value('.', 'nvarchar(max)'), 1, 1, ''), '') AS Keywords,
       ISNULL(STUFF((
           SELECT '|' + dv.Value FROM DefinedValue dv
           WHERE dv.DefinedTypeId = @AudienceTypeId
             AND ',' + LOWER(ISNULL(aud.Value, '')) + ',' LIKE '%,' + LOWER(CAST(dv.Guid AS varchar(36))) + ',%'
           ORDER BY dv.Value
           FOR XML PATH(''), TYPE).value('.', 'nvarchar(max)'), 1, 1, ''), '') AS Audiences
FROM RelatedEntity re
INNER JOIN BinaryFile bf ON bf.Id = re.SourceEntityId
INNER JOIN AttributeValue thv ON thv.AttributeId = @ThumbAttributeId AND thv.EntityId = bf.Id
INNER JOIN BinaryFile th ON th.Guid = TRY_CAST(NULLIF(thv.Value, '') AS uniqueidentifier) AND th.BinaryFileTypeId = @ResizedTypeId
LEFT JOIN AttributeValue mdv ON mdv.AttributeId = @MidAttributeId AND mdv.EntityId = bf.Id
LEFT JOIN BinaryFile md ON md.Guid = TRY_CAST(NULLIF(mdv.Value, '') AS uniqueidentifier) AND md.BinaryFileTypeId = @ResizedTypeId
LEFT JOIN AttributeValue kw ON kw.AttributeId = @KeywordsAttributeId AND kw.EntityId = bf.Id
LEFT JOIN AttributeValue aud ON aud.AttributeId = @AudienceAttributeId AND aud.EntityId = bf.Id
LEFT JOIN AttributeValue rt ON rt.AttributeId = @RatingAttributeId AND rt.EntityId = bf.Id
LEFT JOIN AttributeValue fl ON fl.AttributeId = @FlagAttributeId AND fl.EntityId = bf.Id
LEFT JOIN AttributeValue dtk ON dtk.AttributeId = @DateTakenAttributeId AND dtk.EntityId = bf.Id
CROSS APPLY (
    SELECT CASE WHEN md.Id IS NOT NULL THEN md.Guid ELSE bf.Guid END AS Guid,
           CASE WHEN md.Id IS NOT NULL THEN md.FileName ELSE bf.FileName END AS FileName,
           FORMAT(CASE WHEN md.Id IS NOT NULL THEN md.ModifiedDateTime ELSE bf.ModifiedDateTime END, 'yyyyMMddHHmmss') AS Version,
           CASE WHEN md.Id IS NOT NULL THEN md.Width ELSE bf.Width END AS Width,
           CASE WHEN md.Id IS NOT NULL THEN md.Height ELSE bf.Height END AS Height
) img
WHERE re.SourceEntityTypeId = @BinaryFileEntityTypeId AND re.TargetEntityTypeId = @OccurrenceEntityTypeId
  AND re.TargetEntityId = @p0 AND re.PurposeKey = '{RelatedEntityPurposeKey.EventOccurrence}'
  AND bf.BinaryFileTypeId = @FileTypeId AND bf.IsTemporary = 0
  AND LTRIM(RTRIM(ISNULL(fl.Value, ''))) = ''
  -- No mid-res copy means the original is 3840 px or smaller; never hand out a larger original
  AND (md.Id IS NOT NULL OR (ISNULL(bf.Width, 0) <= 3840 AND ISNULL(bf.Height, 0) <= 3840))
  /*ONE*/
ORDER BY
    -- the event's cover first, then the rest by date taken (else uploaded), oldest first
    CASE WHEN EXISTS (SELECT 1 FROM RelatedEntity ck
                      WHERE ck.SourceEntityTypeId = @BinaryFileEntityTypeId AND ck.SourceEntityId = bf.Id
                        AND ck.TargetEntityTypeId = @OccurrenceEntityTypeId AND ck.TargetEntityId = @p0
                        AND ck.PurposeKey = '{RelatedEntityPurposeKey.EventCover}') THEN 0 ELSE 1 END,
    COALESCE(TRY_CAST(NULLIF(dtk.Value, '') AS datetime2), bf.CreatedDateTime), bf.Id;";

        #endregion
    }
}
