Shortcodes for web pages
Shortcodes put gallery photos on a website page without copying any links. Type one into an HTML Content block (or any content that runs Lava), on its own line, and save. This chapter is for people who edit the website.

### Which photos they use

Shortcodes only use photos that are processed, **Public**, not flagged and less than 3 years old. Unless you name one photo, they pick at random from the photos that match, every time the page loads, so the page stays fresh. To use one particular photo, open it in the gallery and click **Copy** next to its **GUID**.

Write each value in single quotes, like `{[ photo keyword:'worship' ]}`.

### One photo

| Example | Shows |
|---|---|
| `{[ photo guid:'…' ]}` | That photo, as wide as the column |
| `{[ photo keyword:'worship' layout:'wide' ]}` | A random worship photo, cropped to 16:9 |
| `{[ photo keyword:'kids' layout:'square-right' ]}` | A small square on the right, with the next paragraph wrapping around it (above the text on phones). Put it just before that paragraph. |
| `{[ photo guid:'…' width:'800' height:'600' ]}` | Cropped to exactly 800 × 600. Add `fit:'fit'` to keep the whole photo inside that size instead. |

Layouts: `square`, `wide` (16:9), `ultrawide` (3:1), `square-left` and `square-right`. The photo's description becomes its alt text; give `alt:'…'` to use different words.

### A grid of photos

`{[ photobento count:'4' keyword:'groups' ]}` shows 3, 4 or 6 photos (6 if you leave `count` out) in a tiled grid. Wide photos go in the wide spaces. Add `flip:'true'` to mirror the layout.

![A four-photo grid on the Adults page]({{img:shortcode-bento}})

### A banner

`{[ photobanner title:'Join our team' text:'…' buttontext:'See jobs' buttonlink:'/jobs' keyword:'serve' ]}` puts a photo behind a heading, text and a button. `eyebrow` adds a small line above the title. Without a photo (no `guid` and no filter), it's a plain dark card.

### Choosing photos by keyword, audience or rating

`photo`, `photobento`, `photobanner` and `photogallery` all take these:

- `keyword`: one or more keywords, separated by commas: `keyword:'kids,summer'`.
- `keywordmatch`: `any` (the default: photos with any of the keywords) or `all` (only photos with every one).
- `audience`: who the photo is for, like `audience:'Students'`.
- `rating`: the fewest stars a photo needs: `rating:'4'`.

If a keyword is merged into another on the setup page, change any shortcode that uses the old name.

### A whole gallery

`{[ photogallery ]}` puts a browsable gallery on a public page, with search, a star filter and downloads. The download icon on each photo opens a menu of sizes with their pixels: **Large** (up to 3840 px, never the original) and **Medium** (1920 px); a photo 1920 px or smaller has one entry, **Download**. Put it in a full-width area of the page, one per page.

- `view`: the layout it opens in: `bento` (the default), `grid` or `filmstrip`.
- `theme`: `dark` (the default) or `light`.
- `title` and `showtitle:'false'` change or hide the heading; `download:'false'` turns off downloads.
- A filter (above) limits which photos it shows.

### The upload page

`{[ photoupload ]}` makes a page where people with **Upload and edit** access can add photos (see [Uploading photos](https://rock.vrl.church/rockumentation/photo-gallery-pro/uploading-photos)). Anyone else is asked to sign in, or told they don't have access.

- `keywords` and `audience`: added to every photo uploaded on this page, for example `keywords:'camp' audience:'Students'` on a camp upload page. The audience isn't shown on the page; it's added quietly.
- `public:'no'`: new photos start as not public.
- `event`: skips the event step and links every photo to that event.
- `galleryurl`: a link to the gallery on the last step.

Turn off output caching on the block that holds it, because what it shows depends on who is signed in.

### Shared event photos

`{[ photoshare ]}` is the page guests use to see an event's photos (see [Sharing an event's photos](https://rock.vrl.church/rockumentation/photo-gallery-pro/sharing-an-events-photos)). One page serves every event; an administrator puts its address on the setup page.

- `title` and `showtitle:'false'` change or hide the heading.
- `theme`: leave it out to use the site's own colors, or use `dark` or `light`.

Set the block's cache duration to 0.

### All the options

Every shortcode also takes `class:'…'` for extra CSS classes. The full list of options, with defaults, is in Rock under **Admin Tools → CMS → Lava Shortcodes**.
