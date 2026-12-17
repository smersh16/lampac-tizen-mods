# Datavex / Kinogo-fun integration spike

Status: investigation only; no Kinogo-fun playback support is claimed yet.

## Existing MirageTs flow

The current `MirageController` is coupled to the Mirage API:
- `search()` resolves a title/ID through `init.apihost`;
- `iframe()` requests the configured `init.linkhost` page and parses `fileList`;
- `Video()` calls `goMovie()`;
- `goMovie()` starts Playwright, injects the configured player iframe, and caches media responses under `cache/mirage`;
- `Trans()` serves cached HLS/media files to Lampa.

The Playwright response handler recognizes media by URL suffix (`.m3u8`, `.ts`, `.mp4`, `.m4s`). It does not currently implement a general opaque-URL request mapper for CDN paths such as `/x-en-x/`. The current response cache uses the basename of the response URL, which is not sufficient to preserve arbitrary opaque URL relationships.

## Original Datavex embed observations

The inspected saved embed is `https://api.datavex.ws/embed/movie/95200`. Its HTML initializes VenomPlayer with DASH and HLS source URLs before calling `makePlayer()`. The page loads `cdn.js`, `player.js`, and `listen-player.js`.

The inspected `cdn.js` patches browser XHR/fetch behavior and transforms media request URLs through the `/x-en-x/` path. It can use a WebSocket fallback for media delivery. Therefore, a server-side copy of the script is not a suitable integration: it needs the page's browser runtime and embed-provided configuration.

The inspected `VenomPlayer.renew()` recreates the player with the supplied configuration; it was not found to fetch new signed sources. `listen-player.js` relays player events via `postMessage`; it was not found to implement source renewal.

The saved HTML is a static snapshot. It does not establish how the server generates or refreshes source URL parameters, nor does it prove that the current live endpoint still behaves the same way. The initial source-signing algorithm remains unknown.

## Kinogo-fun test page

Test page: https://kinogo-fun.tv/52014-romanovy-predannost-i-predatelstvo.html

The page path contains Kinogo-fun page ID `52014`. This is not established to be a Datavex embed ID.

The investigation has identified two player choices. Their observed delivery schemes must be treated separately until a shared origin or control flow is demonstrated.

### Player 1: DASH

User-provided network observations:
- `GET https://s.namy.ws/player?cat=script&hit=ok&sub=cdn&time=3&ref_id=87938` returned HTTP 200.
- A request to `cdnr.interkh.com/x-en-x/<opaque-path>` returned HTTP 200.
- The response body from the CDN request was a static MPEG-DASH MPD.

MPD facts:
- `type="static"`, profile `urn:mpeg:dash:profile:isoff-live:2011`;
- presentation duration `PT6941.359863S` (about 1 h 55 min 41.36 s);
- two BaseURL alternatives: hosts `cdnr.interkh.com` and `x-bc.interkh.com`;
- separate audio and video AdaptationSets;
- audio: WebM/Opus, 48 kHz, stereo;
- video: WebM/AV1, representations 864x360, 1272x530 and 1920x800;
- segment addressing uses SegmentTemplate and SegmentTimeline, with initialization and numbered media segments;
- signed/query parameters are present in the URLs.

Implications and limits:
- This is a separate audio/video DASH stream, not the fMP4 HLS format handled by the existing MirageTs path.
- Existing fMP4-to-TS remux support must not be assumed to support WebM/AV1/Opus.
- The two BaseURL values are alternatives in the MPD; independent availability/failover behavior has not been tested.
- HTTP 200 for the MPD does not establish token renewal, expiry behavior, Range support, seek behavior, or target-device codec compatibility.

### Player 2: HLS, WebSocket and events

User-provided network observations:
- WebSocket handshake to `aport-as.allarknow.online/ws/` returned HTTP 101 Switching Protocols.
- POST to `https://aport-as.allarknow.online/events` returned HTTP 200.
- OPTIONS requests to a tokenized `userplay.live` master-playlist path returned HTTP 204.
- GET requests to tokenized `userplay.live` master-playlist paths returned HTTP 200.

The WebSocket handshake proves protocol upgrade only. Without WebSocket frames, its purpose is unknown. The HTTP status of `/events` does not reveal the submitted event payload or response semantics. No evidence currently establishes that either endpoint issues or refreshes HLS tokens.

#### HLS Master Playlist observations

Three separate master-playlist responses were supplied. Each response contained one `#EXT-X-STREAM-INF` entry and one relative child playlist path, `index-f1-v1-a1.m3u8`.

Observed profiles:
| Resolution | BANDWIDTH | Frame rate | CODECS |
|---|---:|---:|---|
| 854x358 | 1,282,150 | 25 fps | H.264 `avc1.64001e`, AAC |
| 1280x536 | 3,101,467 | 25 fps | H.264 `avc1.64001f`, AAC |
| 1920x804 | 5,266,808 | 25 fps | H.264 `avc1.640028`, AAC |

These are separate observed master-playlist responses, each advertising one rendition. Do not model them as one master playlist containing all three variants. The child playlist URI is relative and must be resolved against the corresponding master-playlist URL, including its opaque path component.

The samples establish that multiple quality profiles were served. They do not establish the exact server-side mechanism that creates the corresponding signed URLs or how a player obtains a replacement token.

#### HLS Media Playlist observations

A supplied media-playlist fragment contained:
- `#EXT-X-PLAYLIST-TYPE:VOD`;
- `#EXT-X-VERSION:6`;
- `#EXT-X-TARGETDURATION:5`;
- `#EXT-X-MEDIA-SEQUENCE:1`;
- `#EXT-X-MAP` referencing an MP4 initialization segment;
- numbered `.m4s` media segments, with 4-second EXTINF values in the supplied fragment.

This establishes fMP4-based HLS VOD for the observed sample. The supplied fragment was partial; total segment count and total duration are unknown. No `EXT-X-KEY` appeared in the supplied fragment, which does not prove that all playlists or renditions are unencrypted.

#### Segment requests

User reported:
- GET of the initialization `.mp4` segment returned HTTP 200;
- GET of the first `.m4s` media segment returned HTTP 200;
- both responses came from the same observed CDN IP address.

Response headers and binary bodies were not supplied. Therefore, Content-Type, Content-Length, Accept-Ranges, actual MP4 box structure, and segment codec metadata remain unverified.

## What is established vs. unknown

Established from supplied network responses and playlist bodies:
- Player 1 produced a static DASH MPD with separate WebM/AV1 video and WebM/Opus audio.
- Player 2 produced HLS master-playlist samples with three observed H.264/AAC profiles.
- Player 2's supplied media-playlist fragment uses an MP4 init segment and `.m4s` media segments.
- Player 2's WebSocket handshake returned 101, its `/events` POST returned 200, and the reported playlist/init/media GET requests returned successful HTTP statuses.

Not established:
- whether Player 1 and Player 2 share a backend, embed, CDN authorization mechanism, or token service;
- which request initially obtains the `userplay.live` signed URL;
- whether `/events` or WebSocket frames participate in URL/token issuance or renewal;
- token lifetime, binding to cookies/IP/session, and renewal trigger;
- required Referer, Origin, cookies, or other CDN headers;
- Range and seek behavior;
- whether the observed CDN alternatives fail over;
- successful end-to-end playback through MirageTs and Lampa.

Do not infer the role of `/events` or `/ws/` from status codes alone. Do not equate the Player 1 Datavex `/x-en-x/` route with Player 2 `userplay.live` without evidence.

## Proposed implementation

1. Keep the existing Mirage API lookup and playback path unchanged.
2. Implement a separate Kinogo-fun playback path only after the control flow that issues the signed HLS URL is understood.
3. For the first playback prototype, prioritize Player 2 HLS; the supplied sample is closer to the current HLS/fMP4 delivery model than Player 1's DASH/WebM/AV1/Opus stream.
4. Build a manifest-aware local URL mapper. Preserve the association between each master playlist, media playlist, init segment and media segment. Resolve relative URIs against the exact upstream playlist URL; do not identify resources by basename alone.
5. Preserve only the required request headers/cookies/query authorization data in the live session. Never write signed URLs, cookies, session IDs, or token values to diagnostics or documentation.
6. Verify Range, redirects, seek, restart, token expiry and refresh before enabling the path for normal users.
7. Treat Player 1 DASH as a separate later scope. It requires a DASH-aware proxy for separate audio/video tracks and independent codec/remux validation.
8. Keep Datavex `/x-en-x/` and WebSocket fallback as a separate integration scope unless evidence demonstrates they are part of the selected Kinogo-fun Player 2 flow.

## First HLS prototype acceptance criteria

- The live Kinogo-fun page/player can be opened in its intended browser context.
- The source acquisition flow can be repeated to obtain a fresh signed HLS URL without manual token copying.
- The master and media playlists are served through MirageTs local routes with all relative URIs rewritten correctly.
- Init and media segments are proxied with required authorization context.
- Playback, seek and restart work in Lampa on the target device.
- Expired sources can be renewed through the actual upstream mechanism; stale signed URLs are not cached indefinitely.
- Diagnostics do not contain full signed URLs, cookies, session IDs or token values.

## Next investigation step

Continue from existing evidence; do not repeat the already completed quality-switching experiment or initial Initiator inspection.

The missing evidence is the content of the already observed control-channel requests:
- POST `/events`: request payload and response body;
- WebSocket `/ws/`: direction-tagged frames and close/reconnect behavior.

If these materials exist in the previously supplied HAR/export, inspect that artifact before asking for another capture. If they are not available, request only the missing payload/frame content with secrets redacted but parameter names and message ordering preserved.

## Known implementation blockers

- The current MirageTs `goMovie()` flow still follows the existing Mirage route and does not constitute a proven Kinogo-fun Player 2 integration.
- Existing suffix-based response capture and basename-based cache naming are not a general solution for opaque signed URL trees.
- The live source acquisition and refresh mechanism for Player 2 remains unknown.
- No successful Kinogo-fun end-to-end playback through MirageTs/Lampa has been demonstrated.

Do not treat this investigation document as evidence that Kinogo-fun playback is implemented.
