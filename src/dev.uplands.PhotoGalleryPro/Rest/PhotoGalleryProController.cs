using System;
using System.Collections.Generic;
using System.Data.Entity;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Net;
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
    public class PhotoGalleryProController : ApiControllerBase
    {
        /// <summary>
        /// Reports whether the plugin is loaded, whether this server can process photos
        /// (versions, 64-bit, memory, an ImageSharp resize-and-encode test) and whether
        /// the Rock objects the migrations create are in place.
        /// </summary>
        [HttpGet]
        [Authenticate]
        [System.Web.Http.Route( "Status" )]
        [Rock.SystemGuid.RestActionGuid( SystemGuid.StatusRestAction )]
        public IHttpActionResult Status()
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
                setup = GetSetup( person, assembly.Name );
            }
            catch ( Exception ex )
            {
                setup = "FAILED: " + ex.GetType().Name + ": " + ex.Message;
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

        private static object GetSetup( Person person, string assemblyName )
        {
            using ( var rockContext = new RockContext() )
            {
                var lastMigration = rockContext.Database
                    .SqlQuery<int?>( "SELECT MAX([MigrationNumber]) FROM [PluginMigration] WHERE [PluginAssemblyName] = @p0", assemblyName )
                    .FirstOrDefault();

                var keywordsType = DefinedTypeCache.Get( new Guid( SystemGuid.KeywordsDefinedType ) );

                var pluginMigrations = rockContext.Database
                    .SqlQuery<PluginMigrationRow>( @"
SELECT [PluginAssemblyName], [MigrationNumber], [MigrationName]
FROM [PluginMigration]
WHERE [PluginAssemblyName] LIKE 'dev.uplands%'
ORDER BY [PluginAssemblyName], [MigrationNumber]" )
                    .ToList();

                return new
                {
                    LastMigration = lastMigration,
                    PluginMigrations = pluginMigrations,
                    MigrationErrors = GetMigrationErrors( rockContext ),
                    KeywordsDefinedType = keywordsType == null
                        ? null
                        : new { keywordsType.Id, keywordsType.Name, Values = keywordsType.DefinedValues.Count },
                    AzureProvider = GetAzureProvider(),
                    ProFileType = GetFileType( rockContext, SystemGuid.ProFileType, person ),
                    ResizedFileType = GetFileType( rockContext, SystemGuid.ResizedFileType, person )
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
      AND [CreatedDateTime] > DATEADD( day, -3, GETDATE() )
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
ORDER BY t.[RootId] DESC, t.[Depth]" )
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
        /// Whether Rock's Azure Blob Storage provider is active and has an account. Never returns the values.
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
                HasCustomDomain = !string.IsNullOrWhiteSpace( provider.GetAttributeValue( "CustomDomain" ) )
            };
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
