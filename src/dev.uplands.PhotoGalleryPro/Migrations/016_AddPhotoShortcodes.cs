using Rock.Plugin;

namespace dev.uplands.PhotoGalleryPro.Migrations
{
    /// <summary>
    /// The photo, photobento and photobanner Lava shortcodes (inline, Sql enabled). Each one's
    /// markup sets pgpRender and includes web/shortcode-query.lava, which picks the photos and
    /// includes the markup file. Styles: web/shortcodes.css. A tag name that another shortcode
    /// already uses is left alone (the setup page reports it).
    /// </summary>
    [MigrationNumber( 16, "1.16.0" )]
    public class AddPhotoShortcodes : Migration
    {
        private const string Include = "{% include '~/Plugins/dev_uplands/PhotoGalleryPro/shortcode-query.lava' %}";

        private const string Filters = @"
<li><code>keyword</code>: keywords by name or Guid, comma-separated (blank: any)</li>
<li><code>keywordmatch</code>: <code>any</code> (default) or <code>all</code></li>
<li><code>audience</code>: audiences by name or Guid, comma-separated; a photo needs one (blank: any)</li>
<li><code>rating</code>: the lowest star rating, 0-5 (0: any)</li>";

        private const string Usable = "<p>Only processed photos that are not marked Public No are used, picked at random on each render.</p>";

        public override void Up()
        {
            AddShortcode( SystemGuid.PhotoShortcode, "Photo (Photo Gallery Pro)", "photo",
                "One photo from Photo Gallery Pro, by Guid or at random from the filters.",
                @"<p>One photo from Photo Gallery Pro: the one you name with <code>guid</code>, or a random one matching the filters.</p>
<pre>{[ photo guid:'e6bae9fc-…' width:'1200' height:'800' ]}
{[ photo keyword:'worship' rating:'4' layout:'square-right' ]}</pre>
<ul>
<li><code>guid</code>: the photo's Guid from the gallery; the filters are then ignored</li>" + Filters + @"
<li><code>width</code>, <code>height</code>: pixels. Both: that shape (<code>fit</code> <code>crop</code> fills it, the default; <code>fit</code> shows the whole photo within it). One: the other follows the photo. Never wider than <code>width</code>.</li>
<li><code>layout</code>: <code>square</code>, <code>wide</code> (16:9), <code>ultrawide</code> (3:1), <code>square-left</code> or <code>square-right</code> (floated beside the text from tablet up); wins over width and height</li>
<li><code>class</code>: extra classes; <code>alt</code>: alt text (default: the photo's description)</li>
</ul>" + Usable,
                "guid^|width^|height^|fit^crop|layout^|keyword^|keywordmatch^any|audience^|rating^0|class^|alt^",
                "{%- assign pgpRender = 'single' -%}" + Include );

            AddShortcode( SystemGuid.PhotoBentoShortcode, "Photo Bento (Photo Gallery Pro)", "photobento",
                "Random photos from Photo Gallery Pro in a bento grid of 3, 4 or 6.",
                @"<p>Random photos from Photo Gallery Pro in a bento grid. Wide photos go to the wide slots.</p>
<pre>{[ photobento count:'4' keyword:'renew' flip:'true' ]}</pre>
<ul>
<li><code>count</code>: 3, 4 or 6 (default 6). Fewer matches: the largest bento that fits; fewer than three side by side; none: nothing.</li>" + Filters + @"
<li><code>flip</code>: <code>true</code> puts the large photo on the right</li>
<li><code>class</code>: extra classes</li>
</ul>" + Usable,
                "count^6|keyword^|keywordmatch^any|audience^|rating^0|flip^false|class^",
                "{%- assign pgpRender = 'bento' -%}" + Include );

            AddShortcode( SystemGuid.PhotoBannerShortcode, "Photo Banner (Photo Gallery Pro)", "photobanner",
                "A Photo Gallery Pro photo with an eyebrow, title, text and button over it.",
                @"<p>A banner: a Photo Gallery Pro photo with words and a button over a dark wash. The photo is the one you name with <code>guid</code>, or a random wide one matching the filters; neither gives a plain dark card.</p>
<pre>{[ photobanner eyebrow:'Careers' title:'Join our team' text:'Want to work with us?' buttontext:'See open positions' buttonlink:'/jobs' keyword:'staff' ]}</pre>
<ul>
<li><code>eyebrow</code>, <code>title</code>, <code>text</code>: the words (title is the heading)</li>
<li><code>buttontext</code>, <code>buttonlink</code>: the button (both needed). A link to another site opens a new tab.</li>
<li><code>guid</code>: the photo's Guid from the gallery</li>" + Filters + @"
<li><code>class</code>: extra classes</li>
</ul>" + Usable,
                "eyebrow^|title^|text^|buttontext^|buttonlink^|guid^|keyword^|keywordmatch^any|audience^|rating^0|class^",
                "{%- assign pgpRender = 'banner' -%}" + Include );
        }

        public override void Down()
        {
            Sql( $@"DELETE FROM [LavaShortcode] WHERE [Guid] IN ('{SystemGuid.PhotoShortcode}', '{SystemGuid.PhotoBentoShortcode}', '{SystemGuid.PhotoBannerShortcode}');" );
        }

        private void AddShortcode( string guid, string name, string tagName, string description, string documentation, string parameters, string markup )
        {
            Sql( ShortcodeSql( guid, name, tagName, description, documentation, parameters, markup ) );
        }

        /// <summary>SQL that adds the shortcode (inline, Sql enabled) unless its tag is taken by another, or updates it if it is ours.</summary>
        internal static string ShortcodeSql( string guid, string name, string tagName, string description, string documentation, string parameters, string markup )
        {
            return $@"
IF EXISTS (SELECT 1 FROM [LavaShortcode] WHERE [Guid] = '{guid}')
    UPDATE [LavaShortcode]
    SET [Name] = N'{Q( name )}', [TagName] = N'{tagName}', [Description] = N'{Q( description )}', [Documentation] = N'{Q( documentation )}',
        [Markup] = N'{Q( markup )}', [Parameters] = N'{Q( parameters )}', [TagType] = 1, [EnabledLavaCommands] = N'Sql',
        [ModifiedDateTime] = GETDATE()
    WHERE [Guid] = '{guid}';
ELSE IF NOT EXISTS (SELECT 1 FROM [LavaShortcode] WHERE [TagName] = N'{tagName}')
    INSERT INTO [LavaShortcode] ([Name], [Description], [Documentation], [IsSystem], [IsActive], [TagName], [Markup], [TagType],
                                 [EnabledLavaCommands], [Parameters], [ShortcodeScopeBehavior], [Guid], [CreatedDateTime], [ModifiedDateTime])
    VALUES (N'{Q( name )}', N'{Q( description )}', N'{Q( documentation )}', 0, 1, N'{tagName}', N'{Q( markup )}', 1,
            N'Sql', N'{Q( parameters )}', 0, '{guid}', GETDATE(), GETDATE());";
        }

        private static string Q( string value ) => value.Replace( "'", "''" );
    }
}
