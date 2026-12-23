# Photo Gallery Pro

A Rock RMS plugin for an internal photo library. Staff upload full-resolution photos; a Rock job makes a thumbnail and a mid-resolution copy of each one in the background. The gallery, downloads and image links then use those copies instead of resizing a 25 MB original on every request.

- Grid, Filmstrip, Events (one card per event with photos; the cover is the photo chosen with **Use as cover of** in its details panel, or else the event's highest-rated photo) and Deleted views, search, keyword / audience / event filters, star ratings
- Personal favorites: a heart on each photo and a Favorites filter, kept per person (Rock Following records)
- Upload by button or drag-and-drop, many files at once; processing runs one photo at a time
- Duplicate file names are caught before upload: the new file and the photo already in the gallery side by side, then Skip or Upload anyway
- Description, rating, keywords and date taken are read from the photo's XMP/IPTC/EXIF metadata; editors can set or correct the date taken in the details panel
- Edit one photo, or select many and add or remove keywords, audience and events in one go
- Link photos to calendar event occurrences
- Downloads in several sizes from the gallery's download dialog or a shareable staff page, each logged as an interaction
- Shareable links: the gallery's address keeps the search, filters, view and open photo, so a link reopens the same collection
- Tabler icons, like Rock's own UI (Rock drops FontAwesome in v21)
- Soft delete, one photo or a whole selection, with Undo and recovery until Rock's cleanup job purges the files
- Flagging: anyone who can browse flags a photo with a reason (consent withdrawn, person no longer participating, outdated, poor quality, duplicate, other); people who can upload and edit clear the flag or delete the photo
- Shelf life: photos taken (or, without a date taken, uploaded) more than 3 years ago stay in the gallery but aren't used by shortcodes or Insert from Gallery
- **Insert from Photo Gallery Pro** in Rock's HTML editor
- Lava shortcodes for a photo, a bento grid, a banner and a public gallery page
- A setup page in three tabs: Setup (checklist and storage test), Cleanup (counts of flagged photos, photos over 3 years old and photos with no date taken, each opening the gallery filtered to them; possible duplicates in pairs, by file name or by file size and dimensions, with a "Not duplicates" mark that keeps a pair off the list; keywords with how many photos use each, deleting unused ones and merging one into another) and Permissions (role picker)

Requires Rock v19 (built against 19.8.1, runs on 19.9) and Rock's **Azure Blob Storage** file storage provider. Uses the ImageSharp library that ships with Rock; no other assemblies are installed.

## Install

### 1. Prepare Azure storage

1. Create (or pick) a **container** in your Azure storage account. Rock does not create containers.
2. In Rock, open **Admin Tools → Settings → File Storage Providers → Azure Blob Storage**. Fill in Account Name, Account Key and Default Container Name, and make it Active.

The plugin's two File Types can use the provider's default container or a container of their own; you choose on the setup page (step 4). Folders inside the container need nothing.

### 2. Check the upload limit

Large photos are limited by IIS, not Rock. In Rock's `web.config`, `maxAllowedContentLength` (bytes) and `httpRuntime maxRequestLength` (KB) must be larger than your largest photo. 100 MB is plenty for most cameras.

### 3. Copy the files

| From | To |
|---|---|
| `dev.uplands.PhotoGalleryPro.dll` | `RockWeb/bin/` |
| everything in `web/` | `RockWeb/Plugins/dev_uplands/PhotoGalleryPro/` |

Copying the DLL restarts Rock. On start, Rock runs the plugin's migrations, which create:

- File Types **Photo Gallery Pro** (originals) and **Photo Gallery Resized** (generated copies), both on the Azure provider, folders `photo-gallery-pro` and `photo-gallery-resized`
- Their attributes (keywords, audience, rating, public, date taken, links between originals and copies, processing status)
- Defined Type **Photo Gallery Pro Keywords** (audience uses Rock's Audience Type)
- Lava Application **PhotoGalleryPro**, slug `photo-gallery-pro`, with its endpoints
- Page **Photo Gallery Pro** under **Intranet → Tools**, route `/photo-gallery` (under Rock's main **Tools** menu if Intranet → Tools has been deleted)
- Hidden page **Photo Download**, route `/photo-download/{PhotoGuid}` (the address the download dialog's *Copy page link* gives out), and interaction channel **Photo Gallery Pro Downloads**
- Page **Photo Gallery Pro** under **Admin Tools → Installed Plugins**, route `/admin/plugins/photo-gallery-pro` (the setup page)
- Job **Photo Gallery Pro: Process Photos**, every 2 minutes
- An HTML Content block in the internal site's Header zone (site level) that loads `picker.js`
- Lava shortcodes `photo`, `photobento`, `photobanner` and `photogallery` (a tag another shortcode already uses is skipped; the checklist says so)

Pages are ordinary pages: move, rename or re-secure them in Rock as you like. A route that another page already uses is skipped.

If a migration fails, Rock logs it in **Admin Tools → System → Exceptions** ("Plugin Migration error occurred in …") and tries again on the next restart.

### 4. Run setup

Open **Admin Tools → Installed Plugins → Photo Gallery Pro**.

- **Checklist**: migrations, storage provider, container, storage test, the job, image processing (and 64-bit), the Lava Application, the gallery page and the shortcodes. Each problem links to the Rock screen that fixes it.
- **Storage**: enter the container for both File Types, or leave it blank for the provider's default. **Test** writes, reads back and deletes a small file in each folder; **Test and save** saves only if the test passes. Photos already uploaded stay where they are.
- **Photographers**: search for and choose the group whose active members can be credited as a photo's photographer: a security role, a serving team or any other group. Add outside photographers to Rock and to the group. Until a group is chosen, the Photographer field is hidden. Photos keep their photographer after that person leaves the group. Stored as the Rock system setting `dev_uplands.PhotoGalleryPro.PhotographersGroup`.
- **Who can use the gallery**: tick roles for *Browse*, *Download* and *Upload and edit*. Each includes the ones before it. "All Users" and "All signed-in people" are offered too. Rock Administrators are always included. Saving replaces the rules on the gallery's Lava Application, the gallery and download pages, the Photo Gallery Pro File Type and the keyword list.
  - *Browse*: open the gallery, search, view details and previews.
  - *Download*: also the Download button (sizes, logged) and the details preview's link to the original. Stored as View on the download page.
  - *Upload and edit*: also upload, edit, rate, delete and recover, and the GUID and Build URL tools (in the details panel and on the filmstrip).
  - This hides the ways to get a full-size copy. It can't stop someone saving a preview they can see, and photo files stay reachable by link, because the website's pages show them.

Default access after install (Download starts out the same as Browse):

| Role | Browse | Download | Upload and edit |
|---|---|---|---|
| RSR - Rock Administration | ✓ | ✓ | ✓ |
| WEB - Administration | ✓ | ✓ | ✓ |
| RSR - Staff Workers | ✓ | ✓ | |
| RSR - Staff Like Workers | ✓ | ✓ | |

The setup page itself is open to Rock Administrators. Granting View on it grants setup, including the Cleanup tab.

### 5. Try it

Open **Intranet → Tools → Photo Gallery Pro** and upload a photo. The tile shows *Processing…* and turns into a thumbnail when the job has made the copies, usually within a minute (the upload starts the job right away).

## How photos are processed

| Copy | Size | Format |
|---|---|---|
| Thumbnail | 512 px on the longest side | JPEG quality 50 (PNG stays PNG) |
| Mid-res | 3840 px on the longest side, only when the original is larger | JPEG quality 60 (PNG stays PNG) |

- Supported uploads: JPEG, PNG, GIF, TIFF, BMP, WebP. HEIC and camera RAW files are refused in the browser; export them as JPEG first.
- Orientation is applied. Colour profiles are kept on the copies; other metadata (including GPS) is removed from them. The original is never changed.
- Metadata from the file fills only empty fields: description, rating, keywords (lowercased; new ones are added to the keyword list) and date taken.
- A photo that fails three times is marked *Failed* with the reason. The tile offers Retry and Delete.
- Photos over 120 megapixels are refused. Change this with the job's **Max Megapixels** setting.
- Once an hour the job removes copies and event links whose original Rock's cleanup job has purged.

When a photo is reprocessed, its copies keep their GUIDs (unless their format changes), so image URLs already used in content keep working.

**Replace** (details panel, *Upload and edit*): the browser uploads the new file with `FileUploader.ashx` as a temporary file, then REST `Replace` (POST `{Photo, File}`) swaps the two files' contents. The photo keeps its Guid, file name (the Azure blob name comes from Guid + FileName, so the blob is overwritten in place), details and rendition GUIDs; the temporary file now holds the previous version as a backup (*Description* "Photo Gallery Pro: replaced version of {guid}", hidden from Recover). The photo is reprocessed without reading the new file's metadata. `Replace/Undo` (POST `{Photo, Backup}`) swaps them back until Rock's cleanup job purges the backup, about a day later. Only the same format is accepted (JPEG for JPEG, PNG for PNG), so the copies keep their records. Shortcode URLs carry a version and show the new file at once; an `<img>` inserted with *Insert from Photo Gallery Pro* has no version, so a browser that cached it may show the old image until its cache expires.

## Using photos on a page

- Thumbnail or mid-res copy at any width: `/GetImage.ashx?guid={copy guid}&w={width}`
- Original: `/GetFile.ashx?guid={photo guid}`

The details panel's link builder makes these URLs (fit or crop, width, height, format) and copies them.

### Insert from Photo Gallery Pro

Every HTML editor on the internal site (HTML Content blocks, content channel items) gets a toolbar button that opens the gallery: search, filter by rating, pick a photo, choose a size and alt text, and it inserts an `<img>` at the cursor. In code view it inserts at the editor's cursor; with a photo selected in the editor it replaces that photo. The image uses the mid-res copy, so Rock never resizes an original for a page. Only processed photos that aren't marked *Public: No*, aren't flagged and are under 3 years old are listed, and only people with Browse access see any.

Not covered: editors inside iframe dialogs, and Obsidian (TinyMCE) editors.

### Photo attribute

The plugin adds the field type **Photo Gallery Pro Photo**. Add it to a content channel, page, workflow, group, block or anything else with attributes, like any other field type. The edit control shows **Choose from gallery**, which opens the same panel as Insert from Gallery (only usable photos are listed), then a thumbnail with **Change** and **Remove**. It stores the photo's Guid, not a copy of the file; photos come from the gallery only (upload there first).

| Lava | Gives |
|---|---|
| `{{ Item \| Attribute:'HeroPhoto' }}` | The photo, the same markup as `{[ photo guid:'…' ]}` |
| `{{ Item \| Attribute:'HeroPhoto','Url' }}` | URL of the largest web copy (3840 px) |
| `{{ Item \| Attribute:'HeroPhoto','RawValue' }}` | The Guid, for `{[ photo guid:'…' layout:'wide' ]}` and other sizes |

A photo that pages may not show (deleted, flagged, *Public: No*, older than 3 years) renders nothing and has no URL; the edit control says why.

Both kinds of Rock screen show the picker. WebForms screens use the plugin's own control. Obsidian screens (Content Channel Detail, Event Item Detail, some Workflow Entry and Page Properties blocks) use an edit component that `picker.js` registers with Obsidian's field type registry. That registry isn't an official extension point, so check it after each Rock upgrade. `picker.js` must load before Obsidian blocks render, which is why the loader tag has no `defer`. On a page without `picker.js`, an Obsidian screen shows a plain text box where you can paste a photo's Guid; anything that isn't a gallery photo is cleared on save.

To move from an Image attribute, add a Photo attribute beside it and update the template that reads it.

### Lava shortcodes

Each picks from processed photos that aren't marked *Public: No*, aren't flagged and are under 3 years old (date taken, else upload date), at random on every render, and serves the mid-res copy with a `srcset`. Full parameter lists are in **Admin Tools → CMS → Lava Shortcodes**.

| Shortcode | What it shows |
|---|---|
| `{[ photo guid:'…' width:'1200' height:'800' ]}` | One photo, by Guid or at random from the filters. `width`/`height` with `fit` crop or fit, or `layout` `square`, `wide`, `ultrawide`, `square-left`, `square-right` (floated beside the text) |
| `{[ photobento count:'4' keyword:'worship' ]}` | 3, 4 or 6 photos in a bento grid; wide photos go to the wide slots; `flip:'true'` mirrors it |
| `{[ photobanner title:'Join our team' buttontext:'See jobs' buttonlink:'/jobs' guid:'…' ]}` | A photo with `eyebrow`, `title`, `text` and a button over a dark wash; without `guid` or a filter, a plain dark card |
| `{[ photogallery ]}` | The public gallery: bento, grid and filmstrip layouts, search by keyword, a rating filter, downloads (a download icon on each tile and on the filmstrip photo, with a size menu: Large, the mid-res copy, and Medium, 1920 px), and a *Photo by* credit from the Photographer under the filmstrip photo. `title`, `showtitle`, `view`, `theme` (`dark` or `light`), `download`. Put it in a full-width zone, one per page |
| `{[ photoshare ]}` | Event galleries for guests, with or without a password (see *Shared event photos* below). `event`, `title`, `showtitle`, `theme`, `class` |

Filters on all four (on `photogallery` they limit which photos it shows): `keyword` (names or Guids, comma-separated), `keywordmatch` (`any` or `all`), `audience`, `rating` (lowest stars). Every shortcode takes `class` for extra classes.

Styles come from `shortcodes.css` (classes start with `pgp-`). Restyle them from your theme with custom properties: `--pgp-radius`, `--pgp-gap`, `--pgp-space`, `--pgp-placeholder`, `--pgp-banner-height`, `--pgp-banner-bg`, `--pgp-banner-color`, `--pgp-accent`. The banner's button also has Bootstrap's `btn btn-primary`.

Both stylesheets put their rules in the cascade layer `pgp`, so any rule in your theme beats them, whatever its selector, without `!important`. The photo shortcode's size is set the same way: it writes `--pgp-ratio` and `--pgp-max` on the figure instead of an inline `aspect-ratio` and `max-width`, so a theme rule can still make a photo fill its own frame. A few rules stay outside the layer on purpose, so that a theme's rules for bare elements (`figure`, `img`, `section`, `h2`, `p`, and in the gallery `button`, `input`, `select`, `ul`, `a`) can't break them: block spacing, photos filling their frames, the banner's grid and text colours, and the gallery's controls. Override those with a selector at least as specific, for example `.my-section .pgp-block { margin-block: 0; }`.

The gallery has its own `photogallery.css` and `photogallery.js` (classes start with `pgp-gallery`), with properties `--pgp-gallery-bg`, `--pgp-gallery-color`, `--pgp-gallery-muted`, `--pgp-gallery-line`, `--pgp-gallery-control`, `--pgp-gallery-tile`, `--pgp-gallery-gap`, `--pgp-gallery-radius`, `--pgp-accent`, `--pgp-accent-text` and `--pgp-scroll-offset` (room for a fixed site header). It doesn't change the page around it; to darken the whole page behind a dark gallery add `body:has(.pgp-gallery--dark) { background: … }` to your theme.

### Upload page

`{[ photoupload ]}` puts an upload page on any page, internal or public site. Three steps: *Do you want to link these photos to an event?* **Yes, choose event** (the primary button; it only appears when there are events to offer) opens a search of event occurrences from the last 90 days and the next 7 (no list until 2 letters are typed; **Show older events** widens it to the last 2 years) (meant for camp or a retreat; weekly gatherings use a keyword), or **No event**; then upload photos or whole folders (drag and drop, or **Choose photos** / **Choose a folder**), then add keywords, photographer and *Show on the website* to everything just uploaded (the page's `audience`, if set, is added without being shown).

- Only people with *Upload and edit* can use it. Anyone not signed in gets a **Sign in** button (to `loginurl`, default `/Login`, with the page as `returnurl`); signed-in people without access are told so. Rock's uploader, the Process action and the `batch` and `duplicates` endpoints check again on every request.
- Each photo is linked to the event, and gets the `keywords` parameter's keywords, as soon as it's uploaded, so skipping step 3 loses neither. A file with the same name and size as a photo already in the gallery is skipped, with **Upload anyway**. HEIC and RAW files are refused ("export as JPEG"); other non-photo files and hidden files (`.DS_Store`) are left out.
- Parameters: `event` (an occurrence Guid: skips step 1), `keywords` (always added), `audience` (added to every photo without being shown, names or Guids), `public` (`yes` or `no`), `loginurl`, `galleryurl` (a link on the last step, opened in a new tab; a path is put on the internal site's Internal Application Root, a full `https://` address is used as is), `class`.
- Controls use Rock's own classes (`btn`, `form-group`, `form-control`, `radio`, `checkbox` with `label-text`), so the site's theme styles them. `photoupload.css` lays out the rest in the `pgp` layer, with `--pgp-upload-accent`, `--pgp-upload-border`, `--pgp-upload-bg`, `--pgp-upload-radius`, `--pgp-upload-gap` and `--pgp-upload-max`; the step `data-step="event|upload|details|done"` and each file row's `data-state` are there for themes. The step switching and the event rows stay outside the layer.
- Turn off output caching on the block that holds it: what it shows depends on who is signed in.

### Shared event photos

`{[ photoshare ]}` lets guests see and download an event's photos, usually with a password, without signing in. Put it on a page of the public site.

- **Share an event:** on the gallery's Events view, people with *Upload and edit* get a share button on each event card. **Share photos** turns sharing on, sets the password (**New** makes one up; blank means no password, after an "are you sure?" step), an optional last day, and **Unlisted** (left off the guest list; only its link opens it). **Copy link** gives the shared photos page with `?event=…`; an administrator sets that page's address once on the setup page (*Shared event photos*). Shared events show a **Shared** badge. The settings are Event Item Occurrence attributes (*Share Photos*, *Photo Password*, *Share Photos Until*; migration 26; *Unlisted Photos*, migration 28), so they also show on the occurrence in Rock.
- **What guests see:** the shared events (sharing on, not unlisted, not past the last day, at least one photo), each with its cover. An unlisted event is listed only when it's the one asked for (`?event=…` or `event`). Choosing one asks for the password, if it has one; then it opens the photos in the public gallery's grid and filmstrip (no bento, search, rating filter or keyword chips; the filmstrip shows the *Photo by* credit). Its grid and filmstrip thumbnails keep each photo's shape: justified rows of one height that fill the width (`--pgp-gallery-row`, 220px; 120px on phones), and a strip of thumbnails of one height. Passwords don't need matching capitals. An unlock lasts 3 days, or until the password changes, sharing is turned off or the last day passes. 10 wrong tries per visitor and event lock that visitor out for 15 minutes.
- **Which photos:** every live, processed photo linked to the event, *Public: No* included (the password, or the unlisted link, is the protection). Flagged and deleted photos never show. The event's cover comes first, then the rest by date taken (else uploaded), oldest first.
- **Downloads:** *Large* (the mid-res copy, up to 3840 px, or the original when it is that size or smaller) and *Medium* (1920 px, only when the photo is larger). Never a larger original. Each download is logged in the *Photo Gallery Pro Downloads* interaction channel as "Shared · {event} · {size}".
- Parameters: `event` (one occurrence only), `title`, `showtitle`, `theme` (for the photos: blank or `site`, the default, takes the page's own colours with no background or padding, so it suits light and dark sites; `dark` and `light` are `{[ photogallery ]}`'s panels), `class`. Set the block's cache duration to 0.
- Styling: `photoshare.css` shows each event as a card whose colours come from the site (Rock's `--color-interface-softest` surface, a border of the text colour, `--color-primary` on hover). It sits in the `pgp` layer, with `--pgp-share-gap`, `--pgp-share-min`, `--pgp-share-accent`, `--pgp-share-card-bg`, `--pgp-share-border`, `--pgp-share-radius`, `--pgp-share-dialog-bg` and `--pgp-share-dialog-color`; the photos use `photogallery.css`.
- REST actions (open to guests, checked on every call): `Share/Unlock` (POST, checks the password and sets an HttpOnly cookie signed with a key kept in a Rock system setting), `Share/Photos`, `Share/Download`. `Share/Settings` (GET and POST) is for *Upload and edit*; `Setup/SharePage` (POST) for whoever may use the setup page.

## Removing the plugin

Rock has no uninstall for a plugin copied in by hand. Delete the DLL from `bin` and the `Plugins/dev_uplands/PhotoGalleryPro` folder, then remove in Rock what you no longer want: the gallery page under Intranet → Tools, the setup page under Installed Plugins, the download page, the picker's Header block, the four shortcodes, any Photo Gallery Pro Photo attributes (then the field type), the Lava Application, the job, and the File Types (after deleting their photos).

## Build

```
scripts/fetch-rock-refs.sh
```

```
dotnet build src/dev.uplands.PhotoGalleryPro -c Release
```

`fetch-rock-refs.sh` copies the assemblies the plugin compiles against from a Rock site's `bin` folder into `lib/rock` (set `ROCK_DEV_SITE` to the site's root folder). Re-run it after every Rock upgrade. Nothing in `lib/rock` is shipped.

`scripts/deploy-dev.sh` builds and copies the DLL and `web/` to a development site. It refuses any path that isn't a dev site; there is no production deploy script.

## Status endpoint

`GET /api/dev_uplands/PhotoGalleryPro/Status`, signed in as someone who can upload. It reports versions, 64-bit, an image-processing test, the Rock objects the migrations created, processing counts and recent photos. It never returns storage account names or keys.
