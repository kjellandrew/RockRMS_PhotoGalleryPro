using Rock.Plugin;

namespace dev.uplands.PhotoGalleryPro.Migrations
{
    /// <summary>
    /// Tabler icons on the plugin's pages and File Types (Rock moved to Tabler in v18 and drops
    /// FontAwesome in v21). Migrations 2, 7, 9 and 12 set the Tabler icons on new installs; this
    /// one converts installs that ran them with FontAwesome. An icon an administrator changed is left alone.
    /// </summary>
    [MigrationNumber( 18, "1.16.0" )]
    public class UseTablerIcons : Migration
    {
        public override void Up()
        {
            Sql( $@"
UPDATE [Page] SET [IconCssClass] = 'ti ti-library-photo' WHERE [Guid] = '{SystemGuid.GalleryPage}' AND [IconCssClass] = 'fa fa-images';
UPDATE [Page] SET [IconCssClass] = 'ti ti-download' WHERE [Guid] = '{SystemGuid.DownloadPage}' AND [IconCssClass] = 'fa fa-download';
UPDATE [Page] SET [IconCssClass] = 'ti ti-settings' WHERE [Guid] = '{SystemGuid.SetupPage}' AND [IconCssClass] = 'fa fa-cog';
UPDATE [BinaryFileType] SET [IconCssClass] = 'ti ti-camera' WHERE [Guid] = '{SystemGuid.ProFileType}' AND [IconCssClass] = 'fa fa-camera';
UPDATE [BinaryFileType] SET [IconCssClass] = 'ti ti-arrows-minimize' WHERE [Guid] = '{SystemGuid.ResizedFileType}' AND [IconCssClass] = 'fa fa-compress';" );
        }

        public override void Down()
        {
            Sql( $@"
UPDATE [Page] SET [IconCssClass] = 'fa fa-images' WHERE [Guid] = '{SystemGuid.GalleryPage}' AND [IconCssClass] = 'ti ti-library-photo';
UPDATE [Page] SET [IconCssClass] = 'fa fa-download' WHERE [Guid] = '{SystemGuid.DownloadPage}' AND [IconCssClass] = 'ti ti-download';
UPDATE [Page] SET [IconCssClass] = 'fa fa-cog' WHERE [Guid] = '{SystemGuid.SetupPage}' AND [IconCssClass] = 'ti ti-settings';
UPDATE [BinaryFileType] SET [IconCssClass] = 'fa fa-camera' WHERE [Guid] = '{SystemGuid.ProFileType}' AND [IconCssClass] = 'ti ti-camera';
UPDATE [BinaryFileType] SET [IconCssClass] = 'fa fa-compress' WHERE [Guid] = '{SystemGuid.ResizedFileType}' AND [IconCssClass] = 'ti ti-arrows-minimize';" );
        }
    }
}
