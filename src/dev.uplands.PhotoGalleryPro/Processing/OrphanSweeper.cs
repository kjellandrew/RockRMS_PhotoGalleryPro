using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;

using Rock;
using Rock.Data;
using Rock.Model;
using Rock.Web.Cache;

namespace dev.uplands.PhotoGalleryPro.Processing
{
    /// <summary>
    /// Result of one sweep, or of a preview (<see cref="DryRun"/>: counts only, nothing removed).
    /// </summary>
    public sealed class SweepResult
    {
        public bool DryRun { get; set; }
        public DateTime When { get; set; }
        public int OrphanFiles { get; set; }
        public int FilesDeleted { get; set; }
        public int OrphanLinks { get; set; }
        public int LinksDeleted { get; set; }
        public int OrphanFavorites { get; set; }
        public int FavoritesDeleted { get; set; }
        public int Errors { get; set; }

        public override string ToString()
        {
            if ( DryRun )
            {
                return string.Format( "Leftovers: {0} files, {1} event links, {2} favorites.", OrphanFiles, OrphanLinks, OrphanFavorites );
            }

            if ( OrphanFiles == 0 && OrphanLinks == 0 && OrphanFavorites == 0 )
            {
                return "No leftovers.";
            }

            return string.Format( "Removed {0} of {1} leftover files, {2} event links and Not duplicates marks, and {4} favorites{3}.",
                FilesDeleted, OrphanFiles, LinksDeleted, Errors > 0 ? string.Format( " ({0} errors, see Exception List)", Errors ) : string.Empty, FavoritesDeleted );
        }
    }

    /// <summary>
    /// Removes what a purged photo leaves behind. Deleting a photo only marks it temporary;
    /// Rock's Cleanup job removes the original (record and blob) about a day later, but knows
    /// nothing about its thumbnail and mid-res files or its event links. This removes:
    ///   - files in "Photo Gallery Resized" that no photo points to (PgpThumbnail / PgpMidRes)
    ///     and whose source photo (PgpSource) no longer exists, once they are over a day old;
    ///   - Photo Gallery Pro event links (RelatedEntity) whose photo or occurrence is gone;
    ///   - "Not duplicates" marks (RelatedEntity, purpose key PHOTO-GALLERY-PRO-NOT-DUPLICATE)
    ///     whose either photo is gone (counted with the event links);
    ///   - favorites (Following, purpose key PHOTO-GALLERY-PRO-FAVORITE) whose photo is gone.
    /// A photo that is only marked deleted still exists, so Recover keeps everything.
    /// Only the "Photo Gallery Resized" File Type is ever touched. Download interactions stay.
    /// Run by the Process Photos job at most once an hour, at most <see cref="MaxFilesPerRun"/> files a run.
    /// </summary>
    public static class OrphanSweeper
    {
        public const int MaxFilesPerRun = 100;
        public const int MaxLinksPerRun = 1000;
        public static readonly TimeSpan Interval = TimeSpan.FromHours( 1 );
        public static readonly TimeSpan MinimumAge = TimeSpan.FromDays( 1 );

        private static int _running;
        private static DateTime _lastRun = DateTime.MinValue;

        /// <summary>The last real sweep since Rock started, or null.</summary>
        public static SweepResult LastResult { get; private set; }

        /// <summary>
        /// Sweeps when the last sweep was over an hour ago (or none ran since Rock started).
        /// Returns null when it is not due or another sweep is running. Never throws.
        /// </summary>
        public static SweepResult RunIfDue()
        {
            if ( RockDateTime.Now - _lastRun < Interval )
            {
                return null;
            }

            if ( Interlocked.CompareExchange( ref _running, 1, 0 ) != 0 )
            {
                return null;
            }

            try
            {
                _lastRun = RockDateTime.Now;
                var result = Sweep( false );
                LastResult = result;
                return result;
            }
            catch ( Exception ex )
            {
                ExceptionLogService.LogException( new Exception( "Photo Gallery Pro: removing leftovers failed.", ex ) );
                return null;
            }
            finally
            {
                Interlocked.Exchange( ref _running, 0 );
            }
        }

        /// <summary>
        /// Counts what a sweep would remove right now, without removing anything.
        /// </summary>
        public static SweepResult Preview()
        {
            return Sweep( true );
        }

        private static SweepResult Sweep( bool dryRun )
        {
            var result = new SweepResult { DryRun = dryRun, When = RockDateTime.Now };

            var resizedType = BinaryFileTypeCache.Get( new Guid( SystemGuid.ResizedFileType ) );
            var sourceAttribute = AttributeCache.Get( new Guid( SystemGuid.SourceAttribute ) );
            var thumbnailAttribute = AttributeCache.Get( new Guid( SystemGuid.ThumbnailAttribute ) );
            var midResAttribute = AttributeCache.Get( new Guid( SystemGuid.MidResAttribute ) );
            var binaryFileEntityType = EntityTypeCache.Get<BinaryFile>();
            var occurrenceEntityType = EntityTypeCache.Get<EventItemOccurrence>();
            if ( resizedType == null || sourceAttribute == null || thumbnailAttribute == null || midResAttribute == null
                || binaryFileEntityType == null || occurrenceEntityType == null )
            {
                return result;
            }

            var olderThan = RockDateTime.Now - MinimumAge;

            // Leftover renditions. A rendition is kept while any existing photo points to it, or
            // while its source photo exists at all (any File Type, deleted or not). Rock leaves a
            // purged photo's attribute values behind, so a reference counts only when the photo
            // that holds it still exists.
            const string orphanFilesSql = @"
FROM [BinaryFile] r
LEFT JOIN [AttributeValue] src ON src.[AttributeId] = @p1 AND src.[EntityId] = r.[Id]
WHERE r.[BinaryFileTypeId] = @p0
  AND COALESCE( r.[ModifiedDateTime], r.[CreatedDateTime] ) < @p4
  AND NOT EXISTS (
      SELECT 1 FROM [AttributeValue] ref
      INNER JOIN [BinaryFile] holder ON holder.[Id] = ref.[EntityId]
      WHERE ref.[AttributeId] IN ( @p2, @p3 )
        AND ref.[Value] <> ''
        AND TRY_CAST( ref.[Value] AS uniqueidentifier ) = r.[Guid] )
  AND NOT EXISTS (
      SELECT 1 FROM [BinaryFile] o
      WHERE o.[Guid] = TRY_CAST( NULLIF( src.[Value], '' ) AS uniqueidentifier ) )";

            // Event links whose photo or occurrence is gone.
            const string orphanLinksSql = @"
FROM [RelatedEntity] re
WHERE re.[PurposeKey] = @p0
  AND re.[SourceEntityTypeId] = @p1
  AND re.[TargetEntityTypeId] = @p2
  AND ( NOT EXISTS ( SELECT 1 FROM [BinaryFile] b WHERE b.[Id] = re.[SourceEntityId] )
     OR NOT EXISTS ( SELECT 1 FROM [EventItemOccurrence] o WHERE o.[Id] = re.[TargetEntityId] ) )";

            // "Not duplicates" marks whose either photo is gone.
            const string orphanNotDuplicatesSql = @"
FROM [RelatedEntity] re
WHERE re.[PurposeKey] = @p0
  AND re.[SourceEntityTypeId] = @p1
  AND re.[TargetEntityTypeId] = @p1
  AND ( NOT EXISTS ( SELECT 1 FROM [BinaryFile] b WHERE b.[Id] = re.[SourceEntityId] )
     OR NOT EXISTS ( SELECT 1 FROM [BinaryFile] b WHERE b.[Id] = re.[TargetEntityId] ) )";

            // Favorites whose photo is gone.
            const string orphanFavoritesSql = @"
FROM [Following] f
WHERE f.[PurposeKey] = @p0
  AND f.[EntityTypeId] = @p1
  AND NOT EXISTS ( SELECT 1 FROM [BinaryFile] b WHERE b.[Id] = f.[EntityId] )";

            List<int> orphanFileIds;
            using ( var rockContext = new RockContext() )
            {
                result.OrphanFiles = rockContext.Database.SqlQuery<int>( "SELECT COUNT(*) " + orphanFilesSql,
                    resizedType.Id, sourceAttribute.Id, thumbnailAttribute.Id, midResAttribute.Id, olderThan ).First();

                result.OrphanLinks = rockContext.Database.SqlQuery<int>( "SELECT COUNT(*) " + orphanLinksSql,
                    RelatedEntityPurposeKey.EventOccurrence, binaryFileEntityType.Id, occurrenceEntityType.Id ).First();

                var orphanNotDuplicates = rockContext.Database.SqlQuery<int>( "SELECT COUNT(*) " + orphanNotDuplicatesSql,
                    RelatedEntityPurposeKey.NotDuplicate, binaryFileEntityType.Id ).First();
                result.OrphanLinks += orphanNotDuplicates;

                result.OrphanFavorites = rockContext.Database.SqlQuery<int>( "SELECT COUNT(*) " + orphanFavoritesSql,
                    FollowingPurposeKey.Favorite, binaryFileEntityType.Id ).First();

                if ( dryRun )
                {
                    return result;
                }

                orphanFileIds = rockContext.Database.SqlQuery<int>( "SELECT TOP " + MaxFilesPerRun + " r.[Id] " + orphanFilesSql + " ORDER BY r.[Id]",
                    resizedType.Id, sourceAttribute.Id, thumbnailAttribute.Id, midResAttribute.Id, olderThan ).ToList();

                if ( result.OrphanLinks > 0 )
                {
                    result.LinksDeleted = rockContext.Database.ExecuteSqlCommand( "DELETE TOP (" + MaxLinksPerRun + ") re " + orphanLinksSql,
                        RelatedEntityPurposeKey.EventOccurrence, binaryFileEntityType.Id, occurrenceEntityType.Id );
                }

                if ( orphanNotDuplicates > 0 )
                {
                    result.LinksDeleted += rockContext.Database.ExecuteSqlCommand( "DELETE TOP (" + MaxLinksPerRun + ") re " + orphanNotDuplicatesSql,
                        RelatedEntityPurposeKey.NotDuplicate, binaryFileEntityType.Id );
                }

                if ( result.OrphanFavorites > 0 )
                {
                    result.FavoritesDeleted = rockContext.Database.ExecuteSqlCommand( "DELETE TOP (" + MaxLinksPerRun + ") f " + orphanFavoritesSql,
                        FollowingPurposeKey.Favorite, binaryFileEntityType.Id );
                }
            }

            // Delete each file through Rock, so the storage provider removes its blob too.
            // One context per file: a failure leaves the others alone.
            foreach ( var id in orphanFileIds )
            {
                try
                {
                    using ( var rockContext = new RockContext() )
                    {
                        var service = new BinaryFileService( rockContext );
                        var file = service.Get( id );

                        // Checked again: only ever the resized File Type.
                        if ( file == null || file.BinaryFileTypeId != resizedType.Id )
                        {
                            continue;
                        }

                        string reason;
                        if ( !service.CanDelete( file, out reason ) )
                        {
                            result.Errors++;
                            ExceptionLogService.LogException( new Exception( string.Format(
                                "Photo Gallery Pro: leftover file {0} ({1}) was not removed: {2}", file.Id, file.FileName, reason ) ) );
                            continue;
                        }

                        service.Delete( file );
                        rockContext.SaveChanges();
                        result.FilesDeleted++;
                    }
                }
                catch ( Exception ex )
                {
                    result.Errors++;
                    ExceptionLogService.LogException( new Exception( string.Format( "Photo Gallery Pro: removing leftover file {0} failed.", id ), ex ) );
                }
            }

            return result;
        }
    }
}
