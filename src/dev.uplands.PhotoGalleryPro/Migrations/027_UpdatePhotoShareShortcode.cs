using Rock.Plugin;

namespace dev.uplands.PhotoGalleryPro.Migrations
{
    /// <summary>
    /// photoshare: the theme parameter's default is now blank (the gallery takes the page's
    /// own colours, theme 'site') instead of dark, and the documentation lists grid and
    /// filmstrip only. Rewrites the shortcode as migration 26 now defines it.
    /// </summary>
    [MigrationNumber( 27, "1.16.0" )]
    public class UpdatePhotoShareShortcode : Migration
    {
        public override void Up()
        {
            Sql( AddEventSharing.ShortcodeSql() );
        }

        public override void Down()
        {
            // Nothing to undo: migration 26's Down removes the shortcode.
        }
    }
}
