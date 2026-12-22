# Brief: add the shared event photos page to the external site

## What it is

`{[ photoshare ]}` is a Lava shortcode from the Photo Gallery Pro plugin. It lists the
events whose photos staff have shared. A guest picks their event, types the password they
were given, and sees the photos in the same gallery as `{[ photogallery ]}`, limited to grid and filmstrip
(no search or filters), with **Large** and **Medium** downloads. No sign-in.

Staff share an event in the internal gallery (Events view → share button on the card),
where they set the password and an optional last day. **Copy link** gives this page with
`?event=…`, which opens that event's password prompt directly.

## Place it

1. Create a page on the external site, e.g. `/photos`. A Rock administrator enters its full
   address once on the Photo Gallery Pro setup page (*Shared event photos*).
2. Add an **HTML Content** block in a full-width zone, with only:
   ```
   {[ photoshare ]}
   ```
   - `title`: heading above the list (default: the page's title); `showtitle:'false'` hides it.
   - `theme`: leave it out. The default (`site`) gives the photo gallery no background or
     padding and takes its text, lines and placeholders from the page's text colour, so it
     follows the site in light and dark. The selected layout uses `--pgp-accent`, else
     `--color-primary`. `dark` and `light` force `{[ photogallery ]}`'s panels.
   - `event`: one occurrence Guid, for a page that only ever shows one event.
   - `class`: extra classes on the outer element.
3. Set the block's **Cache Duration to 0**.
4. One `photoshare` per page.

## Security

The page itself is public. The server checks the password, the event's sharing and its last
day on every request for photos or downloads; the unlock is an HttpOnly cookie (3 days).
Nothing on the page before unlocking reveals the photos except each event's cover.

## Styling

Each event is a card: the cover (4:3) on top, the name and "date · n photos" below. Its
colours come from the site: background `--color-interface-softest` (else none), a border of
the text colour at 15%, the accent (`--color-primary`) on hover and focus, 8px corners.
To match the site's own cards, set the properties below or style the hooks in the theme.
Everything sits in the cascade layer `pgp`, so any theme rule outside a layer wins without
`!important`. Headings, the password field and buttons use the theme's own styles (Rock
classes `form-group`, `form-control`, `btn btn-primary`, `btn-link`).

Custom properties (set on `:root`, a section, or the `class` you pass):

| Property | Default | What |
|---|---|---|
| `--pgp-share-gap` | 1.5rem | space between cards |
| `--pgp-share-min` | 15rem | narrowest card |
| `--pgp-share-accent` | `var(--color-primary, currentColor)` | card hover border, focus ring |
| `--pgp-share-card-bg` | `--color-interface-softest`, else transparent | card background |
| `--pgp-share-border` | text colour at 15% | card border |
| `--pgp-share-radius` | 8px | card corners |
| `--pgp-share-dialog-bg` | `--color-interface-softest`, else `Canvas` | dialog background |
| `--pgp-share-dialog-color` | `--color-interface-stronger`, else `CanvasText` | dialog text |

Set `--pgp-share-dialog-bg` and `--pgp-share-dialog-color` together.

Hooks: `.pgp-share` (`.is-open` while an event's photos show), `__head`, `__title`, `__intro`,
`__empty`, `__events`, `__event`, `__event-media`, `__event-body`, `__event-name`,
`__event-meta`, `__gallery`, `__back`, `__status`, `__dialog`, `__dialog-title`,
`__dialog-event`, `__password`, `__error`, `__actions`, `__unlock` (`.is-busy`), `__cancel`.
The photo gallery is `.pgp-gallery` (photogallery.css, `--pgp-gallery-*` properties), so
theme rules already written for `{[ photogallery ]}` apply here too. Its grid and filmstrip
thumbnails keep each photo's shape (`.pgp-gallery--natural`: justified rows, height
`--pgp-gallery-row`, default 220px, 120px on phones; strip thumbnails all one height). Its layout switch has two options (`.pgp-gallery__views--two`), and the stage shows
`.pgp-gallery__stage-downloads` with Large and `--medium` buttons.

## Check when done

- The page lists only shared events, each with a cover.
- A wrong password says so; the right one opens the photos; reloading keeps them open.
- **← All events** goes back; the browser's Back button does too.
- Large and Medium download (Medium is hidden on photos 1920 px or smaller).
- Light and dark site themes: the dialog is readable.
