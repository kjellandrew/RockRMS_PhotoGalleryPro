using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading;

using Newtonsoft.Json;

using Rock;
using Rock.Data;
using Rock.Model;
using Rock.Web.Cache;

namespace dev.uplands.PhotoGalleryPro.Processing
{
    /// <summary>
    /// Values of the PgpStatus attribute. Blank means Pending.
    /// </summary>
    public static class PhotoStatus
    {
        public const string Pending = "Pending";
        public const string Processing = "Processing";
        public const string Ready = "Ready";
        public const string Failed = "Failed";
    }

    /// <summary>
    /// Stored as JSON in the PgpStatusDetail attribute.
    /// </summary>
    public sealed class PhotoStatusDetail
    {
        public int Attempts { get; set; }
        public DateTime? Started { get; set; }
        public DateTime? Finished { get; set; }
        public string Error { get; set; }
        public int? SourceWidth { get; set; }
        public int? SourceHeight { get; set; }

        /// <summary>What the metadata import did, e.g. "filled description, rating 4, 3 keywords (1 new)".</summary>
        public string Metadata { get; set; }

        /// <summary>
        /// Set by Replace: the photo's details stay as they are, so the new file's metadata is not
        /// read. Cleared by the next Retry or Reprocess (Requeue without keepDetails).
        /// </summary>
        public bool KeepDetails { get; set; }

        public static PhotoStatusDetail Parse( string json )
        {
            if ( string.IsNullOrWhiteSpace( json ) )
            {
                return new PhotoStatusDetail();
            }

            try
            {
                return JsonConvert.DeserializeObject<PhotoStatusDetail>( json ) ?? new PhotoStatusDetail();
            }
            catch ( JsonException )
            {
                return new PhotoStatusDetail();
            }
        }

        public string ToJson()
        {
            return JsonConvert.SerializeObject( this, new JsonSerializerSettings { NullValueHandling = NullValueHandling.Ignore } );
        }
    }

    /// <summary>
    /// Result of one batch run.
    /// </summary>
    public sealed class PhotoBatchResult
    {
        public bool AlreadyRunning { get; set; }
        public int Ready { get; set; }
        public int WillRetry { get; set; }
        public int Failed { get; set; }

        public override string ToString()
        {
            if ( AlreadyRunning )
            {
                return "Another run was already in progress.";
            }

            var total = Ready + WillRetry + Failed;
            return total == 0
                ? "No photos to process."
                : string.Format( "Processed {0}: {1} ready, {2} will retry, {3} failed.", total, Ready, WillRetry, Failed );
        }
    }

    /// <summary>
    /// Makes the thumbnail and mid-res files for Photo Gallery Pro originals.
    /// Only files of the "Photo Gallery Pro" File Type are ever selected.
    /// One photo at a time per process: the job and the Process endpoint share this lock.
    /// </summary>
    public static class PhotoProcessor
    {
        public const int MaxAttempts = 3;
        public const int DefaultMaxMegapixels = 120;
        public static readonly TimeSpan StaleAfter = TimeSpan.FromMinutes( 15 );

        private static int _running;

        public static bool IsRunning
        {
            get { return Volatile.Read( ref _running ) == 1; }
        }

        #region Batch

        /// <summary>
        /// Processes every waiting photo, one at a time, until none are left. Photos uploaded
        /// while it runs are picked up too. Each photo is tried at most once per run; a photo
        /// that fails is retried on a later run until <see cref="MaxAttempts"/>.
        /// Returns at once if another run is in progress in this process.
        /// </summary>
        public static PhotoBatchResult RunPending( int maxMegapixels, CancellationToken cancellationToken )
        {
            var result = new PhotoBatchResult();

            if ( Interlocked.CompareExchange( ref _running, 1, 0 ) != 0 )
            {
                result.AlreadyRunning = true;
                return result;
            }

            try
            {
                CleanTempFolder();

                var maxPixels = ( long ) Math.Max( 1, maxMegapixels ) * 1000000L;
                var tried = new HashSet<int>();

                while ( !cancellationToken.IsCancellationRequested )
                {
                    var next = FindNext( tried );
                    if ( !next.HasValue )
                    {
                        break;
                    }

                    tried.Add( next.Value );

                    switch ( ProcessOne( next.Value, maxPixels ) )
                    {
                        case PhotoStatus.Ready:
                            result.Ready++;
                            break;
                        case PhotoStatus.Failed:
                            result.Failed++;
                            break;
                        case PhotoStatus.Pending:
                            result.WillRetry++;
                            break;
                    }
                }
            }
            finally
            {
                RenditionBuilder.ReleaseMemory();
                Interlocked.Exchange( ref _running, 0 );
            }

            return result;
        }

        /// <summary>
        /// Same as <see cref="RunPending"/>, for a background work item: never throws.
        /// </summary>
        public static void RunPendingInBackground( CancellationToken cancellationToken )
        {
            try
            {
                RunPending( GetMaxMegapixels(), cancellationToken );
            }
            catch ( Exception ex )
            {
                ExceptionLogService.LogException( new Exception( "Photo Gallery Pro: background processing failed.", ex ) );
            }
        }

        /// <summary>
        /// The job's Max Megapixels setting, for runs not started by the job itself.
        /// </summary>
        public static int GetMaxMegapixels()
        {
            using ( var rockContext = new RockContext() )
            {
                var job = new ServiceJobService( rockContext ).Get( new Guid( SystemGuid.ProcessPhotosJob ) );
                if ( job == null )
                {
                    return DefaultMaxMegapixels;
                }

                job.LoadAttributes( rockContext );
                return job.GetAttributeValue( "MaxMegapixels" ).AsIntegerOrNull() ?? DefaultMaxMegapixels;
            }
        }

        public sealed class Candidate
        {
            public int Id { get; set; }
            public string Status { get; set; }
            public string Detail { get; set; }
        }

        private static int? FindNext( HashSet<int> tried )
        {
            var proType = BinaryFileTypeCache.Get( new Guid( SystemGuid.ProFileType ) );
            var statusAttribute = AttributeCache.Get( new Guid( SystemGuid.StatusAttribute ) );
            var detailAttribute = AttributeCache.Get( new Guid( SystemGuid.StatusDetailAttribute ) );
            if ( proType == null || statusAttribute == null || detailAttribute == null )
            {
                return null;
            }

            List<Candidate> candidates;
            using ( var rockContext = new RockContext() )
            {
                candidates = rockContext.Database.SqlQuery<Candidate>( @"
SELECT bf.[Id], s.[Value] AS [Status], d.[Value] AS [Detail]
FROM [BinaryFile] bf
LEFT JOIN [AttributeValue] s ON s.[EntityId] = bf.[Id] AND s.[AttributeId] = @p1
LEFT JOIN [AttributeValue] d ON d.[EntityId] = bf.[Id] AND d.[AttributeId] = @p2
WHERE bf.[BinaryFileTypeId] = @p0
  AND bf.[IsTemporary] = 0
  AND ( s.[Value] IS NULL OR s.[Value] IN ( '', 'Pending', 'Processing' ) )
ORDER BY bf.[Id]",
                    proType.Id, statusAttribute.Id, detailAttribute.Id ).ToList();
            }

            var staleBefore = RockDateTime.Now - StaleAfter;

            foreach ( var candidate in candidates )
            {
                if ( tried.Contains( candidate.Id ) )
                {
                    continue;
                }

                if ( candidate.Status == PhotoStatus.Processing )
                {
                    // Another run (or a run cut short by an app restart) claimed it.
                    var started = PhotoStatusDetail.Parse( candidate.Detail ).Started;
                    if ( started.HasValue && started.Value > staleBefore )
                    {
                        continue;
                    }
                }

                return candidate.Id;
            }

            return null;
        }

        #endregion

        #region One photo

        /// <summary>
        /// Processes one original. Returns the status it ends with.
        /// </summary>
        private static string ProcessOne( int binaryFileId, long maxPixels )
        {
            var statusAttribute = AttributeCache.Get( new Guid( SystemGuid.StatusAttribute ) );
            var detailAttribute = AttributeCache.Get( new Guid( SystemGuid.StatusDetailAttribute ) );
            var thumbnailAttribute = AttributeCache.Get( new Guid( SystemGuid.ThumbnailAttribute ) );
            var midResAttribute = AttributeCache.Get( new Guid( SystemGuid.MidResAttribute ) );
            var proType = BinaryFileTypeCache.Get( new Guid( SystemGuid.ProFileType ) );

            BinaryFile original;
            Guid? existingThumbnail;
            Guid? existingMidRes;
            PhotoStatusDetail detail;

            // Claim it.
            using ( var rockContext = new RockContext() )
            {
                original = new BinaryFileService( rockContext ).Get( binaryFileId );
                if ( original == null || original.BinaryFileTypeId != proType.Id || original.IsTemporary )
                {
                    return null;
                }

                original.LoadAttributes( rockContext );
                existingThumbnail = original.GetAttributeValue( AttributeKey.Thumbnail ).AsGuidOrNull();
                existingMidRes = original.GetAttributeValue( AttributeKey.MidRes ).AsGuidOrNull();

                detail = PhotoStatusDetail.Parse( original.GetAttributeValue( AttributeKey.StatusDetail ) );

                // Attempts count failures in a row. A run that finished without an error (a
                // reprocess of a Ready photo) starts over. A run that started but never finished
                // (the app stopped mid-photo) still counts, so a photo that crashes the process
                // cannot be retried forever.
                var lastRunSucceeded = detail.Started.HasValue && detail.Finished.HasValue && string.IsNullOrEmpty( detail.Error );
                if ( lastRunSucceeded )
                {
                    detail.Attempts = 0;
                }

                detail.Attempts++;
                detail.Started = RockDateTime.Now;
                detail.Finished = null;
                detail.Error = null;
                detail.Metadata = null;

                Rock.Attribute.Helper.SaveAttributeValue( binaryFileId, statusAttribute, PhotoStatus.Processing, rockContext );
                Rock.Attribute.Helper.SaveAttributeValue( binaryFileId, detailAttribute, detail.ToJson(), rockContext );
            }

            string tempPath = null;
            try
            {
                using ( var rockContext = new RockContext() )
                {
                    tempPath = DownloadToTempFile( new BinaryFileService( rockContext ).Get( binaryFileId ) );
                }

                // Metadata first (headers only), so it is filled even if the renditions fail.
                // A metadata problem never fails the photo. A replaced file keeps the photo's details.
                try
                {
                    detail.Metadata = detail.KeepDetails
                        ? "kept (file replaced)"
                        : MetadataApplier.Apply( binaryFileId, MetadataReader.Read( tempPath ) );
                }
                catch ( Exception metadataEx )
                {
                    ExceptionLogService.LogException( new Exception(
                        string.Format( "Photo Gallery Pro: reading metadata of BinaryFile {0} failed.", binaryFileId ), metadataEx ) );
                    detail.Metadata = "failed: " + metadataEx.Message;
                }

                var renditions = RenditionBuilder.Build( tempPath, maxPixels );

                var thumbnailGuid = RenditionStore.Save( original, existingThumbnail, RenditionStore.Thumbnail, renditions.Thumbnail );
                Guid? midResGuid = renditions.MidRes == null
                    ? ( Guid? ) null
                    : RenditionStore.Save( original, existingMidRes, RenditionStore.MidRes, renditions.MidRes );

                detail.Finished = RockDateTime.Now;
                detail.SourceWidth = renditions.SourceWidth;
                detail.SourceHeight = renditions.SourceHeight;

                using ( var rockContext = new RockContext() )
                {
                    // Changing an Image attribute's value makes Rock delete the file it pointed to,
                    // so a replaced or no longer needed rendition is cleaned up here.
                    Rock.Attribute.Helper.SaveAttributeValue( binaryFileId, thumbnailAttribute, thumbnailGuid.ToString(), rockContext );
                    Rock.Attribute.Helper.SaveAttributeValue( binaryFileId, midResAttribute, midResGuid.HasValue ? midResGuid.Value.ToString() : string.Empty, rockContext );
                    Rock.Attribute.Helper.SaveAttributeValue( binaryFileId, detailAttribute, detail.ToJson(), rockContext );
                    Rock.Attribute.Helper.SaveAttributeValue( binaryFileId, statusAttribute, PhotoStatus.Ready, rockContext );
                }

                return PhotoStatus.Ready;
            }
            catch ( Exception ex )
            {
                var userFacing = ex is PhotoProcessingException;
                if ( !userFacing )
                {
                    ExceptionLogService.LogException( new Exception(
                        string.Format( "Photo Gallery Pro: processing BinaryFile {0} failed (attempt {1}).", binaryFileId, detail.Attempts ), ex ) );
                }

                // A file the server cannot read will not get better: fail it at once.
                var status = userFacing || detail.Attempts >= MaxAttempts ? PhotoStatus.Failed : PhotoStatus.Pending;

                detail.Finished = RockDateTime.Now;
                detail.Error = userFacing ? ex.Message : ex.GetType().Name + ": " + ex.Message;

                try
                {
                    using ( var rockContext = new RockContext() )
                    {
                        Rock.Attribute.Helper.SaveAttributeValue( binaryFileId, detailAttribute, detail.ToJson(), rockContext );
                        Rock.Attribute.Helper.SaveAttributeValue( binaryFileId, statusAttribute, status, rockContext );
                    }
                }
                catch ( Exception saveEx )
                {
                    ExceptionLogService.LogException( saveEx );
                }

                return status;
            }
            finally
            {
                if ( tempPath != null )
                {
                    try
                    {
                        File.Delete( tempPath );
                    }
                    catch
                    {
                        // Left for CleanTempFolder.
                    }
                }
            }
        }

        /// <summary>
        /// Puts a photo back in the queue with a fresh set of attempts (Retry / Reprocess).
        /// Returns false if the GUID is not a current Photo Gallery Pro file.
        /// </summary>
        public static bool Requeue( Guid binaryFileGuid, bool keepDetails = false )
        {
            var proType = BinaryFileTypeCache.Get( new Guid( SystemGuid.ProFileType ) );
            if ( proType == null )
            {
                return false;
            }

            using ( var rockContext = new RockContext() )
            {
                var file = new BinaryFileService( rockContext ).Get( binaryFileGuid );
                if ( file == null || file.BinaryFileTypeId != proType.Id || file.IsTemporary )
                {
                    return false;
                }

                var detail = new PhotoStatusDetail { KeepDetails = keepDetails };
                Rock.Attribute.Helper.SaveAttributeValue( file.Id, AttributeCache.Get( new Guid( SystemGuid.StatusDetailAttribute ) ), detail.ToJson(), rockContext );
                Rock.Attribute.Helper.SaveAttributeValue( file.Id, AttributeCache.Get( new Guid( SystemGuid.StatusAttribute ) ), PhotoStatus.Pending, rockContext );
                return true;
            }
        }

        #endregion

        #region Temp files

        private static string TempFolder
        {
            get
            {
                var mapped = System.Web.Hosting.HostingEnvironment.MapPath( "~/App_Data/PhotoGalleryPro" );
                return mapped ?? Path.Combine( Path.GetTempPath(), "PhotoGalleryPro" );
            }
        }

        /// <summary>
        /// Copies the original from storage (Azure) to a local file, so it is never held in memory.
        /// </summary>
        private static string DownloadToTempFile( BinaryFile original )
        {
            return CopyToTempFile( original, ".tmp" );
        }

        /// <summary>
        /// Copies a file from storage to TempFolder as "{guid}{suffix}" (the suffix must end in
        /// .tmp, so CleanTempFolder removes leftovers). The caller deletes it.
        /// </summary>
        internal static string CopyToTempFile( BinaryFile original, string suffix )
        {
            if ( original == null )
            {
                throw new PhotoProcessingException( "The original was removed while it was being processed." );
            }

            var folder = TempFolder;
            Directory.CreateDirectory( folder );
            var path = Path.Combine( folder, original.Guid.ToString( "N" ) + suffix );

            using ( var source = original.ContentStream )
            {
                if ( source == null )
                {
                    throw new PhotoProcessingException( "The original could not be read from storage." );
                }

                using ( var target = File.Create( path ) )
                {
                    source.CopyTo( target, 81920 );
                }
            }

            return path;
        }

        /// <summary>
        /// Removes temp files left behind by a run that was cut short.
        /// </summary>
        private static void CleanTempFolder()
        {
            try
            {
                var folder = new DirectoryInfo( TempFolder );
                if ( !folder.Exists )
                {
                    return;
                }

                foreach ( var file in folder.GetFiles( "*.tmp" ) )
                {
                    if ( file.LastWriteTimeUtc < DateTime.UtcNow.AddHours( -1 ) )
                    {
                        file.Delete();
                    }
                }
            }
            catch
            {
                // Not worth failing a run over.
            }
        }

        #endregion

        #region Counts

        public sealed class StatusCount
        {
            public string Status { get; set; }
            public int Count { get; set; }
        }

        /// <summary>
        /// Number of current originals by status (blank counts as Pending).
        /// </summary>
        public static Dictionary<string, int> GetCounts()
        {
            var proType = BinaryFileTypeCache.Get( new Guid( SystemGuid.ProFileType ) );
            var statusAttribute = AttributeCache.Get( new Guid( SystemGuid.StatusAttribute ) );
            if ( proType == null || statusAttribute == null )
            {
                return new Dictionary<string, int>();
            }

            using ( var rockContext = new RockContext() )
            {
                return rockContext.Database.SqlQuery<StatusCount>( @"
SELECT ISNULL( NULLIF( s.[Value], '' ), 'Pending' ) AS [Status], COUNT(*) AS [Count]
FROM [BinaryFile] bf
LEFT JOIN [AttributeValue] s ON s.[EntityId] = bf.[Id] AND s.[AttributeId] = @p1
WHERE bf.[BinaryFileTypeId] = @p0
  AND bf.[IsTemporary] = 0
GROUP BY ISNULL( NULLIF( s.[Value], '' ), 'Pending' )",
                    proType.Id, statusAttribute.Id )
                    .ToList()
                    .ToDictionary( c => c.Status, c => c.Count );
            }
        }

        #endregion
    }
}
