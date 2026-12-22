using System;
using System.Collections.Generic;
using System.Data.Entity;
using System.IO;
using System.Linq;
using System.Net;
using System.Text;
using System.Text.RegularExpressions;
using System.Web.Http;

using Rock;
using Rock.Data;
using Rock.Model;
using Rock.Rest.Filters;
using Rock.Security;
using Rock.Web.Cache;

using Authorization = Rock.Security.Authorization;

namespace dev.uplands.PhotoGalleryPro.Rest
{
    /// <summary>
    /// Actions behind the setup page: a checklist, the storage container (tested before it is
    /// saved) and who may browse or upload. Only people who may view the setup page (Rock
    /// Administrators by default) or Rock administrators may call them.
    /// </summary>
    public partial class PhotoGalleryProController
    {
        /// <summary>The last migration this build ships. The checklist compares it with what Rock ran.</summary>
        private const int ExpectedMigration = 27;

        private const string ContainerNameKey = "AzureBlobContainerName";
        private const string FolderPathKey = "AzureBlobContainerFolderPath";

        /// <summary>Azure container names: 3-63 lowercase letters, digits and single hyphens, starting and ending with a letter or digit.</summary>
        private static readonly Regex ContainerNamePattern = new Regex( "^(?=.{3,63}$)[a-z0-9]+(-[a-z0-9]+)*$" );

        private const string AllUsersToken = "all-users";
        private const string AllSignedInToken = "all-signed-in";

        #region Info

        /// <summary>
        /// Everything the setup page shows: checklist items, storage settings, the security roles
        /// to choose from and who has browse and upload access now.
        /// </summary>
        [HttpGet]
        [Authenticate]
        [System.Web.Http.Route( "Setup/Info" )]
        [Rock.SystemGuid.RestActionGuid( SystemGuid.SetupInfoRestAction )]
        public IHttpActionResult SetupInfo()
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
                var assemblyName = typeof( PhotoGalleryProController ).Assembly.GetName().Name;
                var lastMigration = rockContext.Database
                    .SqlQuery<int?>( "SELECT MAX([MigrationNumber]) FROM [PluginMigration] WHERE [PluginAssemblyName] = @p0", assemblyName )
                    .FirstOrDefault();

                string imageSharp;
                try
                {
                    imageSharp = "OK, version " + GetImageSharpVersion() + " (" + RunImageSharpTest() + " byte test JPEG)";
                }
                catch ( Exception ex )
                {
                    imageSharp = "FAILED: " + ex.GetType().Name + ": " + ex.Message;
                }

                var job = new ServiceJobService( rockContext ).Get( new Guid( SystemGuid.ProcessPhotosJob ) );
                var app = GetApp( rockContext );
                var galleryPage = PageCache.Get( new Guid( SystemGuid.GalleryPage ) );

                return Ok( new
                {
                    Migrations = new { Ran = lastMigration, Expected = ExpectedMigration },
                    Server = new { Is64BitProcess = Environment.Is64BitProcess, ImageSharp = imageSharp },
                    Storage = GetStorage(),
                    Job = job == null ? null : new
                    {
                        job.Id,
                        job.Name,
                        job.IsActive,
                        job.CronExpression,
                        job.LastRunDateTime,
                        job.LastStatus,
                        job.LastStatusMessage
                    },
                    LavaApplication = app == null ? null : new { app.Id, app.Name, app.Slug, app.IsActive },
                    GalleryPage = galleryPage == null ? null : new
                    {
                        galleryPage.Id,
                        galleryPage.InternalName,
                        Route = galleryPage.PageRoutes.Select( r => r.Route ).FirstOrDefault()
                    },
                    Shortcodes = GetShortcodes( rockContext ),
                    Links = new
                    {
                        StorageProviders = PageUrl( Rock.SystemGuid.Page.FILE_STORAGE_PROVIDERS, null ),
                        ProFileType = PageUrl( Rock.SystemGuid.Page.FILE_TYPE, "BinaryFileTypeId=" + BinaryFileTypeCache.Get( new Guid( SystemGuid.ProFileType ) )?.Id ),
                        ResizedFileType = PageUrl( Rock.SystemGuid.Page.FILE_TYPE, "BinaryFileTypeId=" + BinaryFileTypeCache.Get( new Guid( SystemGuid.ResizedFileType ) )?.Id ),
                        Job = job == null ? null : PageUrl( Rock.SystemGuid.Page.SCHEDULED_JOB_DETAIL, "ServiceJobId=" + job.Id )
                    },
                    Photographers = GetPhotographersGroup( rockContext ),
                    SharePage = Rock.Web.SystemSettings.GetValue( SharePageSetting ) ?? string.Empty,
                    Roles = GetSecurityRoles( rockContext ),
                    Access = new
                    {
                        Browse = GetAllowTokens( rockContext, EntityTypeCache.Get<LavaApplication>().Id, app?.Id, "ExecuteView" ),
                        Download = GetAllowTokens( rockContext, EntityTypeCache.Get<Page>().Id, PageCache.Get( new Guid( SystemGuid.DownloadPage ) )?.Id, Authorization.VIEW ),
                        Upload = GetAllowTokens( rockContext, EntityTypeCache.Get<LavaApplication>().Id, app?.Id, "ExecuteEdit" ),
                        AlwaysIncluded = Rock.SystemGuid.Group.GROUP_ADMINISTRATORS.ToLower()
                    }
                } );
            }
        }

        /// <summary>
        /// The plugin's Lava shortcodes: whether each is installed and active, or which other shortcode holds its tag.
        /// </summary>
        private static object GetShortcodes( RockContext rockContext )
        {
            var ours = new[]
            {
                new { Tag = "photo", Guid = new Guid( SystemGuid.PhotoShortcode ) },
                new { Tag = "photobento", Guid = new Guid( SystemGuid.PhotoBentoShortcode ) },
                new { Tag = "photobanner", Guid = new Guid( SystemGuid.PhotoBannerShortcode ) },
                new { Tag = "photogallery", Guid = new Guid( SystemGuid.PhotoGalleryShortcode ) },
                new { Tag = "photoupload", Guid = new Guid( SystemGuid.PhotoUploadShortcode ) },
                new { Tag = "photoshare", Guid = new Guid( SystemGuid.PhotoShareShortcode ) }
            };
            var tags = ours.Select( o => o.Tag ).ToList();
            var rows = new LavaShortcodeService( rockContext ).Queryable().AsNoTracking()
                .Where( s => tags.Contains( s.TagName ) )
                .Select( s => new { s.TagName, s.Guid, s.IsActive, s.Name } )
                .ToList();

            return ours.Select( o =>
            {
                var mine = rows.FirstOrDefault( r => r.Guid == o.Guid );
                var other = rows.FirstOrDefault( r => r.Guid != o.Guid && r.TagName == o.Tag );
                return new
                {
                    o.Tag,
                    Installed = mine != null,
                    IsActive = mine != null && mine.IsActive,
                    TakenBy = mine == null && other != null ? other.Name : null
                };
            } ).ToList();
        }

        /// <summary>
        /// The provider's settings (never the account name or key) and each File Type's container and folder.
        /// </summary>
        private static object GetStorage()
        {
            var provider = Rock.Storage.ProviderContainer.GetComponent( typeof( Rock.Storage.Provider.AzureBlobStorage ).FullName );
            var pro = BinaryFileTypeCache.Get( new Guid( SystemGuid.ProFileType ) );
            var resized = BinaryFileTypeCache.Get( new Guid( SystemGuid.ResizedFileType ) );

            return new
            {
                Provider = provider == null ? null : new
                {
                    provider.IsActive,
                    HasAccountName = !string.IsNullOrWhiteSpace( provider.GetAttributeValue( "AccountName" ) ),
                    HasAccountKey = !string.IsNullOrWhiteSpace( provider.GetAttributeValue( "AccountKey" ) ),
                    DefaultContainerName = provider.GetAttributeValue( "DefaultContainerName" ),
                    CustomDomain = provider.GetAttributeValue( "CustomDomain" )
                },
                ProviderEntityTypeId = EntityTypeCache.Get( typeof( Rock.Storage.Provider.AzureBlobStorage ) )?.Id,
                FileTypes = new[] { pro, resized }
                    .Where( t => t != null )
                    .Select( t => new
                    {
                        t.Id,
                        t.Name,
                        UsesAzure = t.StorageEntityTypeId.HasValue
                            && EntityTypeCache.Get( t.StorageEntityTypeId.Value )?.Name == typeof( Rock.Storage.Provider.AzureBlobStorage ).FullName,
                        Container = t.GetAttributeValue( ContainerNameKey ),
                        Folder = t.GetAttributeValue( FolderPathKey )
                    } )
                    .ToList()
            };
        }

        public class RoleRow
        {
            public string Guid { get; set; }
            public string Name { get; set; }
            public int Members { get; set; }
        }

        private static List<RoleRow> GetSecurityRoles( RockContext rockContext )
        {
            var securityRoleTypeId = GroupTypeCache.Get( Rock.SystemGuid.GroupType.GROUPTYPE_SECURITY_ROLE.AsGuid() )?.Id ?? 0;

            return rockContext.Database.SqlQuery<RoleRow>( @"
SELECT LOWER(CAST(g.[Guid] AS varchar(36))) AS [Guid], g.[Name],
       (SELECT COUNT(*) FROM [GroupMember] gm WHERE gm.[GroupId] = g.[Id] AND gm.[GroupMemberStatus] = 1 AND gm.[IsArchived] = 0) AS [Members]
FROM [Group] g
WHERE g.[IsActive] = 1 AND g.[IsArchived] = 0
  AND (g.[IsSecurityRole] = 1 OR g.[GroupTypeId] = @p0)
ORDER BY g.[Name]", securityRoleTypeId ).ToList();
        }

        /// <summary>The Allow rules on one entity and action, as tokens: role Guids, all-users, all-signed-in.</summary>
        private static List<string> GetAllowTokens( RockContext rockContext, int entityTypeId, int? entityId, string action )
        {
            if ( !entityId.HasValue )
            {
                return new List<string>();
            }

            return new AuthService( rockContext ).GetAuths( entityTypeId, entityId.Value, action )
                .AsNoTracking()
                .Where( a => a.AllowOrDeny == "A" )
                .Select( a => new { a.SpecialRole, GroupGuid = a.Group != null ? ( Guid? ) a.Group.Guid : null } )
                .ToList()
                .Select( a => a.GroupGuid.HasValue
                    ? a.GroupGuid.Value.ToString().ToLower()
                    : a.SpecialRole == SpecialRole.AllUsers ? AllUsersToken
                    : a.SpecialRole == SpecialRole.AllAuthenticatedUsers ? AllSignedInToken
                    : null )
                .Where( t => t != null )
                .Distinct()
                .ToList();
        }

        /// <summary>/page/{id}[?query] for one of Rock's pages, or null when the page is missing.</summary>
        private static string PageUrl( string pageGuid, string query )
        {
            var page = PageCache.Get( new Guid( pageGuid ) );
            if ( page == null )
            {
                return null;
            }

            return "/page/" + page.Id + ( string.IsNullOrEmpty( query ) ? string.Empty : "?" + query );
        }

        private static LavaApplication GetApp( RockContext rockContext )
        {
            return new LavaApplicationService( rockContext ).Get( new Guid( SystemGuid.LavaApplication ) );
        }

        #endregion

        #region Storage

        public class StorageRequest
        {
            /// <summary>Container for both File Types; blank = the provider's Default Container Name.</summary>
            public string Container { get; set; }

            /// <summary>False = test only.</summary>
            public bool Save { get; set; }
        }

        /// <summary>
        /// Writes, reads back and deletes a small test file in each File Type's folder of the given
        /// container (nothing is added to Rock's database). With Save and every test passing,
        /// sets that container on both File Types. Files already uploaded keep the container
        /// stored on each of them.
        /// </summary>
        [HttpPost]
        [Authenticate]
        [System.Web.Http.Route( "Setup/Storage" )]
        [Rock.SystemGuid.RestActionGuid( SystemGuid.SetupStorageRestAction )]
        public IHttpActionResult SetupStorage( [FromBody] StorageRequest request )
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

            var container = ( request?.Container ?? string.Empty ).Trim();
            if ( container.Length > 0 && !ContainerNamePattern.IsMatch( container ) )
            {
                return Ok( new
                {
                    Passed = false,
                    Saved = false,
                    Message = "Not a valid Azure container name: use 3 to 63 lowercase letters, digits and single hyphens, starting and ending with a letter or digit."
                } );
            }

            var provider = Rock.Storage.ProviderContainer.GetComponent( typeof( Rock.Storage.Provider.AzureBlobStorage ).FullName );
            if ( provider == null || !provider.IsActive )
            {
                return Ok( new { Passed = false, Saved = false, Message = "Rock's Azure Blob Storage provider is not active." } );
            }

            var effective = container.Length > 0 ? container : provider.GetAttributeValue( "DefaultContainerName" );
            if ( string.IsNullOrWhiteSpace( effective ) )
            {
                return Ok( new { Passed = false, Saved = false, Message = "No container given, and the provider has no Default Container Name." } );
            }

            var fileTypes = new[] { SystemGuid.ProFileType, SystemGuid.ResizedFileType }
                .Select( g => BinaryFileTypeCache.Get( new Guid( g ) ) )
                .Where( t => t != null )
                .ToList();

            var steps = new List<object>();
            var passed = true;
            foreach ( var fileType in fileTypes )
            {
                var result = TestStorage( provider, container, fileType.GetAttributeValue( FolderPathKey ) );
                steps.Add( new { FileType = fileType.Name, Container = effective, Folder = fileType.GetAttributeValue( FolderPathKey ), result.Passed, result.Message } );
                passed &= result.Passed;
            }

            var saved = false;
            if ( passed && request != null && request.Save )
            {
                using ( var rockContext = new RockContext() )
                {
                    var service = new BinaryFileTypeService( rockContext );
                    foreach ( var cached in fileTypes )
                    {
                        var fileType = service.Get( cached.Id );
                        fileType.LoadAttributes( rockContext );
                        fileType.SetAttributeValue( ContainerNameKey, container );
                        fileType.SaveAttributeValue( ContainerNameKey, rockContext );
                        BinaryFileTypeCache.Remove( fileType.Id );
                    }
                }

                saved = true;
            }

            return Ok( new
            {
                Passed = passed,
                Saved = saved,
                Message = passed
                    ? ( saved ? "Saved. New uploads go to " + effective + "." : "Test passed. Nothing was changed." )
                    : "The test failed, so nothing was changed.",
                Steps = steps
            } );
        }

        private class TestResult
        {
            public bool Passed;
            public string Message;
        }

        /// <summary>
        /// Write, read back and delete one small file through Rock's provider, as an unsaved
        /// BinaryFile that carries its own container and folder.
        /// </summary>
        private static TestResult TestStorage( Rock.Storage.ProviderComponent provider, string container, string folder )
        {
            var content = Encoding.UTF8.GetBytes( "Photo Gallery Pro storage test " + RockDateTime.Now.ToString( "s" ) );
            var testFile = new BinaryFile
            {
                Guid = Guid.NewGuid(),
                FileName = "pgp-storage-test.txt",
                MimeType = "text/plain",
                StorageEntitySettings = Newtonsoft.Json.JsonConvert.SerializeObject( new Dictionary<string, string>
                {
                    { ContainerNameKey, container },
                    { FolderPathKey, ( folder ?? string.Empty ).Replace( "\\", "/" ).TrimEnd( '/' ) }
                } )
            };

            var step = "write";
            try
            {
                testFile.ContentStream = new MemoryStream( content );
                provider.SaveContent( testFile );

                step = "read back";
                byte[] readBack;
                using ( var stream = provider.GetContentStream( testFile ) )
                {
                    if ( stream == null )
                    {
                        return new TestResult { Passed = false, Message = "Wrote the file, but could not read it back." };
                    }

                    using ( var copy = new MemoryStream() )
                    {
                        stream.CopyTo( copy );
                        readBack = copy.ToArray();
                    }
                }

                if ( !readBack.SequenceEqual( content ) )
                {
                    return new TestResult { Passed = false, Message = "Read back different content." };
                }

                step = "delete";
                provider.DeleteContent( testFile );

                return new TestResult { Passed = true, Message = "Write, read and delete OK." };
            }
            catch ( Exception ex )
            {
                var inner = ex.GetBaseException();
                var message = inner.Message;
                if ( message.IndexOf( "ContainerNotFound", StringComparison.OrdinalIgnoreCase ) >= 0
                     || message.IndexOf( "container does not exist", StringComparison.OrdinalIgnoreCase ) >= 0 )
                {
                    message = "The container does not exist in Azure. Create it in the storage account first (Rock does not create containers).";
                }
                else if ( message.Length > 300 )
                {
                    message = message.Substring( 0, 300 ) + "…";
                }

                return new TestResult { Passed = false, Message = "Failed to " + step + ": " + message };
            }
        }

        #endregion

        #region Roles

        public class RolesRequest
        {
            /// <summary>Who may browse: role Guids, all-users or all-signed-in.</summary>
            public List<string> Browse { get; set; }

            /// <summary>
            /// Who may download (they may also browse). Null (an older setup page) means the
            /// same as Browse, as before Download was its own choice.
            /// </summary>
            public List<string> Download { get; set; }

            /// <summary>Who may upload and edit (they may also browse).</summary>
            public List<string> Upload { get; set; }
        }

        /// <summary>
        /// Replaces the rules for browsing, downloading and uploading. Rock Administrators are always included.
        /// Browse: Lava app Execute View, gallery page View.
        /// Download: download page View (CanDownload, the Download endpoint and the gallery's Download button read it).
        /// Upload: Lava app Execute Edit, Photo Gallery Pro File Type Edit, keyword Defined Type Edit.
        /// Upload includes Download, and Download includes Browse.
        /// Each gets one Allow rule per choice, then Deny All Users (unless All Users is chosen).
        /// </summary>
        [HttpPost]
        [Authenticate]
        [System.Web.Http.Route( "Setup/Roles" )]
        [Rock.SystemGuid.RestActionGuid( SystemGuid.SetupRolesRestAction )]
        public IHttpActionResult SetupRoles( [FromBody] RolesRequest request )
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
                var roles = GetSecurityRoles( rockContext ).ToDictionary( r => r.Guid, r => r.Name );

                List<string> Clean( IEnumerable<string> tokens )
                {
                    return ( tokens ?? Enumerable.Empty<string>() )
                        .Select( t => ( t ?? string.Empty ).Trim().ToLower() )
                        .Where( t => t == AllUsersToken || t == AllSignedInToken || roles.ContainsKey( t ) )
                        .Distinct()
                        .ToList();
                }

                var admins = Rock.SystemGuid.Group.GROUP_ADMINISTRATORS.ToLower();
                var upload = Clean( request?.Upload );
                var browse = Clean( request?.Browse );
                var download = request?.Download == null ? browse : Clean( request.Download );

                // Admins always; uploaders may also download, downloaders may also browse
                upload = new[] { admins }.Concat( upload ).Distinct().ToList();
                download = new[] { admins }.Concat( upload ).Concat( download ).Distinct().ToList();
                browse = new[] { admins }.Concat( download ).Concat( browse ).Distinct().ToList();

                var app = GetApp( rockContext );
                var galleryPage = PageCache.Get( new Guid( SystemGuid.GalleryPage ) );
                var downloadPage = PageCache.Get( new Guid( SystemGuid.DownloadPage ) );
                var proType = BinaryFileTypeCache.Get( new Guid( SystemGuid.ProFileType ) );
                var keywords = DefinedTypeCache.Get( new Guid( SystemGuid.KeywordsDefinedType ) );

                var appTypeId = EntityTypeCache.Get<LavaApplication>().Id;
                var pageTypeId = EntityTypeCache.Get<Page>().Id;

                var targets = new List<Tuple<int, int?, string, List<string>, string>>
                {
                    Tuple.Create( appTypeId, app?.Id, "ExecuteView", browse, "Gallery (Execute View)" ),
                    Tuple.Create( pageTypeId, galleryPage?.Id, Authorization.VIEW, browse, "Gallery page" ),
                    Tuple.Create( pageTypeId, downloadPage?.Id, Authorization.VIEW, download, "Download page" ),
                    Tuple.Create( appTypeId, app?.Id, "ExecuteEdit", upload, "Gallery (Execute Edit)" ),
                    Tuple.Create( EntityTypeCache.Get<BinaryFileType>().Id, proType?.Id, Authorization.EDIT, upload, "Photo Gallery Pro File Type" ),
                    Tuple.Create( EntityTypeCache.Get<DefinedType>().Id, keywords?.Id, Authorization.EDIT, upload, "Keyword list" )
                };

                var groupIds = rockContext.Database.SqlQuery<GroupIdRow>( @"
SELECT LOWER(CAST([Guid] AS varchar(36))) AS [Guid], [Id] FROM [Group]
WHERE [IsActive] = 1 AND [IsArchived] = 0" )
                    .ToList()
                    .Where( g => roles.ContainsKey( g.Guid ) )
                    .ToDictionary( g => g.Guid, g => g.Id );

                var authService = new AuthService( rockContext );
                var changed = new List<string>();
                var missing = new List<string>();

                foreach ( var target in targets )
                {
                    if ( !target.Item2.HasValue )
                    {
                        missing.Add( target.Item5 );
                        continue;
                    }

                    var existing = authService.GetAuths( target.Item1, target.Item2.Value, target.Item3 ).ToList();
                    authService.DeleteRange( existing );

                    var order = 0;
                    foreach ( var token in target.Item4 )
                    {
                        var auth = new Auth
                        {
                            EntityTypeId = target.Item1,
                            EntityId = target.Item2.Value,
                            Action = target.Item3,
                            AllowOrDeny = "A",
                            Order = order++
                        };

                        if ( token == AllUsersToken )
                        {
                            auth.SpecialRole = SpecialRole.AllUsers;
                        }
                        else if ( token == AllSignedInToken )
                        {
                            auth.SpecialRole = SpecialRole.AllAuthenticatedUsers;
                        }
                        else
                        {
                            auth.SpecialRole = SpecialRole.None;
                            auth.GroupId = groupIds[token];
                        }

                        authService.Add( auth );
                    }

                    if ( !target.Item4.Contains( AllUsersToken ) )
                    {
                        authService.Add( new Auth
                        {
                            EntityTypeId = target.Item1,
                            EntityId = target.Item2.Value,
                            Action = target.Item3,
                            AllowOrDeny = "D",
                            SpecialRole = SpecialRole.AllUsers,
                            Order = order
                        } );
                    }

                    changed.Add( target.Item5 );
                }

                rockContext.SaveChanges();

                foreach ( var target in targets.Where( t => t.Item2.HasValue ) )
                {
                    Authorization.RefreshAction( target.Item1, target.Item2.Value, target.Item3 );
                }

                return Ok( new
                {
                    Saved = true,
                    Browse = browse.Select( t => Describe( t, roles ) ).ToList(),
                    Download = download.Select( t => Describe( t, roles ) ).ToList(),
                    Upload = upload.Select( t => Describe( t, roles ) ).ToList(),
                    Updated = changed,
                    Missing = missing
                } );
            }
        }

        public class GroupIdRow
        {
            public string Guid { get; set; }
            public int Id { get; set; }
        }

        private static string Describe( string token, Dictionary<string, string> roles )
        {
            if ( token == AllUsersToken )
            {
                return "All Users";
            }

            if ( token == AllSignedInToken )
            {
                return "All signed-in people";
            }

            return roles.TryGetValue( token, out var name ) ? name : token;
        }

        #endregion

        /// <summary>Who may use the setup page and its actions: anyone allowed to view the setup page, or a Rock administrator.</summary>
        private static bool CanSetup( Person person )
        {
            if ( new GlobalDefault().IsAuthorized( Authorization.ADMINISTRATE, person ) )
            {
                return true;
            }

            var page = PageCache.Get( new Guid( SystemGuid.SetupPage ) );
            return page != null && page.IsAuthorized( Authorization.VIEW, person );
        }
    }
}
