using System;
using System.Collections.Generic;
using System.Data.Entity;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Net;
using System.Net.Http;
using System.Runtime;
using System.Runtime.CompilerServices;
using System.Web.Http;

using Rock;
using Rock.Data;
using Rock.Model;
using Rock.Rest;
using Rock.Rest.Filters;
using Rock.Security;
using Rock.Web.Cache;

using dev.uplands.PhotoGalleryPro.Processing;

using SixLabors.ImageSharp;
using SixLabors.ImageSharp.Formats.Jpeg;
using SixLabors.ImageSharp.PixelFormats;
using SixLabors.ImageSharp.Processing;

namespace dev.uplands.PhotoGalleryPro.Rest
{
    /// <summary>
    /// REST endpoints for Photo Gallery Pro. Every action needs a signed-in person
    /// who may edit the Photo Gallery Pro File Type (or a Rock administrator).
    /// </summary>
    [RoutePrefix( "api/dev_uplands/PhotoGalleryPro" )]
    [Rock.SystemGuid.RestControllerGuid( SystemGuid.RestController )]
    public partial class PhotoGalleryProController : ApiControllerBase
    {
        /// <summary>
        /// Reports whether the plugin is loaded, whether this server can process photos
        /// (versions, 64-bit, memory, an ImageSharp resize-and-encode test) and whether
        /// the Rock objects the migrations create are in place. With <paramref name="pageId"/>,
        /// also reports that page's Guid, site and layout (to place the gallery page under it).
        /// </summary>
        [HttpGet]
        [Authenticate]
        [System.Web.Http.Route( "Status" )]
        [Rock.SystemGuid.RestActionGuid( SystemGuid.StatusRestAction )]
        public IHttpActionResult Status( [FromUri] int? pageId = null )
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

            string imageSharpVersion = null;
            string imageSharpTest;
            try
            {
                imageSharpVersion = GetImageSharpVersion();
                imageSharpTest = "OK (" + RunImageSharpTest() + " byte JPEG)";
            }
            catch ( Exception ex )
            {
                imageSharpTest = "FAILED: " + ex.GetType().Name + ": " + ex.Message;
            }

            long workingSetMb;
            using ( var process = Process.GetCurrentProcess() )
            {
                workingSetMb = process.WorkingSet64 / 1048576;
            }

            var assembly = typeof( PhotoGalleryProController ).Assembly.GetName();

            object setup;
            try
            {
                setup = GetSetup( person, assembly.Name, pageId );
            }
            catch ( Exception ex )
            {
                setup = "FAILED: " + ex.ToString();
            }

            object processing;
            try
            {
                processing = GetProcessing();
            }
            catch ( Exception ex )
            {
                processing = "FAILED: " + ex.GetType().Name + ": " + ex.Message;
            }

            return Ok( new
            {
                Plugin = assembly.Name,
                Version = assembly.Version.ToString(),
                RockAssemblyVersion = typeof( RockContext ).Assembly.GetName().Version.ToString(),
                ImageSharpVersion = imageSharpVersion,
                ImageSharpTest = imageSharpTest,
                Is64BitProcess = Environment.Is64BitProcess,
                ProcessorCount = Environment.ProcessorCount,
                ServerGC = GCSettings.IsServerGC,
                WorkingSetMb = workingSetMb,
                Setup = setup,
                Processing = processing,
                ServerTime = DateTime.Now.ToString( "s" )
            } );
        }

        /// <summary>
        /// Starts processing waiting photos in the background and returns at once.
        /// With <paramref name="guid"/>, that photo is first put back in the queue
        /// with a fresh set of attempts (Retry after Failed, or Reprocess).
        /// </summary>
        [HttpPost]
        [Authenticate]
        [System.Web.Http.Route( "Process" )]
        [Rock.SystemGuid.RestActionGuid( SystemGuid.ProcessRestAction )]
        public IHttpActionResult StartProcessing( [FromUri] Guid? guid = null )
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

            if ( guid.HasValue && !PhotoProcessor.Requeue( guid.Value ) )
            {
                return NotFound();
            }

            var wasRunning = PhotoProcessor.IsRunning;
            System.Web.Hosting.HostingEnvironment.QueueBackgroundWorkItem( cancellationToken => PhotoProcessor.RunPendingInBackground( cancellationToken ) );

            return Ok( new
            {
                Started = true,
                // A run already in progress picks up new photos before it ends.
                AlreadyRunning = wasRunning,
                Requeued = guid
            } );
        }

        private static object GetProcessing()
        {
            object job = null;
            using ( var rockContext = new RockContext() )
            {
                var serviceJob = new ServiceJobService( rockContext ).Get( new Guid( SystemGuid.ProcessPhotosJob ) );
                if ( serviceJob != null )
                {
                    job = new
                    {
                        serviceJob.Id,
                        serviceJob.IsActive,
                        serviceJob.CronExpression,
                        serviceJob.LastRunDateTime,
                        serviceJob.LastStatus,
                        serviceJob.LastStatusMessage
                    };
                }
            }

            return new
            {
                IsRunning = PhotoProcessor.IsRunning,
                MaxMegapixels = PhotoProcessor.GetMaxMegapixels(),
                Counts = PhotoProcessor.GetCounts(),
                Leftovers = OrphanSweeper.Preview(),
                LastSweep = OrphanSweeper.LastResult,
                Job = job,
                RecentPhotos = GetRecentPhotos()
            };
        }

        /// <summary>
        /// The 5 newest originals (deleted ones included) with their status and the stored
        /// size and modified time of each rendition, read from Rock, not from any cache.
        /// </summary>
        private static object GetRecentPhotos()
        {
            var proType = BinaryFileTypeCache.Get( new Guid( SystemGuid.ProFileType ) );
            if ( proType == null )
            {
                return null;
            }

            using ( var rockContext = new RockContext() )
            {
                var service = new BinaryFileService( rockContext );

                var originals = service.Queryable().AsNoTracking()
                    .Where( f => f.BinaryFileTypeId == proType.Id )
                    .OrderByDescending( f => f.Id )
                    .Take( 5 )
                    .ToList();

                var photos = new List<object>();
                foreach ( var original in originals )
                {
                    original.LoadAttributes( rockContext );
                    var thumbnailGuid = original.GetAttributeValue( AttributeKey.Thumbnail ).AsGuidOrNull();
                    var midResGuid = original.GetAttributeValue( AttributeKey.MidRes ).AsGuidOrNull();

                    photos.Add( new
                    {
                        original.Id,
                        original.Guid,
                        original.FileName,
                        original.IsTemporary,
                        FileSizeKb = original.FileSize / 1024,
                        original.Width,
                        original.Height,
                        Status = original.GetAttributeValue( AttributeKey.Status ),
                        Detail = PhotoStatusDetail.Parse( original.GetAttributeValue( AttributeKey.StatusDetail ) ),
                        Thumbnail = GetRendition( service, thumbnailGuid ),
                        MidRes = GetRendition( service, midResGuid )
                    } );
                }

                return photos;
            }
        }

        private static object GetRendition( BinaryFileService service, Guid? guid )
        {
            if ( !guid.HasValue )
            {
                return null;
            }

            var file = service.Queryable().AsNoTracking().FirstOrDefault( f => f.Guid == guid.Value );
            if ( file == null )
            {
                return new { Guid = guid.Value, Missing = true };
            }

            return new
            {
                file.Guid,
                file.FileName,
                FileSizeKb = file.FileSize / 1024,
                file.Width,
                file.Height,
                file.CreatedDateTime,
                file.ModifiedDateTime,
                Url = "/GetImage.ashx?guid=" + file.Guid
            };
        }

        /// <summary>
        /// Editors of the Photo Gallery Pro File Type may use these endpoints.
        /// Rock administrators always may (and are the only ones before the File Type exists).
        /// </summary>
        /// <summary>
        /// Download sizes, smallest first. Medium and Large are offered only when the original is
        /// larger than they are; Thumb needs a processed thumbnail, Large the mid-res file.
        /// </summary>
        private const int MediumLongEdge = 1920;

        /// <summary>
        /// Logs a download of a photo (Rock interaction in the "Photo Gallery Pro Downloads"
        /// channel: component = the photo, operation Download, the person, size and pixel size),
        /// then redirects to Rock's own handler for that size: GetFile.ashx as an attachment for
        /// Thumb, Large and Original, GetImage.ashx (1920 px long edge) for Medium.
        /// Allowed for whoever may view the Photo Download page, and for gallery editors.
        /// </summary>
        [HttpGet]
        [Authenticate]
        [System.Web.Http.Route( "Download" )]
        [Rock.SystemGuid.RestActionGuid( SystemGuid.DownloadRestAction )]
        public HttpResponseMessage Download( [FromUri] string guid, [FromUri] string size = "original" )
        {
            var person = GetPerson();
            if ( person == null )
            {
                return new HttpResponseMessage( HttpStatusCode.Unauthorized );
            }

            if ( !CanDownload( person ) )
            {
                return new HttpResponseMessage( HttpStatusCode.Forbidden );
            }

            var photoGuid = guid.AsGuidOrNull();
            var proType = BinaryFileTypeCache.Get( new Guid( SystemGuid.ProFileType ) );
            var resizedType = BinaryFileTypeCache.Get( new Guid( SystemGuid.ResizedFileType ) );
            var channel = InteractionChannelCache.Get( new Guid( SystemGuid.DownloadInteractionChannel ) );
            if ( photoGuid == null || proType == null || resizedType == null || channel == null )
            {
                return new HttpResponseMessage( HttpStatusCode.BadRequest );
            }

            size = ( size ?? string.Empty ).Trim().ToLowerInvariant();

            using ( var rockContext = new RockContext() )
            {
                var service = new BinaryFileService( rockContext );
                var original = service.Queryable().AsNoTracking()
                    .FirstOrDefault( f => f.Guid == photoGuid.Value && f.BinaryFileTypeId == proType.Id && !f.IsTemporary );
                if ( original == null )
                {
                    return new HttpResponseMessage( HttpStatusCode.NotFound );
                }

                original.LoadAttributes( rockContext );
                var thumbGuid = original.GetAttributeValue( AttributeKey.Thumbnail ).AsGuidOrNull();
                var midGuid = original.GetAttributeValue( AttributeKey.MidRes ).AsGuidOrNull();
                var renditions = service.Queryable().AsNoTracking()
                    .Where( f => f.BinaryFileTypeId == resizedType.Id && ( f.Guid == thumbGuid || f.Guid == midGuid ) )
                    .Select( f => new { f.Guid, f.Width, f.Height } )
                    .ToList();
                var thumb = renditions.FirstOrDefault( r => r.Guid == thumbGuid );
                var mid = renditions.FirstOrDefault( r => r.Guid == midGuid );

                int width = original.Width ?? 0;
                int height = original.Height ?? 0;
                int longEdge = Math.Max( width, height );

                string label;
                string url;
                switch ( size )
                {
                    case "thumb":
                        if ( thumb == null )
                        {
                            return new HttpResponseMessage( HttpStatusCode.NotFound );
                        }

                        label = "Thumb";
                        width = thumb.Width ?? 0;
                        height = thumb.Height ?? 0;
                        url = "/GetFile.ashx?guid=" + thumb.Guid + "&attachment=true";
                        break;

                    case "medium":
                        if ( longEdge <= MediumLongEdge )
                        {
                            return new HttpResponseMessage( HttpStatusCode.NotFound );
                        }

                        label = "Medium";
                        width = ( int ) Math.Round( width * ( double ) MediumLongEdge / longEdge );
                        height = ( int ) Math.Round( height * ( double ) MediumLongEdge / longEdge );
                        // From the mid-res when there is one, so GetImage never resizes a large original
                        url = "/GetImage.ashx?guid=" + ( mid != null ? mid.Guid : original.Guid )
                            + "&w=" + MediumLongEdge + "&h=" + MediumLongEdge + "&mode=max";
                        break;

                    case "large":
                        if ( mid == null )
                        {
                            return new HttpResponseMessage( HttpStatusCode.NotFound );
                        }

                        label = "Large";
                        width = mid.Width ?? 0;
                        height = mid.Height ?? 0;
                        url = "/GetFile.ashx?guid=" + mid.Guid + "&attachment=true";
                        break;

                    case "original":
                        label = "Original";
                        url = "/GetFile.ashx?guid=" + original.Guid + "&attachment=true";
                        break;

                    default:
                        return new HttpResponseMessage( HttpStatusCode.BadRequest );
                }

                // Rock's interaction queue writes it in the background, with the browser, IP and session
                new Rock.Transactions.InteractionTransaction( new Rock.Transactions.InteractionTransactionInfo
                {
                    InteractionChannelId = channel.Id,
                    ComponentEntityId = original.Id,
                    ComponentName = original.FileName,
                    InteractionOperation = "Download",
                    InteractionSummary = label + " · " + width + " × " + height,
                    InteractionData = size,
                    PersonAliasId = person.PrimaryAliasId,
                    LogCrawlers = true
                } ).Enqueue();

                var response = new HttpResponseMessage( HttpStatusCode.Redirect );
                response.Headers.Location = new Uri( url, UriKind.Relative );
                // Every click must reach this action to be logged
                response.Headers.CacheControl = new System.Net.Http.Headers.CacheControlHeaderValue { NoStore = true, NoCache = true };
                return response;
            }
        }

        private static bool CanDownload( Person person )
        {
            if ( CanUse( person ) )
            {
                return true;
            }

            var page = PageCache.Get( new Guid( SystemGuid.DownloadPage ) );
            return page != null && page.IsAuthorized( Rock.Security.Authorization.VIEW, person );
        }

        private static bool CanUse( Person person )
        {
            var proFileType = BinaryFileTypeCache.Get( new Guid( SystemGuid.ProFileType ) );
            if ( proFileType != null && proFileType.IsAuthorized( Rock.Security.Authorization.EDIT, person ) )
            {
                return true;
            }

            return new GlobalDefault().IsAuthorized( Rock.Security.Authorization.ADMINISTRATE, person );
        }

        #region Setup report

        private static object GetSetup( Person person, string assemblyName, int? pageId )
        {
            using ( var rockContext = new RockContext() )
            {
                var keywordsType = DefinedTypeCache.Get( new Guid( SystemGuid.KeywordsDefinedType ) );

                return new
                {
                    LastMigration = Safe( () => rockContext.Database
                        .SqlQuery<int?>( "SELECT MAX([MigrationNumber]) FROM [PluginMigration] WHERE [PluginAssemblyName] = @p0", assemblyName )
                        .FirstOrDefault() ),
                    PluginMigrations = Safe( () => rockContext.Database
                        .SqlQuery<PluginMigrationRow>( @"
SELECT [PluginAssemblyName], [MigrationNumber], [MigrationName]
FROM [PluginMigration]
WHERE [PluginAssemblyName] LIKE 'dev.uplands%'
ORDER BY [PluginAssemblyName], [MigrationNumber]" )
                        .ToList() ),
                    MigrationErrors = Safe( () => GetMigrationErrors( rockContext ) ),
                    KeywordsDefinedType = Safe( () => keywordsType == null
                        ? null
                        : new { keywordsType.Id, keywordsType.Name, Values = keywordsType.DefinedValues.Count } ),
                    AzureProvider = Safe( GetAzureProvider ),
                    ProFileType = Safe( () => GetFileType( rockContext, SystemGuid.ProFileType, person ) ),
                    ResizedFileType = Safe( () => GetFileType( rockContext, SystemGuid.ResizedFileType, person ) ),
                    LavaApplication = Safe( () => GetLavaApplication( rockContext ) ),
                    Page = pageId.HasValue ? Safe( () => GetPage( rockContext, pageId.Value ) ) : null,
                    GalleryPages = Safe( () => GetGalleryPages( rockContext ) ),
                    Roles = Safe( () => GetRoles( rockContext ) ),
                    ProFileTypeAuth = Safe( () => GetProFileTypeAuth( rockContext ) )
                };
            }
        }

        /// <summary>
        /// Exceptions logged in the last 3 days that mention this plugin (Rock logs a failed
        /// plugin migration as "Plugin Migration error occurred in {assembly}, {class}"),
        /// each followed by its inner exceptions.
        /// </summary>
        private static List<ExceptionRow> GetMigrationErrors( RockContext rockContext )
        {
            return rockContext.Database
                .SqlQuery<ExceptionRow>( @"
WITH [Roots] AS (
    SELECT TOP 5 [Id]
    FROM [ExceptionLog]
    WHERE [ParentId] IS NULL
      AND [CreatedDateTime] > @p0
      AND [Description] LIKE '%PhotoGalleryPro%'
    ORDER BY [Id] DESC
), [Tree] AS (
    SELECT e.[Id], e.[Id] AS [RootId], 0 AS [Depth]
    FROM [ExceptionLog] e
    INNER JOIN [Roots] r ON r.[Id] = e.[Id]
    UNION ALL
    SELECT c.[Id], t.[RootId], t.[Depth] + 1
    FROM [ExceptionLog] c
    INNER JOIN [Tree] t ON c.[ParentId] = t.[Id]
)
SELECT t.[RootId], t.[Depth], e.[CreatedDateTime], e.[ExceptionType],
       LEFT( e.[Description], 2000 ) AS [Description]
FROM [Tree] t
INNER JOIN [ExceptionLog] e ON e.[Id] = t.[Id]
ORDER BY t.[RootId] DESC, t.[Depth]", RockDateTime.Now.AddDays( -3 ) )
                .ToList();
        }

        public class PluginMigrationRow
        {
            public string PluginAssemblyName { get; set; }
            public int MigrationNumber { get; set; }
            public string MigrationName { get; set; }
        }

        public class ExceptionRow
        {
            public int RootId { get; set; }
            public int Depth { get; set; }
            public DateTime? CreatedDateTime { get; set; }
            public string ExceptionType { get; set; }
            public string Description { get; set; }
        }

        /// <summary>
        /// Whether Rock's Azure Blob Storage provider is active and has an account, and its default
        /// container (the File Types use it). Never returns the account name or key.
        /// </summary>
        private static object GetAzureProvider()
        {
            var provider = Rock.Storage.ProviderContainer.GetComponent( typeof( Rock.Storage.Provider.AzureBlobStorage ).FullName );
            if ( provider == null )
            {
                return "Not found";
            }

            return new
            {
                provider.IsActive,
                HasAccountName = !string.IsNullOrWhiteSpace( provider.GetAttributeValue( "AccountName" ) ),
                HasAccountKey = !string.IsNullOrWhiteSpace( provider.GetAttributeValue( "AccountKey" ) ),
                HasCustomDomain = !string.IsNullOrWhiteSpace( provider.GetAttributeValue( "CustomDomain" ) ),
                DefaultContainerName = provider.GetAttributeValue( "DefaultContainerName" )
            };
        }

        /// <summary>
        /// Runs one part of the report; a failure shows as text with where it happened,
        /// instead of failing the whole Setup section.
        /// </summary>
        private static object Safe( Func<object> part )
        {
            try
            {
                return part();
            }
            catch ( Exception ex )
            {
                return "FAILED: " + ex.ToString();
            }
        }

        private static object GetLavaApplication( RockContext rockContext )
        {
            var app = rockContext.Database.SqlQuery<LavaAppRow>( @"
SELECT [Id], [Name], [Slug], [IsActive], [ConfigurationRiggingJson]
FROM [LavaApplication]
WHERE [Guid] = @p0", new Guid( SystemGuid.LavaApplication ) ).FirstOrDefault();

            if ( app == null )
            {
                return null;
            }

            var endpoints = rockContext.Database.SqlQuery<LavaEndpointRow>( @"
SELECT [Slug], [HttpMethod], [SecurityMode], [EnabledLavaCommands], [CodeTemplate], [AdditionalSettingsJson]
FROM [LavaEndpoint]
WHERE [LavaApplicationId] = @p0
ORDER BY [Id]", app.Id ).ToList();

            var auth = rockContext.Database.SqlQuery<string>( @"
SELECT a.[Action] + ' ' + a.[AllowOrDeny] + ' ' + ISNULL(g.[Name], 'special role ' + CAST(a.[SpecialRole] AS varchar(10)))
FROM [Auth] a
LEFT JOIN [Group] g ON g.[Id] = a.[GroupId]
WHERE a.[EntityTypeId] = (SELECT [Id] FROM [EntityType] WHERE [Name] = 'Rock.Model.LavaApplication')
  AND a.[EntityId] = @p0
ORDER BY a.[Action], a.[Order]", app.Id ).ToList();

            return new { app.Id, app.Name, app.Slug, app.IsActive, app.ConfigurationRiggingJson, Endpoints = endpoints, Auth = auth };
        }

        private static object GetPage( RockContext rockContext, int pageId )
        {
            var page = rockContext.Database.SqlQuery<PageRow>( @"
SELECT p.[Id], p.[Guid], p.[InternalName], p.[LayoutId], l.[Guid] AS [LayoutGuid], l.[Name] AS [LayoutName],
       l.[FileName] AS [LayoutFile], s.[Id] AS [SiteId], s.[Name] AS [SiteName], s.[Theme] AS [SiteTheme]
FROM [Page] p
INNER JOIN [Layout] l ON l.[Id] = p.[LayoutId]
INNER JOIN [Site] s ON s.[Id] = l.[SiteId]
WHERE p.[Id] = @p0", pageId ).FirstOrDefault();

            if ( page == null )
            {
                return "Page " + pageId + " not found";
            }

            var children = rockContext.Database.SqlQuery<string>( @"
SELECT CAST([Id] AS varchar(10)) + ' ' + [InternalName]
FROM [Page]
WHERE [ParentPageId] = @p0
ORDER BY [Order], [Id]", pageId ).ToList();

            var parents = rockContext.Database.SqlQuery<string>( @"
WITH [Chain] AS (
    SELECT p.[ParentPageId], 1 AS [Depth] FROM [Page] p WHERE p.[Id] = @p0
    UNION ALL
    SELECT pp.[ParentPageId], c.[Depth] + 1
    FROM [Chain] c INNER JOIN [Page] pp ON pp.[Id] = c.[ParentPageId]
    WHERE c.[Depth] < 6
)
SELECT CAST(pg.[Id] AS varchar(10)) + ' ' + CAST(pg.[Guid] AS varchar(36)) + ' ' + pg.[InternalName]
FROM [Chain] c INNER JOIN [Page] pg ON pg.[Id] = c.[ParentPageId]
ORDER BY c.[Depth]", pageId ).ToList();

            var blocks = rockContext.Database.SqlQuery<string>( @"
SELECT CAST(b.[Id] AS varchar(10)) + ' ' + b.[Zone] + ': ' + b.[Name] + ' (' + bt.[Name] + ')'
FROM [Block] b INNER JOIN [BlockType] bt ON bt.[Id] = b.[BlockTypeId]
WHERE b.[PageId] = @p0
ORDER BY b.[Zone], b.[Order]", pageId ).ToList();

            return new { Page = page, Parents = parents, Blocks = blocks, Children = children };
        }

        /// <summary>Pages whose name mentions a photo gallery, with their parent (to place the Pro page).</summary>
        private static object GetGalleryPages( RockContext rockContext )
        {
            return rockContext.Database.SqlQuery<string>( @"
SELECT CAST(p.[Id] AS varchar(10)) + ' ' + CAST(p.[Guid] AS varchar(36)) + ' ' + p.[InternalName]
     + ' | parent ' + ISNULL(CAST(pp.[Id] AS varchar(10)) + ' ' + CAST(pp.[Guid] AS varchar(36)) + ' ' + pp.[InternalName], '-')
FROM [Page] p
LEFT JOIN [Page] pp ON pp.[Id] = p.[ParentPageId]
WHERE p.[InternalName] LIKE '%Gallery%' OR p.[InternalName] LIKE '%Theme Image%'
ORDER BY p.[Id]" ).ToList();
        }

        /// <summary>Groups the migrations grant access to, by name and by Rock's admin GUID.</summary>
        private static object GetRoles( RockContext rockContext )
        {
            return rockContext.Database.SqlQuery<string>( $@"
SELECT CAST([Id] AS varchar(10)) + ' ' + CAST([Guid] AS varchar(36)) + ' ' + [Name]
     + CASE WHEN [IsSecurityRole] = 1 THEN ' (security role)' ELSE '' END
     + CASE WHEN [IsActive] = 0 THEN ' (inactive)' ELSE '' END
     + CASE WHEN [Guid] = '{Rock.SystemGuid.Group.GROUP_ADMINISTRATORS}' THEN ' (Rock Administrators)' ELSE '' END
FROM [Group]
WHERE [Name] LIKE '%Website%' OR [Name] LIKE '%Web Editor%' OR [Name] LIKE 'RSR - %Admin%'
   OR [Guid] = '{Rock.SystemGuid.Group.GROUP_ADMINISTRATORS}'
ORDER BY [Name]" ).ToList();
        }

        /// <summary>Who has Edit on the Pro File Type (uploads need it).</summary>
        private static object GetProFileTypeAuth( RockContext rockContext )
        {
            return rockContext.Database.SqlQuery<string>( $@"
SELECT a.[Action] + ' ' + a.[AllowOrDeny] + ' ' + ISNULL(g.[Name], 'special role ' + CAST(a.[SpecialRole] AS varchar(10)))
FROM [Auth] a
LEFT JOIN [Group] g ON g.[Id] = a.[GroupId]
WHERE a.[EntityTypeId] = (SELECT [Id] FROM [EntityType] WHERE [Name] = 'Rock.Model.BinaryFileType')
  AND a.[EntityId] = (SELECT [Id] FROM [BinaryFileType] WHERE [Guid] = '{SystemGuid.ProFileType}')
ORDER BY a.[Action], a.[Order]" ).ToList();
        }

        public class LavaAppRow
        {
            public int Id { get; set; }
            public string Name { get; set; }
            public string Slug { get; set; }
            public bool IsActive { get; set; }
            public string ConfigurationRiggingJson { get; set; }
        }

        public class LavaEndpointRow
        {
            public string Slug { get; set; }
            public int HttpMethod { get; set; }
            public int SecurityMode { get; set; }
            public string EnabledLavaCommands { get; set; }
            public string CodeTemplate { get; set; }
            public string AdditionalSettingsJson { get; set; }
        }

        public class PageRow
        {
            public int Id { get; set; }
            public Guid Guid { get; set; }
            public string InternalName { get; set; }
            public int LayoutId { get; set; }
            public Guid LayoutGuid { get; set; }
            public string LayoutName { get; set; }
            public string LayoutFile { get; set; }
            public int SiteId { get; set; }
            public string SiteName { get; set; }
            public string SiteTheme { get; set; }
        }

        private static object GetFileType( RockContext rockContext, string fileTypeGuid, Person person )
        {
            var fileType = BinaryFileTypeCache.Get( new Guid( fileTypeGuid ) );
            if ( fileType == null )
            {
                return null;
            }

            var binaryFileEntityTypeId = EntityTypeCache.Get( typeof( BinaryFile ) ).Id;
            var qualifierValue = fileType.Id.ToString();

            List<string> attributeKeys = new AttributeService( rockContext ).Queryable()
                .Where( a => a.EntityTypeId == binaryFileEntityTypeId
                    && a.EntityTypeQualifierColumn == "BinaryFileTypeId"
                    && a.EntityTypeQualifierValue == qualifierValue )
                .OrderBy( a => a.Order )
                .Select( a => a.Key )
                .ToList();

            var storageType = fileType.StorageEntityTypeId.HasValue
                ? EntityTypeCache.Get( fileType.StorageEntityTypeId.Value )
                : null;

            return new
            {
                fileType.Id,
                fileType.Name,
                Storage = storageType?.Name,
                Container = fileType.GetAttributeValue( "AzureBlobContainerName" ),
                Folder = fileType.GetAttributeValue( "AzureBlobContainerFolderPath" ),
                fileType.CacheToServerFileSystem,
                fileType.RequiresViewSecurity,
                YouCanEdit = fileType.IsAuthorized( Rock.Security.Authorization.EDIT, person ),
                Files = new BinaryFileService( rockContext ).Queryable().Count( f => f.BinaryFileTypeId == fileType.Id ),
                Attributes = attributeKeys
            };
        }

        #endregion

        #region ImageSharp

        // ImageSharp is touched only inside these two methods, so a load failure
        // surfaces as a caught exception in Status instead of breaking the action.

        [MethodImpl( MethodImplOptions.NoInlining )]
        private static string GetImageSharpVersion()
        {
            return typeof( Image ).Assembly.GetName().Version.ToString();
        }

        [MethodImpl( MethodImplOptions.NoInlining )]
        private static long RunImageSharpTest()
        {
            using ( var image = new Image<Rgb24>( 64, 48 ) )
            using ( var stream = new MemoryStream() )
            {
                image.Mutate( x => x.Resize( 32, 24 ) );
                image.Save( stream, new JpegEncoder { Quality = 50 } );
                return stream.Length;
            }
        }

        #endregion
    }
}
