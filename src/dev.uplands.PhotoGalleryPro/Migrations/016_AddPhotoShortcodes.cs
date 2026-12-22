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
                @"<p>Shows one photo from Photo Gallery Pro on a page.</p>

<h4>1. Choose the photo</h4>
<p><strong>A specific photo:</strong> open the photo in the gallery, copy the <strong>GUID</strong> from its details panel, and paste it into <code>guid</code>.</p>
<pre>{[ photo guid:'e6bae9fc-1234-5678-9abc-def012345678' ]}</pre>
<p><strong>A random photo:</strong> leave out <code>guid</code> and use filters (see below). A different matching photo is picked every time the page loads.</p>
<pre>{[ photo keyword:'worship' ]}</pre>

<h4>2. Choose the size</h4>
<p>Pick <strong>one</strong> row. Sizes are in pixels; type the number only (<code>'800'</code>, not <code>'800px'</code>). The photo never gets wider than the column it sits in, and it shrinks on phones.</p>
<table class=""table table-condensed table-bordered"">
<thead><tr><th>You want</th><th>Add this</th><th>What you get</th></tr></thead>
<tbody>
<tr><td>The photo across the column <em>(most common)</em></td><td><em>nothing</em></td><td>As wide as the column, in the photo's own shape.</td></tr>
<tr><td>Not too wide</td><td><code>width:'800'</code></td><td>As wide as the column, but no wider than 800. The photo's own shape.</td></tr>
<tr><td>Not too tall</td><td><code>height:'400'</code></td><td>No taller than 400. The photo's own shape.</td></tr>
<tr><td>An exact shape, filled edge to edge</td><td><code>width:'1200' height:'630'</code></td><td>Always that shape, up to 1200 wide. The photo is cropped to fill it; the centre is kept.</td></tr>
<tr><td>The whole photo inside a box, nothing cropped</td><td><code>width:'1200' height:'630' fit:'fit'</code></td><td>The whole photo, as large as fits inside 1200 × 630.</td></tr>
<tr><td>A square, 16:9 or 3:1 across the column</td><td><code>layout:'square'</code><br><code>layout:'wide'</code><br><code>layout:'ultrawide'</code></td><td>As wide as the column, cropped to that shape. To make it smaller, add <code>width</code> or <code>height</code>: <code>layout:'square' height:'400'</code> is at most 400 × 400.</td></tr>
<tr><td>A small square beside the text</td><td><code>layout:'square-left'</code><br><code>layout:'square-right'</code></td><td>A square on the left or right, with the next paragraph wrapping around it. On phones it sits above the text. Put the shortcode just before that paragraph.</td></tr>
</tbody>
</table>
<p>No need to resize photos before uploading: Rock makes a copy at the size the page needs and keeps it.</p>

<h4>3. Optional</h4>
<ul>
<li><code>alt</code>: the description read aloud by screen readers. Default: the photo's description in the gallery.</li>
<li><code>class</code>: extra CSS classes on the photo.</li>
</ul>

<h4>Filters (for a random photo)</h4>
<ul>
<li><code>keyword</code>: one or more keywords, separated by commas: <code>keyword:'worship,baptism'</code></li>
<li><code>keywordmatch</code>: <code>any</code> (the default: a photo with at least one of them) or <code>all</code> (a photo with every one)</li>
<li><code>audience</code>: one or more audiences, separated by commas</li>
<li><code>rating</code>: the lowest star rating, 1 to 5: <code>rating:'4'</code></li>
</ul>

<h4>If nothing shows</h4>
<p>The shortcode never uses a photo that is flagged, marked <em>Public: No</em>, still processing, deleted, or more than 3 years old (by date taken, or by upload date when there is none). If the photo you named is one of these, or no photo matches your filters, the shortcode shows nothing.</p>

<h4>Examples</h4>
<pre>{[ photo guid:'e6bae9fc-1234-5678-9abc-def012345678' ]}
{[ photo guid:'e6bae9fc-1234-5678-9abc-def012345678' width:'1200' height:'630' ]}
{[ photo keyword:'worship' layout:'square' height:'400' ]}
{[ photo keyword:'worship' rating:'4' layout:'square-right' ]}</pre>",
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

        /// <summary>SQL that adds the shortcode (inline, Sql enabled unless told otherwise) unless its tag is taken by another, or updates it if it is ours.</summary>
        internal static string ShortcodeSql( string guid, string name, string tagName, string description, string documentation, string parameters, string markup, string enabledCommands = "Sql" )
        {
            return $@"
IF EXISTS (SELECT 1 FROM [LavaShortcode] WHERE [Guid] = '{guid}')
    UPDATE [LavaShortcode]
    SET [Name] = N'{Q( name )}', [TagName] = N'{tagName}', [Description] = N'{Q( description )}', [Documentation] = N'{Q( documentation )}',
        [Markup] = N'{Q( markup )}', [Parameters] = N'{Q( parameters )}', [TagType] = 1, [EnabledLavaCommands] = N'{enabledCommands}',
        [ModifiedDateTime] = GETDATE()
    WHERE [Guid] = '{guid}';
ELSE IF NOT EXISTS (SELECT 1 FROM [LavaShortcode] WHERE [TagName] = N'{tagName}')
    INSERT INTO [LavaShortcode] ([Name], [Description], [Documentation], [IsSystem], [IsActive], [TagName], [Markup], [TagType],
                                 [EnabledLavaCommands], [Parameters], [ShortcodeScopeBehavior], [Guid], [CreatedDateTime], [ModifiedDateTime])
    VALUES (N'{Q( name )}', N'{Q( description )}', N'{Q( documentation )}', 0, 1, N'{tagName}', N'{Q( markup )}', 1,
            N'{enabledCommands}', N'{Q( parameters )}', 0, '{guid}', GETDATE(), GETDATE());";
        }

        private static string Q( string value ) => value.Replace( "'", "''" );
    }
}
