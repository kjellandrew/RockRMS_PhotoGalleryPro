# Brief: add the Photo Gallery Pro upload page to the external site

You're adding an upload page to the external website using a Lava shortcode that the
Photo Gallery Pro plugin provides. You don't need to write any upload code. Your job is
to place the shortcode, set up the page and its security, and style it to match the
theme.

## What it is

`{[ photoupload ]}` is a three-step upload page for the church's photo library:

1. **Event:** "Do you want to link these photos to an event?" Two buttons: **Yes, choose event**
   (primary) and **No event**. Yes opens a search of event occurrences from the
   last 90 days and the next 7 (a **Show older events** checkbox under the search widens it to
   2 years). Nothing is listed until they type 2 letters. Events are meant for camp or a retreat; weekly
   gatherings use a keyword instead.
2. **Upload:** they drag photos or whole folders onto the page, or use **Choose photos**
   or **Choose a folder**. Once files start uploading, the drop zone is replaced by
   one line ("Uploading 3 / 12") and one progress bar; **Add more photos** brings the zone
   back when they're done. Each photo is linked to the event as soon as it's up. Duplicates (same name and size) are skipped, with
   **Upload anyway**. HEIC and RAW files are refused. The browser warns before leaving
   mid-upload.
3. **Details:** keywords, photographer and "Show on the website" are added
   to every photo from this upload. **Skip** finishes without adding
   anything more. The event and the shortcode's `keywords` are already on each photo.

The last screen says how many photos were added and offers **Upload more**, plus a link
to the gallery if `galleryurl` is set.

## Place it

1. Create a page on the external site, e.g. `/photos/upload`.
2. Add an **HTML Content** block in the main zone, with only:
   ```
   {[ photoupload loginurl:'/login' galleryurl:'/photo-gallery' ]}
   ```
   - `loginurl`: this site's own sign-in page. The shortcode adds `returnurl` so people
     come back here after signing in.
   - `galleryurl`: optional. The gallery is an internal page, so link it only if the
     people uploading also use the internal site. A path like `/photo-gallery` is put on
     the internal site's address (Rock's Internal Application Root), whatever site the
     upload page is on; a full `https://` address is used as is. It opens in a new tab.
3. In the block's settings, set **Cache Duration to 0**. What the page shows depends on
   who is signed in, so it must never be cached.
4. Use only one `photoupload` per page.

Other parameters, if you want them:

| Parameter | Use |
|---|---|
| `event:'<occurrence guid>'` | A page for one event. Skips step 1 and links every photo to that event. |
| `keywords:'camp'` | Keywords always added, comma-separated. New ones are created, in lowercase. |
| `audience:'Students'` | Audiences added to every photo, by name or Guid. Not shown on the page. |
| `public:'no'` | Starts "Show on the website" at No. The default is yes. |
| `class:'my-class'` | Extra classes on the outer element. |

## Security

- **Only people with "Upload and edit"** in Photo Gallery Pro can use it. This is set on
  the plugin's setup page, Permissions tab, by the gallery's admins. Don't change it from
  the site.
- If someone isn't signed in, they see "Sign in to upload photos" and a **Sign in**
  button. If they're signed in without access, they're told so.
- The server checks every request again: Rock's file uploader, the processing endpoint,
  and the gallery's endpoints. The page can be public, but restricting the page itself
  to signed-in people is fine too.
- They must be signed in **on this site's domain**. The uploads go to this same Rock
  install, so nothing else is needed.

## Styling

**Don't copy, fork or rewrite `photoupload.js` or the markup.** They're shipped by the
plugin and updated with it. Style the page from the theme only.

**Controls already use Rock/Bootstrap classes, so the theme styles them:**
- buttons: `btn btn-primary`, `btn btn-default`, `btn btn-link`
- fields: `form-group`, `form-control`, `control-label`, `help-block`
- radios and checkboxes: Rock's `.radio` / `.checkbox` markup,
  `<label><input><span class="label-text">…</span></label>`

**Custom properties** (set them on `:root`, the page, or your `class`):

| Property | Default | Controls |
|---|---|---|
| `--pgp-upload-accent` | `var(--color-primary, currentColor)` | drop-zone highlight, selected event, progress bar |
| `--pgp-upload-border` | currentColor at 25% | lines and the drop zone's dashes |
| `--pgp-upload-bg` | transparent | drop-zone background |
| `--pgp-upload-radius` | `8px` | corners |
| `--pgp-upload-gap` | `1rem` | space between parts |
| `--pgp-upload-max` | `48rem` | widest the whole thing gets (it's centred) |

The page's own font and text colour are used throughout, so it works on light and dark
sections.

**Classes and states:**
- Outer element: `.pgp-upload`, with:
  - `data-step="event|upload|details|done"`: the step showing
  - `.is-uploading`, `.has-items`, `.is-saving`: states
  - `.is-started` (uploads begun: zone hidden), `.is-done`, `.is-adding-more`
  - `.pgp-upload--signin`, `.pgp-upload--denied`: the not-signed-in and no-access
    messages
- Steps: `.pgp-upload__step--event`, `--upload`, `--details`, `--done`. Inside them:
  - `.pgp-upload__heading`, `__message`, `__actions`
  - `.pgp-upload__chosen`: the "Event: …" line above steps 2 and 3
- Step 1: `.pgp-upload__event-choice` (the two buttons), `__event-picker` (the list,
  opened: `.pgp-upload.is-picking-event`), `__event-note`, `.pgp-upload__events` (list),
  `.pgp-upload__event` (row, `.is-selected`), `__event-name`, `__event-meta`
- Step 2:
  - drop zone: `.pgp-upload__zone` (`.is-dragover`), `__icon`, `__zone-text`, `__pick`,
    `__hint`
  - progress: `.pgp-upload__summary` (the "3 / 12" line), `__total` (the bar), `__add-more`
  - `__list`: only rows that need a word show (warning, skipped, rejected, failed). Each
    row: `.pgp-upload__item` with
    `data-state="waiting|uploading|added|warning|skipped|rejected|failed"`; inside it
    `__name`, `__size`, `__status`, `__anyway`
- Step 3: `.pgp-upload__photographer`, `__public`, `__error`, `__save` with `__spinner`
  (shown while saving) and `__save-text`

**How the CSS cascade works here:**
- Most of `photoupload.css` sits in the cascade layer `pgp`, so any theme rule outside a
  layer beats it whatever its selector. No `!important` needed.
- A few rules stay outside the layer on purpose: the step switching (which step shows)
  and the event rows' layout. Otherwise a theme's rules for bare `section` or `label`
  elements would break them. To change those, use a selector at least as specific, e.g.
  `.my-page .pgp-upload__event-label { padding: 1rem; }`.
- Don't override `display` on `.pgp-upload__step`. That's what hides the other steps.

## Check when done

- [ ] Signed out: the page shows "Sign in to upload photos". Sign in returns to the
      page.
- [ ] Signed in as someone without Upload and edit: the page shows the no-access
      message.
- [ ] Signed in with access, the full flow works:
  - [ ] pick an event
  - [ ] drop a folder, and a few photos land
  - [ ] add a keyword, then Save details
  - [ ] the done screen shows
- [ ] In the internal gallery (https://rock.vrl.church/photo-gallery), those photos show
      the event and keyword. Delete them if they were only a test.
- [ ] It looks right on a phone and in light and dark sections of the theme.

The plugin and this shortcode must be installed on production first (Photo Gallery Pro
migration 25). If `{[ photoupload ]}` renders as plain text, it isn't installed yet.
