using System;
using System.IO;
using System.Linq;
using System.Net;
using System.Web.Http;

using Rock;
using Rock.Data;
using Rock.Model;
using Rock.Rest.Filters;
using Rock.Web.Cache;

using SixLabors.ImageSharp;

using dev.uplands.PhotoGalleryPro.Processing;

namespace dev.uplands.PhotoGalleryPro.Rest
{
    /// <summary>
    /// Replace a photo's file (after retouching or cropping) and keep its GUID, so every page,
    /// shortcode and field that uses it shows the new version. The browser first uploads the new
    /// file with FileUploader.ashx as a temporary Photo Gallery Pro file; Replace then swaps the
    /// two files' contents: the photo gets the new file, and the temporary file keeps the old one
    /// as a backup (Description "Photo Gallery Pro: replaced version of {guid}"). Rock's Cleanup
    /// job purges the backup about a day later; until then Replace/Undo swaps them back.
    /// The photo keeps its file name (the blob name comes from Guid + FileName), its details and
    /// its rendition GUIDs: it is queued for processing with KeepDetails, so the new file's
    /// metadata is not read. Only like for like (JPEG for JPEG, PNG for PNG), because the
    /// renditions keep their format and so their records.
    /// </summary>
    public partial class PhotoGalleryProController
    {
        private const string ReplacedMarker = "Photo Gallery Pro: replaced version of ";

        public class ReplaceRequest
        {
            /// <summary>The photo's Guid.</summary>
            public string Photo { get; set; }

            /// <summary>The new file: a temporary Photo Gallery Pro file this person just uploaded.</summary>
            public string File { get; set; }
        }

        public class ReplaceUndoRequest
        {
            public string Photo { get; set; }

            /// <summary>The backup Replace returned.</summary>
            public string Backup { get; set; }
        }

        /// <summary>Puts a newly uploaded file in place of a photo's file; returns the backup's Guid for Undo.</summary>
        [HttpPost]
        [Authenticate]
        [System.Web.Http.Route( "Replace" )]
        [Rock.SystemGuid.RestActionGuid( SystemGuid.ReplaceRestAction )]
        public IHttpActionResult Replace( [FromBody] ReplaceRequest request )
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

            var photoGuid = ( request?.Photo ?? string.Empty ).AsGuidOrNull();
            var uploadGuid = ( request?.File ?? string.Empty ).AsGuidOrNull();
            var proType = BinaryFileTypeCache.Get( new Guid( SystemGuid.ProFileType ) );
            if ( !photoGuid.HasValue || !uploadGuid.HasValue || proType == null )
            {
                return BadRequest( "Choose a photo and a file." );
            }

            using ( var rockContext = new RockContext() )
            {
                var service = new BinaryFileService( rockContext );

                // The upload: temporary, in this type, not already a backup, and this person's own.
                var upload = service.Get( uploadGuid.Value );
                var aliasIds = new PersonAliasService( rockContext ).Queryable().Where( a => a.PersonId == person.Id ).Select( a => a.Id ).ToList();
                if ( upload == null || upload.BinaryFileTypeId != proType.Id || !upload.IsTemporary
                    || upload.Description.IsNotNullOrWhiteSpace()
                    || !upload.CreatedByPersonAliasId.HasValue || !aliasIds.Contains( upload.CreatedByPersonAliasId.Value ) )
                {
                    return BadRequest( "The new file wasn't found. Try again." );
                }

                var photo = service.Get( photoGuid.Value );
                var error = CheckReplaceable( photo, proType.Id, rockContext );
                if ( error == null && !string.Equals( upload.MimeType, photo.MimeType, StringComparison.OrdinalIgnoreCase ) )
                {
                    error = string.Format( "Replace a {0} with a {0}. This file is a {1}.", FormatName( photo.MimeType ), FormatName( upload.MimeType ) );
                }

                if ( error != null )
                {
                    DeleteUpload( service, upload, rockContext );
                    return BadRequest( error );
                }

                try
                {
                    var size = SwapContents( photo, upload, rockContext );
                    upload.Description = ReplacedMarker + photo.Guid.ToString().ToLower();
                    rockContext.SaveChanges();

                    StartReprocess( photo.Guid );
                    return Ok( new { Backup = upload.Guid.ToString().ToLower(), Width = size.Width, Height = size.Height } );
                }
                catch ( PhotoProcessingException ex )
                {
                    DeleteUpload( service, upload, rockContext );
                    return BadRequest( ex.Message );
                }
                catch ( Exception ex )
                {
                    ExceptionLogService.LogException( new Exception( "Photo Gallery Pro: replacing " + photo.Guid + " failed.", ex ) );
                    return BadRequest( "The photo couldn't be replaced. Try again." );
                }
            }
        }

        /// <summary>Puts the previous file back (the backup from Replace), while Rock still has it.</summary>
        [HttpPost]
        [Authenticate]
        [System.Web.Http.Route( "Replace/Undo" )]
        [Rock.SystemGuid.RestActionGuid( SystemGuid.ReplaceUndoRestAction )]
        public IHttpActionResult ReplaceUndo( [FromBody] ReplaceUndoRequest request )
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

            var photoGuid = ( request?.Photo ?? string.Empty ).AsGuidOrNull();
            var backupGuid = ( request?.Backup ?? string.Empty ).AsGuidOrNull();
            var proType = BinaryFileTypeCache.Get( new Guid( SystemGuid.ProFileType ) );
            if ( !photoGuid.HasValue || !backupGuid.HasValue || proType == null )
            {
                return BadRequest( "Choose a photo." );
            }

            using ( var rockContext = new RockContext() )
            {
                var service = new BinaryFileService( rockContext );
                var photo = service.Get( photoGuid.Value );
                var error = CheckReplaceable( photo, proType.Id, rockContext );
                if ( error != null )
                {
                    return BadRequest( error );
                }

                var backup = service.Get( backupGuid.Value );
                if ( backup == null || backup.BinaryFileTypeId != proType.Id || !backup.IsTemporary
                    || backup.Description != ReplacedMarker + photo.Guid.ToString().ToLower()
                    || !string.Equals( backup.MimeType, photo.MimeType, StringComparison.OrdinalIgnoreCase ) )
                {
                    return BadRequest( "The previous version is gone: Rock removes it about a day after a replace." );
                }

                try
                {
                    var size = SwapContents( photo, backup, rockContext );
                    rockContext.SaveChanges();

                    StartReprocess( photo.Guid );
                    return Ok( new { Width = size.Width, Height = size.Height } );
                }
                catch ( Exception ex )
                {
                    ExceptionLogService.LogException( new Exception( "Photo Gallery Pro: undoing the replace of " + photo.Guid + " failed.", ex ) );
                    return BadRequest( "The previous version couldn't be put back. Try again." );
                }
            }
        }

        /// <summary>Null when the photo can be replaced, else the reason.</summary>
        private static string CheckReplaceable( BinaryFile photo, int proTypeId, RockContext rockContext )
        {
            if ( photo == null || photo.BinaryFileTypeId != proTypeId || photo.IsTemporary )
            {
                return "This photo isn't in the gallery any more.";
            }

            photo.LoadAttributes( rockContext );
            if ( photo.GetAttributeValue( AttributeKey.Status ) == PhotoStatus.Processing )
            {
                return "This photo is being processed. Try again in a minute.";
            }

            return null;
        }

        /// <summary>
        /// Swaps the stored contents of the photo and the other (temporary) file, through local temp
        /// files so neither is held in memory. File names stay, so each blob is overwritten in place.
        /// Returns the photo's new size. The caller saves.
        /// </summary>
        private static Size SwapContents( BinaryFile photo, BinaryFile other, RockContext rockContext )
        {
            string photoPath = null;
            string otherPath = null;
            try
            {
                photoPath = PhotoProcessor.CopyToTempFile( photo, ".replace.tmp" );
                otherPath = PhotoProcessor.CopyToTempFile( other, ".replace.tmp" );

                var otherSize = Identify( otherPath, "The new file isn't a photo the server can read." );
                var photoSize = Identify( photoPath, null );

                // The old file into the other record first: if the second save fails, the photo is untouched.
                using ( var oldContent = File.OpenRead( photoPath ) )
                {
                    other.ContentStream = oldContent;
                    other.FileSize = oldContent.Length;
                    other.Width = photoSize.Width > 0 ? photoSize.Width : photo.Width;
                    other.Height = photoSize.Height > 0 ? photoSize.Height : photo.Height;
                    rockContext.SaveChanges();
                }

                using ( var newContent = File.OpenRead( otherPath ) )
                {
                    photo.ContentStream = newContent;
                    photo.FileSize = newContent.Length;
                    photo.Width = otherSize.Width;
                    photo.Height = otherSize.Height;
                    rockContext.SaveChanges();
                }

                return otherSize;
            }
            finally
            {
                foreach ( var path in new[] { photoPath, otherPath } )
                {
                    if ( path != null )
                    {
                        try
                        {
                            System.IO.File.Delete( path );
                        }
                        catch
                        {
                            // CleanTempFolder removes it later.
                        }
                    }
                }
            }
        }

        /// <summary>Width and height from the file's header (no decode). Throws with <paramref name="error"/>, or returns 0 × 0.</summary>
        private static Size Identify( string path, string error )
        {
            try
            {
                using ( var stream = File.OpenRead( path ) )
                {
                    var info = Image.Identify( RenditionBuilder.Configuration, stream );
                    if ( info != null )
                    {
                        return new Size( info.Width, info.Height );
                    }
                }
            }
            catch ( Exception ) when ( error != null )
            {
            }

            if ( error != null )
            {
                throw new PhotoProcessingException( error );
            }

            return new Size( 0, 0 );
        }

        private static void StartReprocess( Guid photoGuid )
        {
            PhotoProcessor.Requeue( photoGuid, keepDetails: true );
            System.Web.Hosting.HostingEnvironment.QueueBackgroundWorkItem( cancellationToken => PhotoProcessor.RunPendingInBackground( cancellationToken ) );
        }

        private static void DeleteUpload( BinaryFileService service, BinaryFile upload, RockContext rockContext )
        {
            try
            {
                service.Delete( upload );
                rockContext.SaveChanges();
            }
            catch ( Exception ex )
            {
                // Rock's Cleanup job removes it within a day anyway.
                ExceptionLogService.LogException( ex );
            }
        }

        private static string FormatName( string mimeType )
        {
            switch ( ( mimeType ?? string.Empty ).ToLowerInvariant() )
            {
                case "image/jpeg":
                    return "JPEG";
                case "image/png":
                    return "PNG";
                case "image/gif":
                    return "GIF";
                case "image/webp":
                    return "WebP";
                default:
                    return mimeType ?? "file";
            }
        }
    }
}
