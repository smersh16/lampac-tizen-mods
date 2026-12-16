# Datavex / Kinogo-fun integration spike

Status: investigation only; no playback support is claimed yet.

## Existing MirageTs flow

The current `MirageController` is coupled to the Mirage API:
- `search()` resolves a title/ID through `init.apihost`;
- `iframe()` requests the configured `init.linkhost` page and parses `fileList`;
- `Video()` calls `goMovie()`;
- `goMovie()` starts Playwright, injects the configured player iframe, and caches media responses under `cache/mirage`;
- `Trans()` serves cached HLS/media files to Lampa.

The Playwright response handler currently recognizes media by URL suffix (`.m3u8`, `.ts`, `.mp4`, `.m4s`). It does not recognize `.mpd`.

## Datavex observations from the saved Kinogo-fun embed

The inspected embed is `https://api.datavex.ws/embed/movie/95200`. Its HTML initializes VenomPlayer with DASH and HLS source URLs before calling `makePlayer()`. The page loads `cdn.js`, `player.js`, and `listen-player.js`.

The inspected `cdn.js` patches browser XHR/fetch behavior and transforms media request URLs through the `/x-en-x/` path. It can use a WebSocket fallback for media delivery. Therefore, a server-side copy of the script is not a suitable integration: it needs the page's browser runtime and embed-provided configuration.

The saved HTML is a static snapshot. It does not establish how the server generates or refreshes the source URL parameters, nor does it prove that the current live endpoint still behaves the same way.

## Proposed implementation

1. Add a separate Datavex playback path; do not alter the existing Mirage API lookup and playback path.
2. Open the Datavex embed itself in Playwright so the embed's own scripts execute in their intended browser context.
3. Prefer its HLS source initially. DASH support is out of scope for the first playback prototype because the current MirageTs delivery path is HLS-oriented.
4. Replace suffix-only response detection with a request/response mapping that can handle opaque `/x-en-x/` URLs. Preserve the association between each manifest URI and its media segments; do not rely on `Path.GetFileName()` for opaque URLs.
5. Verify Range handling, query/auth parameters, redirects, WebSocket fallback, seek, and expiry before enabling this path for normal users.
6. Keep all diagnostics free of full signed media URLs and token values.

## First prototype acceptance criteria

- A live Datavex embed loads in Playwright without relying on the old Mirage `linkhost` iframe.
- The browser executes the embed's own `cdn.js` and obtains an HLS manifest.
- The manifest and every referenced segment can be served through MirageTs local routes.
- Playback, seek, and restart work in Lampa.
- Failure to resolve or refresh a source returns a controlled error; no stale signed URL is cached indefinitely.

## Known blockers / unverified items

- Live Datavex endpoint behavior has not been independently verified in this environment.
- The saved HTML does not reveal the server-side source-signing algorithm.
- The actual WebSocket fallback handshake and Range behavior have not been tested.
- No live HAR or successful end-to-end playback trace is available yet.

Do not treat this spike document as evidence that Datavex playback is implemented.
