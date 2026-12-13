using System;
using System.Collections.Generic;
using System.Linq;
using System.Net;
using System.Web.Http;

using Rock.Data;
using Rock.Rest.Filters;

namespace dev.uplands.PhotoGalleryPro.Rest
{
    /// <summary>
    /// The setup page's Cleanup tab: counts of photos that need attention. Each count has a
    /// matching gallery filter (browse.lava's cleanup parameter) that lists those photos, and
    /// the SQL here must use the same tests. Same access as the rest of the setup page.
    /// </summary>
    public partial class PhotoGalleryProController
    {
        /// <summary>
        /// Counts over live photos (not deleted) in the Photo Gallery Pro File Type: flagged
        /// (with a count per reason), older than 3 years (date taken, else upload date; the
        /// shortcodes' and Insert from Gallery's shelf life) and without a date taken.
        /// </summary>
        [HttpGet]
        [Authenticate]
        [System.Web.Http.Route( "Setup/Cleanup" )]
        [Rock.SystemGuid.RestActionGuid( SystemGuid.SetupCleanupRestAction )]
        public IHttpActionResult SetupCleanup()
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

            const string from = @"
DECLARE @FileTypeId int = (SELECT [Id] FROM [BinaryFileType] WHERE [Guid] = @p0);
DECLARE @FlagAttributeId int = (SELECT [Id] FROM [Attribute] WHERE [Guid] = @p1);
DECLARE @DateTakenAttributeId int = (SELECT [Id] FROM [Attribute] WHERE [Guid] = @p2);
WITH p AS (
    SELECT LTRIM(RTRIM(ISNULL(fl.[Value], ''))) AS FlagReason,
           TRY_CAST(NULLIF(dt.[Value], '') AS datetime2) AS DateTaken,
           bf.[CreatedDateTime]
    FROM [BinaryFile] bf
    LEFT JOIN [AttributeValue] fl ON fl.[AttributeId] = @FlagAttributeId AND fl.[EntityId] = bf.[Id]
    LEFT JOIN [AttributeValue] dt ON dt.[AttributeId] = @DateTakenAttributeId AND dt.[EntityId] = bf.[Id]
    WHERE bf.[BinaryFileTypeId] = @FileTypeId AND bf.[IsTemporary] = 0
)";

            using ( var rockContext = new RockContext() )
            {
                var args = new object[] { new Guid( SystemGuid.ProFileType ), new Guid( SystemGuid.FlagReasonAttribute ), new Guid( SystemGuid.DateTakenAttribute ) };

                var counts = rockContext.Database.SqlQuery<CleanupCounts>( from + @"
SELECT COUNT(*) AS [Total],
       ISNULL(SUM(CASE WHEN FlagReason <> '' THEN 1 ELSE 0 END), 0) AS [Flagged],
       ISNULL(SUM(CASE WHEN COALESCE(DateTaken, CreatedDateTime) < DATEADD(year, -3, GETDATE()) THEN 1 ELSE 0 END), 0) AS [Old],
       ISNULL(SUM(CASE WHEN DateTaken IS NULL THEN 1 ELSE 0 END), 0) AS [NoDateTaken]
FROM p;", args ).First();

                var reasons = rockContext.Database.SqlQuery<CleanupReasonCount>( from + @"
SELECT FlagReason AS [Reason], COUNT(*) AS [Count]
FROM p
WHERE FlagReason <> ''
GROUP BY FlagReason
ORDER BY COUNT(*) DESC, FlagReason;", args ).ToList();

                return Ok( new
                {
                    counts.Total,
                    counts.Flagged,
                    FlaggedByReason = reasons,
                    counts.Old,
                    counts.NoDateTaken
                } );
            }
        }

        public class CleanupCounts
        {
            public int Total { get; set; }
            public int Flagged { get; set; }
            public int Old { get; set; }
            public int NoDateTaken { get; set; }
        }

        public class CleanupReasonCount
        {
            public string Reason { get; set; }
            public int Count { get; set; }
        }
    }
}
