using Rock.Plugin;

namespace dev.uplands.PhotoGalleryPro.Migrations
{
    /// <summary>
    /// Shared event galleries: three Event Item Occurrence attributes (share on/off, password,
    /// share until), set from the gallery's Events view, and the photoshare Lava shortcode
    /// (web/shortcode-share.lava) that lists shared events and shows one after its password.
    /// The password check, photo list and downloads are REST actions (Share/*), open to guests.
    /// </summary>
    [MigrationNumber( 26, "1.16.0" )]
    public class AddEventSharing : Migration
    {
        public override void Up()
        {
            RockMigrationHelper.AddOrUpdateEntityAttributeByGuid( "Rock.Model.EventItemOccurrence", Rock.SystemGuid.FieldType.BOOLEAN,
                string.Empty, string.Empty, "Share Photos", string.Empty,
                "Photo Gallery Pro: list this event on the photoshare page; guests see its photos after typing the password.",
                1000, "False", SystemGuid.ShareEnabledAttribute, AttributeKey.ShareEnabled );

            RockMigrationHelper.AddOrUpdateEntityAttributeByGuid( "Rock.Model.EventItemOccurrence", Rock.SystemGuid.FieldType.TEXT,
                string.Empty, string.Empty, "Photo Password", string.Empty,
                "Photo Gallery Pro: the password guests type to see and download this event's photos. Changing it signs everyone out.",
                1001, string.Empty, SystemGuid.SharePasswordAttribute, AttributeKey.SharePassword );

            RockMigrationHelper.AddOrUpdateEntityAttributeByGuid( "Rock.Model.EventItemOccurrence", Rock.SystemGuid.FieldType.DATE,
                string.Empty, string.Empty, "Share Photos Until", string.Empty,
                "Photo Gallery Pro: the last day the photos are shared. Blank: no end.",
                1002, string.Empty, SystemGuid.ShareUntilAttribute, AttributeKey.ShareUntil );

            Sql( ShortcodeSql() );
        }

        /// <summary>The photoshare shortcode (insert or update); migration 27 runs it again.</summary>
        internal static string ShortcodeSql()
        {
            return AddPhotoShortcodes.ShortcodeSql( SystemGuid.PhotoShareShortcode, "Photo Share (Photo Gallery Pro)", "photoshare",
                "Event photo galleries for guests: a list of shared events, then the photos and downloads (with a password if the event has one).",
                @"<p>Lists the event occurrences whose photos are shared (set with <em>Share…</em> on the gallery's Events view), except unlisted ones. Choosing one asks for that event's password, if it has one; then its photos show (grid and filmstrip) with Large and Medium downloads. No sign-in. An unlock lasts 3 days, or until the password changes or sharing ends. An unlisted event opens only from its own link (<code>?event=guid</code>) or <code>event</code>.</p>
<pre>{[ photoshare ]}
{[ photoshare event:'occurrence-guid' ]}</pre>
<ul>
<li><code>event</code>: one occurrence only (a direct link also works: <code>?event=guid</code>)</li>
<li><code>title</code>: heading above the list (default: the page's title); <code>showtitle</code> false hides it</li>
<li><code>theme</code>: <code>site</code> (default: the page's own colours), <code>dark</code> or <code>light</code>, for the photos</li>
<li><code>class</code>: extra classes</li>
</ul>
<p>One per page. Set the block's cache duration to 0.</p>",
                "event^|title^|showtitle^true|theme^|class^",
                "{% include '~/Plugins/dev_uplands/PhotoGalleryPro/shortcode-share.lava' %}",
                "Sql" );
        }

        public override void Down()
        {
            Sql( $@"DELETE FROM [LavaShortcode] WHERE [Guid] = '{SystemGuid.PhotoShareShortcode}';" );
            RockMigrationHelper.DeleteAttribute( SystemGuid.ShareUntilAttribute );
            RockMigrationHelper.DeleteAttribute( SystemGuid.SharePasswordAttribute );
            RockMigrationHelper.DeleteAttribute( SystemGuid.ShareEnabledAttribute );
        }
    }
}
