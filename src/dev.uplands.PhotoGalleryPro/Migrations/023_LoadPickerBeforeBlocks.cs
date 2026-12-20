using Rock.Plugin;

namespace dev.uplands.PhotoGalleryPro.Migrations
{
    /// <summary>
    /// picker.js now also registers the Photo attribute's Obsidian edit component. Obsidian looks
    /// a field type up once, when a field is created, so the loader drops defer: the script runs
    /// while the page is read, before Obsidian blocks render. Moves to picker.js?v=3.
    /// </summary>
    [MigrationNumber( 23, "1.16.0" )]
    public class LoadPickerBeforeBlocks : Migration
    {
        private const string LoaderHtml = "<script src=\"/Plugins/dev_uplands/PhotoGalleryPro/picker.js?v=3\" data-gallery-url=\"/photo-gallery\"></script>";
        private const string OldLoaderHtml = "<script src=\"/Plugins/dev_uplands/PhotoGalleryPro/picker.js?v=2\" data-gallery-url=\"/photo-gallery\" defer></script>";

        public override void Up()
        {
            RockMigrationHelper.UpdateHtmlContentBlock( SystemGuid.PickerLoaderBlock, LoaderHtml, SystemGuid.PickerLoaderHtmlContent );
        }

        public override void Down()
        {
            RockMigrationHelper.UpdateHtmlContentBlock( SystemGuid.PickerLoaderBlock, OldLoaderHtml, SystemGuid.PickerLoaderHtmlContent );
        }
    }
}
