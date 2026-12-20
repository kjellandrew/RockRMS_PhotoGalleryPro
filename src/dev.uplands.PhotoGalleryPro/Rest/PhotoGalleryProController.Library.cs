using System;
using System.Linq;
using System.Net;
using System.Web.Http;

using Rock.Data;
using Rock.Rest.Filters;

namespace dev.uplands.PhotoGalleryPro.Rest
{
    /// <summary>
    /// The setup page's Library status: totals for the whole gallery (moved there from the
    /// gallery toolbar). "Ready for pages" uses the same tests as the shortcodes, Insert from
    /// Gallery and the Photo attribute (PhotoInfo): a thumbnail, not flagged, not Public: No,
    /// taken (else uploaded) within 3 years. Same access as the rest of the setup page.
    /// </summary>
    public partial class PhotoGalleryProController
    {
        [HttpGet]
        [Authenticate]
        [System.Web.Http.Route( "Setup/Library" )]
        [Rock.SystemGuid.RestActionGuid( SystemGuid.SetupLibraryRestAction )]
        public IHttpActionResult SetupLibrary()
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
                var library = rockContext.Database.SqlQuery<LibraryStatus>( @"
DECLARE @FileTypeId int = (SELECT [Id] FROM [BinaryFileType] WHERE [Guid] = @p0);
DECLARE @ResizedTypeId int = (SELECT [Id] FROM [BinaryFileType] WHERE [Guid] = @p1);
DECLARE @ThumbAttributeId int = (SELECT [Id] FROM [Attribute] WHERE [Guid] = @p2);
DECLARE @PublicAttributeId int = (SELECT [Id] FROM [Attribute] WHERE [Guid] = @p3);
DECLARE @FlagAttributeId int = (SELECT [Id] FROM [Attribute] WHERE [Guid] = @p4);
DECLARE @DateTakenAttributeId int = (SELECT [Id] FROM [Attribute] WHERE [Guid] = @p5);
DECLARE @StatusAttributeId int = (SELECT [Id] FROM [Attribute] WHERE [Guid] = @p6);
WITH p AS (
    SELECT bf.[CreatedDateTime], ISNULL(bf.[FileSize], 0) AS [FileSize],
           ISNULL(NULLIF(st.[Value], ''), 'Pending') AS [Status],
           CASE WHEN th.[Id] IS NULL THEN 0 ELSE 1 END AS [HasThumb],
           CASE WHEN LOWER(LTRIM(RTRIM(ISNULL(pub.[Value], '')))) IN ('false', 'no', 'f', 'n', '0') THEN 0 ELSE 1 END AS [IsPublic],
           CASE WHEN LTRIM(RTRIM(ISNULL(fl.[Value], ''))) <> '' THEN 1 ELSE 0 END AS [IsFlagged],
           TRY_CAST(NULLIF(dtk.[Value], '') AS datetime2) AS [DateTaken]
    FROM [BinaryFile] bf
    LEFT JOIN [AttributeValue] thv ON thv.[AttributeId] = @ThumbAttributeId AND thv.[EntityId] = bf.[Id]
    LEFT JOIN [BinaryFile] th ON th.[Guid] = TRY_CAST(NULLIF(thv.[Value], '') AS uniqueidentifier) AND th.[BinaryFileTypeId] = @ResizedTypeId
    LEFT JOIN [AttributeValue] pub ON pub.[AttributeId] = @PublicAttributeId AND pub.[EntityId] = bf.[Id]
    LEFT JOIN [AttributeValue] fl ON fl.[AttributeId] = @FlagAttributeId AND fl.[EntityId] = bf.[Id]
    LEFT JOIN [AttributeValue] dtk ON dtk.[AttributeId] = @DateTakenAttributeId AND dtk.[EntityId] = bf.[Id]
    LEFT JOIN [AttributeValue] st ON st.[AttributeId] = @StatusAttributeId AND st.[EntityId] = bf.[Id]
    WHERE bf.[BinaryFileTypeId] = @FileTypeId AND bf.[IsTemporary] = 0
)
SELECT COUNT(*) AS [Total],
       ISNULL(SUM(CASE WHEN HasThumb = 1 AND IsFlagged = 0 AND IsPublic = 1
                        AND COALESCE(DateTaken, CreatedDateTime) >= DATEADD(year, -3, GETDATE()) THEN 1 ELSE 0 END), 0) AS [ReadyForPages],
       ISNULL(SUM(CASE WHEN IsPublic = 0 THEN 1 ELSE 0 END), 0) AS [NotPublic],
       ISNULL(SUM(CASE WHEN [Status] IN ('Pending', 'Processing') THEN 1 ELSE 0 END), 0) AS [Waiting],
       ISNULL(SUM(CASE WHEN [Status] = 'Failed' THEN 1 ELSE 0 END), 0) AS [Failed],
       ISNULL(SUM(CASE WHEN CreatedDateTime >= DATEADD(day, -30, GETDATE()) THEN 1 ELSE 0 END), 0) AS [AddedLast30Days],
       MAX(CreatedDateTime) AS [LastUpload],
       MIN(DateTaken) AS [OldestTaken],
       MAX(DateTaken) AS [NewestTaken],
       CAST(ISNULL(SUM(CAST(FileSize AS bigint)), 0) AS bigint) AS [OriginalBytes],
       CAST(ISNULL((SELECT SUM(CAST(ISNULL([FileSize], 0) AS bigint)) FROM [BinaryFile] WHERE [BinaryFileTypeId] = @ResizedTypeId AND [IsTemporary] = 0), 0) AS bigint) AS [ResizedBytes],
       (SELECT COUNT(*) FROM [BinaryFile] WHERE [BinaryFileTypeId] = @FileTypeId AND [IsTemporary] = 1) AS [Deleted]
FROM p;",
                    new Guid( SystemGuid.ProFileType ), new Guid( SystemGuid.ResizedFileType ),
                    new Guid( SystemGuid.ThumbnailAttribute ), new Guid( SystemGuid.IsPublicAttribute ),
                    new Guid( SystemGuid.FlagReasonAttribute ), new Guid( SystemGuid.DateTakenAttribute ),
                    new Guid( SystemGuid.StatusAttribute ) ).First();

                return Ok( library );
            }
        }

        public class LibraryStatus
        {
            public int Total { get; set; }
            public int ReadyForPages { get; set; }
            public int NotPublic { get; set; }
            public int Waiting { get; set; }
            public int Failed { get; set; }
            public int AddedLast30Days { get; set; }
            public DateTime? LastUpload { get; set; }
            public DateTime? OldestTaken { get; set; }
            public DateTime? NewestTaken { get; set; }
            public long OriginalBytes { get; set; }
            public long ResizedBytes { get; set; }
            public int Deleted { get; set; }
        }
    }
}
