using Rock.Plugin;

namespace dev.uplands.PhotoGalleryPro.Migrations
{
    /// <summary>
    /// The setup page moves to Admin Tools > Installed Plugins, where Rock plugins keep their
    /// settings, as "Photo Gallery Pro", last in the list. Its route becomes
    /// admin/plugins/photo-gallery-pro (unless another page has it). Only moves the page if it is
    /// still under the gallery page, where migration 12 put it.
    /// </summary>
    [MigrationNumber( 14, "1.16.0" )]
    public class MoveSetupToInstalledPlugins : Migration
    {
        private const string Route = "admin/plugins/photo-gallery-pro";

        public override void Up()
        {
            Sql( $@"
DECLARE @PluginsId int = (SELECT [Id] FROM [Page] WHERE [Guid] = '{SystemGuid.InstalledPluginsPage}');
DECLARE @GalleryId int = (SELECT [Id] FROM [Page] WHERE [Guid] = '{SystemGuid.GalleryPage}');

IF @PluginsId IS NOT NULL
BEGIN
    UPDATE [Page]
    SET [ParentPageId] = @PluginsId,
        [Order] = (SELECT ISNULL(MAX([Order]), -1) + 1 FROM [Page] WHERE [ParentPageId] = @PluginsId),
        [InternalName] = N'Photo Gallery Pro',
        [PageTitle] = N'Photo Gallery Pro',
        [BrowserTitle] = N'Photo Gallery Pro Setup',
        [Description] = N'Storage, access and a checklist for the Photo Gallery Pro plugin.'
    WHERE [Guid] = '{SystemGuid.SetupPage}'
      AND [ParentPageId] = @GalleryId;

    IF NOT EXISTS (SELECT 1 FROM [PageRoute] WHERE [Route] = N'{Route}')
        UPDATE [PageRoute] SET [Route] = N'{Route}' WHERE [Guid] = '{SystemGuid.SetupPageRoute}';
END" );
        }

        public override void Down()
        {
            Sql( $@"
DECLARE @PluginsId int = (SELECT [Id] FROM [Page] WHERE [Guid] = '{SystemGuid.InstalledPluginsPage}');
DECLARE @GalleryId int = (SELECT [Id] FROM [Page] WHERE [Guid] = '{SystemGuid.GalleryPage}');

IF @GalleryId IS NOT NULL
    UPDATE [Page] SET [ParentPageId] = @GalleryId, [InternalName] = N'Photo Gallery Pro Setup', [PageTitle] = N'Photo Gallery Pro Setup'
    WHERE [Guid] = '{SystemGuid.SetupPage}' AND [ParentPageId] = @PluginsId;

UPDATE [PageRoute] SET [Route] = N'photo-gallery/setup'
WHERE [Guid] = '{SystemGuid.SetupPageRoute}' AND NOT EXISTS (SELECT 1 FROM [PageRoute] WHERE [Route] = N'photo-gallery/setup');" );
        }
    }
}
