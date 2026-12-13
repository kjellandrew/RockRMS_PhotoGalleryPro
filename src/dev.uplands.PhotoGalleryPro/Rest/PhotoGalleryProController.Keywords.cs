using System;
using System.Collections.Generic;
using System.Data.Entity;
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
    /// The setup page's Cleanup tab: the keyword list ("Photo Gallery Pro Keywords" Defined Type)
    /// with how many photos use each, deleting unused keywords, and merging one keyword into
    /// another. A photo's PgpKeywords value is a comma-separated list of lowercase Defined Value
    /// Guids. Deleted photos that Rock hasn't purged yet count as using a keyword, so a photo
    /// recovered later never points at a keyword that's gone. Same access as the setup page.
    /// </summary>
    public partial class PhotoGalleryProController
    {
        /// <summary>
        /// Every keyword, by name, with the number of live photos and of deleted (not yet purged)
        /// photos that use it.
        /// </summary>
        [HttpGet]
        [Authenticate]
        [System.Web.Http.Route( "Setup/Keywords" )]
        [Rock.SystemGuid.RestActionGuid( SystemGuid.SetupKeywordsRestAction )]
        public IHttpActionResult SetupKeywords()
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
                var rows = rockContext.Database.SqlQuery<KeywordRow>( @"
DECLARE @TypeId int = (SELECT [Id] FROM [DefinedType] WHERE [Guid] = @p0);
DECLARE @FileTypeId int = (SELECT [Id] FROM [BinaryFileType] WHERE [Guid] = @p1);
DECLARE @KeywordsAttributeId int = (SELECT [Id] FROM [Attribute] WHERE [Guid] = @p2);
SELECT dv.[Guid], dv.[Value],
       SUM(CASE WHEN bf.[IsTemporary] = 0 THEN 1 ELSE 0 END) AS [Photos],
       SUM(CASE WHEN bf.[IsTemporary] = 1 THEN 1 ELSE 0 END) AS [DeletedPhotos]
FROM [DefinedValue] dv
LEFT JOIN [AttributeValue] av ON av.[AttributeId] = @KeywordsAttributeId
     AND ',' + av.[Value] + ',' LIKE '%,' + CAST(dv.[Guid] AS varchar(36)) + ',%'
LEFT JOIN [BinaryFile] bf ON bf.[Id] = av.[EntityId] AND bf.[BinaryFileTypeId] = @FileTypeId
WHERE dv.[DefinedTypeId] = @TypeId
GROUP BY dv.[Guid], dv.[Value]
ORDER BY dv.[Value];",
                    new Guid( SystemGuid.KeywordsDefinedType ), new Guid( SystemGuid.ProFileType ), new Guid( SystemGuid.KeywordsAttribute ) ).ToList();

                return Ok( new { Keywords = rows } );
            }
        }

        /// <summary>
        /// Deletes the given keywords that no photo uses (live or deleted). Used ones, and Guids
        /// that aren't keywords, are skipped and counted.
        /// </summary>
        [HttpPost]
        [Authenticate]
        [System.Web.Http.Route( "Setup/Keywords/Delete" )]
        [Rock.SystemGuid.RestActionGuid( SystemGuid.SetupKeywordsDeleteRestAction )]
        public IHttpActionResult SetupKeywordsDelete( [FromBody] KeywordsDeleteRequest request )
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

            var guids = ( request?.Guids ?? new List<Guid>() ).Where( g => g != Guid.Empty ).Distinct().ToList();
            if ( !guids.Any() )
            {
                return BadRequest( "Choose at least one keyword." );
            }

            using ( var rockContext = new RockContext() )
            {
                var typeId = DefinedTypeCache.GetId( new Guid( SystemGuid.KeywordsDefinedType ) );
                var keywordsAttribute = AttributeCache.Get( new Guid( SystemGuid.KeywordsAttribute ) );
                var service = new DefinedValueService( rockContext );
                var keywords = service.Queryable().Where( v => v.DefinedTypeId == typeId && guids.Contains( v.Guid ) ).ToList();

                int deleted = 0;
                foreach ( var keyword in keywords )
                {
                    if ( IsKeywordUsed( rockContext, keywordsAttribute.Id, keyword.Guid ) || !service.CanDelete( keyword, out _ ) )
                    {
                        continue;
                    }

                    service.Delete( keyword );
                    deleted++;
                }

                rockContext.SaveChanges();
                return Ok( new { Deleted = deleted, Skipped = guids.Count - deleted } );
            }
        }

        /// <summary>
        /// Merges one keyword into another: every photo (live or deleted) with From gets Into
        /// instead (once), then From is deleted. Runs in one transaction.
        /// </summary>
        [HttpPost]
        [Authenticate]
        [System.Web.Http.Route( "Setup/Keywords/Merge" )]
        [Rock.SystemGuid.RestActionGuid( SystemGuid.SetupKeywordsMergeRestAction )]
        public IHttpActionResult SetupKeywordsMerge( [FromBody] KeywordsMergeRequest request )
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

            if ( request == null || request.From == Guid.Empty || request.Into == Guid.Empty || request.From == request.Into )
            {
                return BadRequest( "Choose two different keywords." );
            }

            using ( var rockContext = new RockContext() )
            {
                var typeId = DefinedTypeCache.GetId( new Guid( SystemGuid.KeywordsDefinedType ) );
                var service = new DefinedValueService( rockContext );
                var from = service.Queryable().FirstOrDefault( v => v.DefinedTypeId == typeId && v.Guid == request.From );
                var into = service.Queryable().FirstOrDefault( v => v.DefinedTypeId == typeId && v.Guid == request.Into );
                if ( from == null || into == null )
                {
                    return BadRequest( "Those aren't both keywords in the gallery." );
                }

                var keywordsAttribute = AttributeCache.Get( new Guid( SystemGuid.KeywordsAttribute ) );
                var fromText = from.Guid.ToString().ToLowerInvariant();
                var intoText = into.Guid.ToString().ToLowerInvariant();
                var values = new AttributeValueService( rockContext ).Queryable().AsNoTracking()
                    .Where( av => av.AttributeId == keywordsAttribute.Id && av.EntityId.HasValue && av.Value.Contains( fromText ) )
                    .Select( av => new { EntityId = av.EntityId.Value, av.Value } )
                    .ToList();

                int photos = 0;
                rockContext.WrapTransaction( () =>
                {
                    foreach ( var value in values )
                    {
                        var list = value.Value.Split( ',' ).Select( g => g.Trim().ToLowerInvariant() ).Where( g => g != string.Empty ).ToList();
                        if ( !list.Contains( fromText ) )
                        {
                            continue;
                        }

                        var merged = list.Select( g => g == fromText ? intoText : g ).Distinct().ToList();
                        Rock.Attribute.Helper.SaveAttributeValue( value.EntityId, keywordsAttribute, string.Join( ",", merged ), rockContext );
                        photos++;
                    }

                    service.Delete( from );
                    rockContext.SaveChanges();
                } );

                return Ok( new { Photos = photos, Into = into.Value } );
            }
        }

        /// <summary>True when any photo's keyword list holds the keyword.</summary>
        private static bool IsKeywordUsed( RockContext rockContext, int keywordsAttributeId, Guid keywordGuid )
        {
            var text = keywordGuid.ToString().ToLowerInvariant();
            return new AttributeValueService( rockContext ).Queryable()
                .Where( av => av.AttributeId == keywordsAttributeId && av.Value.Contains( text ) )
                .Select( av => av.Value )
                .ToList()
                .Any( v => v.Split( ',' ).Any( g => g.Trim().Equals( text, StringComparison.OrdinalIgnoreCase ) ) );
        }

        public class KeywordsDeleteRequest
        {
            public List<Guid> Guids { get; set; }
        }

        public class KeywordsMergeRequest
        {
            public Guid From { get; set; }
            public Guid Into { get; set; }
        }

        public class KeywordRow
        {
            public Guid Guid { get; set; }
            public string Value { get; set; }
            public int Photos { get; set; }
            public int DeletedPhotos { get; set; }
        }
    }
}
