# Photo Gallery Pro

A Rock RMS plugin for an internal photo library. Staff upload full-resolution photos; a Rock job makes a thumbnail and a mid-resolution copy of each one in the background. The gallery, downloads and image links then use those copies instead of resizing a 25 MB original on every request.

- Grid and filmstrip views, search, keyword / audience / event filters, star ratings
- Upload by button or drag-and-drop, many files at once; processing runs one photo at a time
- Description, rating, keywords and date taken are read from the photo's XMP/IPTC/EXIF metadata
- Edit one photo, or select many and add or remove keywords, audience and events in one go
- Link photos to calendar event occurrences
- Downloads in several sizes, each logged as an interaction
- Soft delete with recovery until Rock's cleanup job purges the file
- A setup page with a checklist, a storage test and a role picker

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
- Hidden page **Photo Download**, route `/photo-download/{PhotoGuid}`, and interaction channel **Photo Gallery Pro Downloads**
- Page **Photo Gallery Pro** under **Admin Tools → Installed Plugins**, route `/admin/plugins/photo-gallery-pro` (the setup page)
- Job **Photo Gallery Pro: Process Photos**, every 2 minutes

Pages are ordinary pages: move, rename or re-secure them in Rock as you like. A route that another page already uses is skipped.

If a migration fails, Rock logs it in **Admin Tools → System → Exceptions** ("Plugin Migration error occurred in …") and tries again on the next restart.

### 4. Run setup

Open **Admin Tools → Installed Plugins → Photo Gallery Pro**.

- **Checklist**: migrations, storage provider, container, storage test, the job, image processing (and 64-bit), the Lava Application and the gallery page. Each problem links to the Rock screen that fixes it.
- **Storage**: enter the container for both File Types, or leave it blank for the provider's default. **Test** writes, reads back and deletes a small file in each folder; **Test and save** saves only if the test passes. Photos already uploaded stay where they are.
- **Who can use the gallery**: tick roles for *Browse and download* and *Upload and edit*. "All Users" and "All signed-in people" are offered too. Rock Administrators are always included. Saving replaces the rules on the gallery's Lava Application, the gallery and download pages, the Photo Gallery Pro File Type and the keyword list.

Default access after install:

| Role | Browse and download | Upload and edit |
|---|---|---|
| RSR - Rock Administration | ✓ | ✓ |
| WEB - Administration | ✓ | ✓ |
| RSR - Staff Workers | ✓ | |
| RSR - Staff Like Workers | ✓ | |

The setup page itself is open to Rock Administrators. Granting View on it grants setup.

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

## Using photos on a page

- Thumbnail or mid-res copy at any width: `/GetImage.ashx?guid={copy guid}&w={width}`
- Original: `/GetFile.ashx?guid={photo guid}`

The details panel's link builder makes these URLs (fit or crop, width, height, format) and copies them.

## Removing the plugin

Rock has no uninstall for a plugin copied in by hand. Delete the DLL from `bin` and the `Plugins/dev_uplands/PhotoGalleryPro` folder, then remove in Rock what you no longer want: the gallery page under Intranet → Tools, the setup page under Installed Plugins, the download page, the Lava Application, the job, and the File Types (after deleting their photos).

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
