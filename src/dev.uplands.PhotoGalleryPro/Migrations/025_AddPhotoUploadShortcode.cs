using Rock.Plugin;

namespace dev.uplands.PhotoGalleryPro.Migrations
{
    /// <summary>
    /// The photoupload Lava shortcode: an upload page for people with Upload and edit
    /// (web/shortcode-upload.lava, photoupload.css, photoupload.js). Inline; Sql and
    /// RockEntity enabled (RockEntity for the rights check). Skipped if the tag is taken.
    /// </summary>
    [MigrationNumber( 25, "1.16.0" )]
    public class AddPhotoUploadShortcode : Migration
    {
        public override void Up()
        {
            Sql( AddPhotoShortcodes.ShortcodeSql( SystemGuid.PhotoUploadShortcode, "Photo Upload (Photo Gallery Pro)", "photoupload",
                "An upload page for Photo Gallery Pro: choose an event, upload photos or folders, then add details to the batch.",
                @"<p>Three steps: choose the event the photos are from (or No event), upload photos or whole folders (drag and drop or choose), then add keywords, audience, public and photographer to everything just uploaded. Only people with <em>Upload and edit</em> on the setup page can use it; others are asked to sign in or told they don't have access. The server checks again on every request.</p>
<pre>{[ photoupload ]}
{[ photoupload event:'occurrence-guid' keywords:'camp' galleryurl:'/photo-gallery' ]}</pre>
<ul>
<li><code>event</code>: an Event Item Occurrence Guid; skips step 1 and links every photo to it</li>
<li><code>keywords</code>: keywords always added (comma-separated, lowercase; new ones are created)</li>
<li><code>audience</code>: audiences ticked at the start of step 3 (names or Guids, comma-separated)</li>
<li><code>public</code>: <code>yes</code> (default) or <code>no</code>, the starting choice in step 3</li>
<li><code>loginurl</code>: the sign-in page (default <code>/Login</code>; the page's address is added as returnurl)</li>
<li><code>galleryurl</code>: a link shown when the upload is done</li>
<li><code>class</code>: extra classes</li>
</ul>
<p>Uses Rock's own form and button classes, so the site's theme styles it. One per page.</p>",
                "event^|keywords^|audience^|public^yes|loginurl^/Login|galleryurl^|class^",
                "{% include '~/Plugins/dev_uplands/PhotoGalleryPro/shortcode-upload.lava' %}",
                "Sql,RockEntity" ) );
        }

        public override void Down()
        {
            Sql( $@"DELETE FROM [LavaShortcode] WHERE [Guid] = '{SystemGuid.PhotoUploadShortcode}';" );
        }
    }
}
