using System;
using System.Collections.Generic;
using System.Linq;
using System.Net;
using System.Web.Http;

using Rock;
using Rock.Data;
using Rock.Rest.Filters;
using Rock.Web;

namespace dev.uplands.PhotoGalleryPro.Rest
{
    /// <summary>
    /// The Photographers group: any group (security role, serving team or other) whose active
    /// members can be chosen as a photo's photographer. Stored as a Rock system setting so the
    /// gallery's Lava can read it with SQL (Attribute, EntityTypeQualifierColumn 'SystemSetting').
    /// </summary>
    public partial class PhotoGalleryProController
    {
        /// <summary>System setting key; the web files use the same literal.</summary>
        public const string PhotographersGroupSetting = "dev_uplands.PhotoGalleryPro.PhotographersGroup";

        public class GroupRow
        {
            public string Guid { get; set; }
            public string Name { get; set; }
            public string GroupType { get; set; }
            public string Parent { get; set; }
            public int Members { get; set; }
        }

        private const string GroupRowSql = @"
SELECT TOP 25 LOWER(CAST(g.[Guid] AS varchar(36))) AS [Guid], g.[Name], gt.[Name] AS [GroupType],
       ISNULL(pg.[Name], '') AS [Parent],
       (SELECT COUNT(*) FROM [GroupMember] gm WHERE gm.[GroupId] = g.[Id] AND gm.[GroupMemberStatus] = 1 AND gm.[IsArchived] = 0) AS [Members]
FROM [Group] g
INNER JOIN [GroupType] gt ON gt.[Id] = g.[GroupTypeId]
LEFT JOIN [Group] pg ON pg.[Id] = g.[ParentGroupId]
WHERE g.[IsActive] = 1 AND g.[IsArchived] = 0";

        /// <summary>The chosen group, or null when none is chosen (or it was deleted or archived).</summary>
        private static GroupRow GetPhotographersGroup( RockContext rockContext )
        {
            var guid = SystemSettings.GetValue( PhotographersGroupSetting ).AsGuidOrNull();
            if ( !guid.HasValue )
            {
                return null;
            }

            return rockContext.Database
                .SqlQuery<GroupRow>( GroupRowSql + " AND g.[Guid] = @p0", guid.Value )
                .FirstOrDefault();
        }

        /// <summary>Active groups whose name contains the text, for the setup page's group search.</summary>
        [HttpGet]
        [Authenticate]
        [System.Web.Http.Route( "Setup/Groups" )]
        [Rock.SystemGuid.RestActionGuid( SystemGuid.SetupGroupsRestAction )]
        public IHttpActionResult SetupGroups( [FromUri] string q = null )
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

            var text = ( q ?? string.Empty ).Trim();
            if ( text.Length < 2 )
            {
                return Ok( new List<GroupRow>() );
            }

            using ( var rockContext = new RockContext() )
            {
                var like = "%" + text.Replace( "[", "[[]" ).Replace( "%", "[%]" ).Replace( "_", "[_]" ) + "%";
                var rows = rockContext.Database
                    .SqlQuery<GroupRow>( GroupRowSql + " AND g.[Name] LIKE @p0 ORDER BY g.[Name], pg.[Name]", like )
                    .ToList();
                return Ok( rows );
            }
        }

        public class PhotographersRequest
        {
            /// <summary>The group's Guid; blank clears the setting (the Photographer field is then hidden).</summary>
            public string Group { get; set; }
        }

        /// <summary>Saves (or clears) the Photographers group.</summary>
        [HttpPost]
        [Authenticate]
        [System.Web.Http.Route( "Setup/Photographers" )]
        [Rock.SystemGuid.RestActionGuid( SystemGuid.SetupPhotographersRestAction )]
        public IHttpActionResult SetupPhotographers( [FromBody] PhotographersRequest request )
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

            var guid = ( request?.Group ?? string.Empty ).AsGuidOrNull();
            using ( var rockContext = new RockContext() )
            {
                if ( guid.HasValue )
                {
                    var found = rockContext.Database
                        .SqlQuery<GroupRow>( GroupRowSql + " AND g.[Guid] = @p0", guid.Value )
                        .FirstOrDefault();
                    if ( found == null )
                    {
                        return BadRequest( "That group was not found, or it is inactive or archived." );
                    }
                }

                SystemSettings.SetValue( PhotographersGroupSetting, guid.HasValue ? guid.Value.ToString().ToLower() : string.Empty );
                return Ok( GetPhotographersGroup( rockContext ) );
            }
        }
    }
}
