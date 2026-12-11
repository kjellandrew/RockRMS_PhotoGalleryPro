# Photo Gallery Pro

A Rock RMS plugin for an internal photo library. Editors upload one full-resolution photo. A Rock job then makes a thumbnail and a mid-resolution file (3840 px on the longest side) in the background, and the gallery, the URL builder and Insert from Gallery serve those instead of resizing the original on every request.

**Status: in development.** Only the plugin shell and a status endpoint exist so far.

Requires Rock v19 (built against 19.8.1). Uses the ImageSharp library that ships with Rock; no extra assemblies are installed.

## Build

```
scripts/fetch-rock-refs.sh
```

```
dotnet build src/dev.uplands.PhotoGalleryPro -c Release
```

`fetch-rock-refs.sh` copies the assemblies the plugin compiles against from a Rock site's `bin` folder into `lib/rock`. Set `ROCK_DEV_SITE` to your site's root folder.

## Status endpoint

`GET /api/dev_uplands/PhotoGalleryPro/Status`, signed in as a Rock administrator. It reports the plugin, Rock and ImageSharp versions, whether the process is 64-bit, and the result of a small resize test.
