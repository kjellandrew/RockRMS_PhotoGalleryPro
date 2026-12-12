using Rock.Plugin;

namespace dev.uplands.PhotoGalleryPro.Migrations
{
    /// <summary>
    /// The photogallery Lava shortcode: the public gallery (web/shortcode-gallery.lava,
    /// photogallery.css, photogallery.js). Inline, Sql enabled; skipped if the tag is taken.
    /// </summary>
    [MigrationNumber( 17, "1.16.0" )]
    public class AddPhotoGalleryShortcode : Migration
    {
        public override void Up()
        {
            Sql( AddPhotoShortcodes.ShortcodeSql( SystemGuid.PhotoGalleryShortcode, "Photo Gallery (Photo Gallery Pro)", "photogallery",
                "The public photo gallery: bento, grid and filmstrip layouts, search, rating filter and downloads.",
                @"<p>The public view of Photo Gallery Pro: every processed photo not marked Public No (or those matching the filters), newest first, in three layouts with search by keyword or audience, a rating filter and a download button (the mid-res copy). Search and filtering run in the browser; the URL keeps the choices (<code>?q=…&amp;rating=…&amp;view=…</code>).</p>
<pre>{[ photogallery ]}
{[ photogallery title:'Easter 2026' keyword:'easter' view:'grid' theme:'light' ]}</pre>
<ul>
<li><code>title</code>: the heading (default: the page's title); <code>showtitle</code>: <code>false</code> hides it</li>
<li><code>view</code>: the first layout, <code>bento</code> (default), <code>grid</code> or <code>filmstrip</code></li>
<li><code>theme</code>: <code>dark</code> (default) or <code>light</code></li>
<li><code>download</code>: <code>true</code> (default) or <code>false</code></li>
<li><code>keyword</code>, <code>keywordmatch</code>, <code>audience</code>, <code>rating</code>: show only these photos (as the other photo shortcodes)</li>
<li><code>class</code>: extra classes</li>
</ul>
<p>Put it in a full-width zone. One gallery per page. New uploads show once they are processed (and after any block cache runs out).</p>",
                "title^|showtitle^true|view^bento|theme^dark|download^true|keyword^|keywordmatch^any|audience^|rating^0|class^",
                "{% include '~/Plugins/dev_uplands/PhotoGalleryPro/shortcode-gallery.lava' %}" ) );
        }

        public override void Down()
        {
            Sql( $@"DELETE FROM [LavaShortcode] WHERE [Guid] = '{SystemGuid.PhotoGalleryShortcode}';" );
        }
    }
}
