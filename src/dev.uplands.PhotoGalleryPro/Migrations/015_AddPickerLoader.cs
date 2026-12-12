using Rock.Plugin;

namespace dev.uplands.PhotoGalleryPro.Migrations
{
    /// <summary>
    /// Insert from Photo Gallery Pro: an HTML Content block on every page of the internal site
    /// (site level, Header zone, last) holding the script tag for web/picker.js. The script adds
    /// a button to Rock's HTML editors; the photos it lists come from the browse endpoint, so only
    /// people with Browse access see any. Bump ?v= here (in a new migration) when picker.js changes.
    /// </summary>
    [MigrationNumber( 15, "1.16.0" )]
    public class AddPickerLoader : Migration
    {
        private const string Html = "<script src=\"/Plugins/dev_uplands/PhotoGalleryPro/picker.js?v=1\" data-gallery-url=\"/photo-gallery\" defer></script>";

        public override void Up()
        {
            Sql( $@"
DECLARE @SiteId int = (SELECT l.[SiteId] FROM [Layout] l WHERE l.[Id] = (SELECT [LayoutId] FROM [Page] WHERE [Guid] = '{Rock.SystemGuid.Page.INTERNAL_HOMEPAGE}'));
DECLARE @BlockTypeId int = (SELECT [Id] FROM [BlockType] WHERE [Guid] = '{SystemGuid.HtmlContentBlockType}');

IF @SiteId IS NOT NULL AND @BlockTypeId IS NOT NULL
   AND NOT EXISTS (SELECT 1 FROM [Block] WHERE [Guid] = '{SystemGuid.PickerLoaderBlock}')
BEGIN
    INSERT INTO [Block] ([IsSystem], [PageId], [LayoutId], [SiteId], [BlockTypeId], [Zone], [Order], [Name], [PreHtml], [PostHtml], [OutputCacheDuration], [Guid])
    VALUES (0, NULL, NULL, @SiteId, @BlockTypeId, 'Header',
            (SELECT ISNULL(MAX([Order]), -1) + 1 FROM [Block] WHERE [SiteId] = @SiteId AND [Zone] = 'Header'),
            N'Photo Gallery Pro: Insert from Gallery', N'', N'', 0, '{SystemGuid.PickerLoaderBlock}');
END" );

            RockMigrationHelper.UpdateHtmlContentBlock( SystemGuid.PickerLoaderBlock, Html, SystemGuid.PickerLoaderHtmlContent );
        }

        public override void Down()
        {
            RockMigrationHelper.DeleteBlock( SystemGuid.PickerLoaderBlock );
        }
    }
}
