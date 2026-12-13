using System;
using System.Collections.Generic;
using System.Linq;
using System.Net;
using System.Web.Http;

using Rock.Data;
using Rock.Model;
using Rock.Rest.Filters;
using Rock.Web.Cache;

namespace dev.uplands.PhotoGalleryPro.Rest
{
    /// <summary>
    /// The setup page's Cleanup tab: possible duplicates, in pairs, and "Not duplicates".
    /// Two live photos (not deleted) in the Photo Gallery Pro File Type are a possible pair when
    /// they have the same file name (case ignored), or the same file size, width and height.
    /// A pair marked "Not duplicates" is a RelatedEntity row (purpose key
    /// PHOTO-GALLERY-PRO-NOT-DUPLICATE, source the lower Id) and never comes back; the
    /// OrphanSweeper removes the row once either photo is purged. Same access as the setup page.
    /// </summary>
    public partial class PhotoGalleryProController
    {
        /// <summary>The most pairs one call returns (newest first); Total counts them all.</summary>
        private const int MaxDuplicatePairs = 100;

        /// <summary>The live photos as p, and the pairs not marked "Not duplicates" as pairs.</summary>
        private const string DuplicatePairsSql = @"
DECLARE @FileTypeId int = (SELECT [Id] FROM [BinaryFileType] WHERE [Guid] = @p0);
DECLARE @ThumbAttributeId int = (SELECT [Id] FROM [Attribute] WHERE [Guid] = @p1);
DECLARE @DateTakenAttributeId int = (SELECT [Id] FROM [Attribute] WHERE [Guid] = @p2);
DECLARE @FlagAttributeId int = (SELECT [Id] FROM [Attribute] WHERE [Guid] = @p3);
WITH p AS (
    SELECT bf.[Id], bf.[Guid], bf.[FileName], LOWER(bf.[FileName]) AS [NameKey], bf.[FileSize], bf.[Width], bf.[Height],
           bf.[CreatedDateTime], bf.[Description],
           TRY_CAST(NULLIF(th.[Value], '') AS uniqueidentifier) AS [ThumbGuid],
           TRY_CAST(NULLIF(dt.[Value], '') AS datetime2) AS [DateTaken],
           LTRIM(RTRIM(ISNULL(fl.[Value], ''))) AS [FlagReason]
    FROM [BinaryFile] bf
    LEFT JOIN [AttributeValue] th ON th.[AttributeId] = @ThumbAttributeId AND th.[EntityId] = bf.[Id]
    LEFT JOIN [AttributeValue] dt ON dt.[AttributeId] = @DateTakenAttributeId AND dt.[EntityId] = bf.[Id]
    LEFT JOIN [AttributeValue] fl ON fl.[AttributeId] = @FlagAttributeId AND fl.[EntityId] = bf.[Id]
    WHERE bf.[BinaryFileTypeId] = @FileTypeId AND bf.[IsTemporary] = 0
),
pairs AS (
    SELECT a.[Id] AS [AId], b.[Id] AS [BId],
           CAST(CASE WHEN a.[NameKey] = b.[NameKey] THEN 1 ELSE 0 END AS bit) AS [SameName],
           CAST(CASE WHEN a.[FileSize] > 0 AND a.[FileSize] = b.[FileSize] AND a.[Width] > 0 AND a.[Width] = b.[Width] AND a.[Height] = b.[Height]
                     THEN 1 ELSE 0 END AS bit) AS [SameSize]
    FROM p a
    INNER JOIN p b ON a.[Id] < b.[Id]
        AND ( a.[NameKey] = b.[NameKey]
           OR ( a.[FileSize] > 0 AND a.[FileSize] = b.[FileSize] AND a.[Width] > 0 AND a.[Width] = b.[Width] AND a.[Height] = b.[Height] ) )
    WHERE NOT EXISTS (
        SELECT 1 FROM [RelatedEntity] re
        WHERE re.[PurposeKey] = @p4 AND re.[SourceEntityTypeId] = @p5 AND re.[TargetEntityTypeId] = @p5
          AND ( ( re.[SourceEntityId] = a.[Id] AND re.[TargetEntityId] = b.[Id] )
             OR ( re.[SourceEntityId] = b.[Id] AND re.[TargetEntityId] = a.[Id] ) ) )
)";

        /// <summary>
        /// Possible duplicate pairs, newest pair first (by the later upload), at most
        /// <see cref="MaxDuplicatePairs"/>, with what matched and enough about each photo to compare them.
        /// </summary>
        [HttpGet]
        [Authenticate]
        [System.Web.Http.Route( "Setup/Duplicates" )]
        [Rock.SystemGuid.RestActionGuid( SystemGuid.SetupDuplicatesRestAction )]
        public IHttpActionResult SetupDuplicates()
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

            using ( var rockContext = new RockContext() )
            {
                var rows = rockContext.Database.SqlQuery<DuplicateRow>( DuplicatePairsSql + @"
SELECT TOP " + MaxDuplicatePairs + @"
       COUNT(*) OVER () AS [Total], x.[SameName], x.[SameSize],
       a.[Guid] AS [AGuid], a.[ThumbGuid] AS [AThumbGuid], a.[FileName] AS [AFileName], a.[FileSize] AS [AFileSize],
       a.[Width] AS [AWidth], a.[Height] AS [AHeight], a.[CreatedDateTime] AS [AUploaded], a.[DateTaken] AS [ADateTaken],
       a.[Description] AS [ADescription], a.[FlagReason] AS [AFlagReason],
       b.[Guid] AS [BGuid], b.[ThumbGuid] AS [BThumbGuid], b.[FileName] AS [BFileName], b.[FileSize] AS [BFileSize],
       b.[Width] AS [BWidth], b.[Height] AS [BHeight], b.[CreatedDateTime] AS [BUploaded], b.[DateTaken] AS [BDateTaken],
       b.[Description] AS [BDescription], b.[FlagReason] AS [BFlagReason]
FROM pairs x
INNER JOIN p a ON a.[Id] = x.[AId]
INNER JOIN p b ON b.[Id] = x.[BId]
ORDER BY b.[CreatedDateTime] DESC, b.[Id] DESC, a.[Id] DESC;",
                    new Guid( SystemGuid.ProFileType ), new Guid( SystemGuid.ThumbnailAttribute ), new Guid( SystemGuid.DateTakenAttribute ),
                    new Guid( SystemGuid.FlagReasonAttribute ), RelatedEntityPurposeKey.NotDuplicate, EntityTypeCache.Get<BinaryFile>().Id ).ToList();

                return Ok( new
                {
                    Total = rows.Count > 0 ? rows[0].Total : 0,
                    Pairs = rows.Select( r => new
                    {
                        r.SameName,
                        r.SameSize,
                        Photos = new[]
                        {
                            new DuplicatePhoto( r.AGuid, r.AThumbGuid, r.AFileName, r.AFileSize, r.AWidth, r.AHeight, r.AUploaded, r.ADateTaken, r.ADescription, r.AFlagReason ),
                            new DuplicatePhoto( r.BGuid, r.BThumbGuid, r.BFileName, r.BFileSize, r.BWidth, r.BHeight, r.BUploaded, r.BDateTaken, r.BDescription, r.BFlagReason )
                        }
                    } )
                } );
            }
        }

        /// <summary>
        /// Marks two photos "Not duplicates" (or, with Undo, takes that back). Both must be in the
        /// Photo Gallery Pro File Type. Marking a pair twice keeps one row.
        /// </summary>
        [HttpPost]
        [Authenticate]
        [System.Web.Http.Route( "Setup/NotDuplicates" )]
        [Rock.SystemGuid.RestActionGuid( SystemGuid.SetupNotDuplicatesRestAction )]
        public IHttpActionResult SetupNotDuplicates( [FromBody] NotDuplicatesRequest request )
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

            if ( request == null || request.A == Guid.Empty || request.B == Guid.Empty || request.A == request.B )
            {
                return BadRequest( "Choose two different photos." );
            }

            using ( var rockContext = new RockContext() )
            {
                var fileTypeId = BinaryFileTypeCache.GetId( new Guid( SystemGuid.ProFileType ) );
                var ids = new BinaryFileService( rockContext ).Queryable()
                    .Where( f => f.BinaryFileTypeId == fileTypeId && ( f.Guid == request.A || f.Guid == request.B ) )
                    .Select( f => f.Id )
                    .OrderBy( id => id )
                    .ToList();

                if ( ids.Count != 2 )
                {
                    return BadRequest( "Those photos aren't both in the gallery." );
                }

                var entityTypeId = EntityTypeCache.Get<BinaryFile>().Id;
                int low = ids[0], high = ids[1];
                var service = new RelatedEntityService( rockContext );
                var existing = service.Queryable()
                    .Where( re => re.PurposeKey == RelatedEntityPurposeKey.NotDuplicate
                        && re.SourceEntityTypeId == entityTypeId && re.TargetEntityTypeId == entityTypeId
                        && ( ( re.SourceEntityId == low && re.TargetEntityId == high ) || ( re.SourceEntityId == high && re.TargetEntityId == low ) ) )
                    .ToList();

                if ( request.Undo )
                {
                    service.DeleteRange( existing );
                }
                else if ( !existing.Any() )
                {
                    service.Add( new RelatedEntity
                    {
                        SourceEntityTypeId = entityTypeId,
                        SourceEntityId = low,
                        TargetEntityTypeId = entityTypeId,
                        TargetEntityId = high,
                        PurposeKey = RelatedEntityPurposeKey.NotDuplicate
                    } );
                }

                rockContext.SaveChanges();
                return Ok( new { NotDuplicates = !request.Undo } );
            }
        }

        public class NotDuplicatesRequest
        {
            public Guid A { get; set; }
            public Guid B { get; set; }
            public bool Undo { get; set; }
        }

        public class DuplicatePhoto
        {
            public DuplicatePhoto( Guid guid, Guid? thumbGuid, string fileName, long? fileSize, int? width, int? height, DateTime? uploaded, DateTime? dateTaken, string description, string flagReason )
            {
                Guid = guid;
                ThumbGuid = thumbGuid;
                FileName = fileName;
                FileSize = fileSize;
                Width = width;
                Height = height;
                Uploaded = uploaded;
                DateTaken = dateTaken;
                Description = description;
                FlagReason = flagReason;
            }

            public Guid Guid { get; }
            public Guid? ThumbGuid { get; }
            public string FileName { get; }
            public long? FileSize { get; }
            public int? Width { get; }
            public int? Height { get; }
            public DateTime? Uploaded { get; }
            public DateTime? DateTaken { get; }
            public string Description { get; }
            public string FlagReason { get; }
        }

        public class DuplicateRow
        {
            public int Total { get; set; }
            public bool SameName { get; set; }
            public bool SameSize { get; set; }
            public Guid AGuid { get; set; }
            public Guid? AThumbGuid { get; set; }
            public string AFileName { get; set; }
            public long? AFileSize { get; set; }
            public int? AWidth { get; set; }
            public int? AHeight { get; set; }
            public DateTime? AUploaded { get; set; }
            public DateTime? ADateTaken { get; set; }
            public string ADescription { get; set; }
            public string AFlagReason { get; set; }
            public Guid BGuid { get; set; }
            public Guid? BThumbGuid { get; set; }
            public string BFileName { get; set; }
            public long? BFileSize { get; set; }
            public int? BWidth { get; set; }
            public int? BHeight { get; set; }
            public DateTime? BUploaded { get; set; }
            public DateTime? BDateTaken { get; set; }
            public string BDescription { get; set; }
            public string BFlagReason { get; set; }
        }
    }
}
