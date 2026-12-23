using Rock.Plugin;

namespace dev.uplands.PhotoGalleryPro.Migrations
{
    /// <summary>
    /// Event sharing without a password, and unlisted events: a Boolean occurrence attribute
    /// PgpShareUnlisted (shared, but left off the photoshare list; its link still opens it).
    /// Rewords the Share Photos and Photo Password descriptions (a blank password is now allowed)
    /// and rewrites the photoshare shortcode's documentation.
    /// </summary>
    [MigrationNumber( 28, "1.16.0" )]
    public class AddShareUnlisted : Migration
    {
        public override void Up()
        {
            RockMigrationHelper.AddOrUpdateEntityAttributeByGuid( "Rock.Model.EventItemOccurrence", Rock.SystemGuid.FieldType.BOOLEAN,
                string.Empty, string.Empty, "Share Photos", string.Empty,
                "Photo Gallery Pro: guests can see and download this event's photos on the photoshare page (after the password, if there is one).",
                1000, "False", SystemGuid.ShareEnabledAttribute, AttributeKey.ShareEnabled );

            RockMigrationHelper.AddOrUpdateEntityAttributeByGuid( "Rock.Model.EventItemOccurrence", Rock.SystemGuid.FieldType.TEXT,
                string.Empty, string.Empty, "Photo Password", string.Empty,
                "Photo Gallery Pro: the password guests type to see and download this event's photos. Blank: no password. Changing it signs everyone out.",
                1001, string.Empty, SystemGuid.SharePasswordAttribute, AttributeKey.SharePassword );

            RockMigrationHelper.AddOrUpdateEntityAttributeByGuid( "Rock.Model.EventItemOccurrence", Rock.SystemGuid.FieldType.BOOLEAN,
                string.Empty, string.Empty, "Unlisted Photos", string.Empty,
                "Photo Gallery Pro: leave this event off the photoshare list. Only its link opens it.",
                1003, "False", SystemGuid.ShareUnlistedAttribute, AttributeKey.ShareUnlisted );

            Sql( AddEventSharing.ShortcodeSql() );
        }

        public override void Down()
        {
            RockMigrationHelper.DeleteAttribute( SystemGuid.ShareUnlistedAttribute );
        }
    }
}
