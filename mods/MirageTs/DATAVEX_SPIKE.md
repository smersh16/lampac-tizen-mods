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

Not established for the exact Kinogo-fun Player 2 session:
- whether its loaded JavaScript bundle is the same AllPlay client bundle inspected in `smersh16/br/source/app.9c1d61e2.js`;
- whether its exact API response has the same schema as `smersh16/br/source/sample_Response`;
- whether the observed `aport-as.allarknow.online` WebSocket is the same deployment of the protocol whose saved sample uses a different host;
- exact token binding to cookies/IP/session and the refresh trigger in the target session;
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


## Additional protocol evidence: saved userplay / AllPlay client artifacts

A separate set of artifacts in the public repository `smersh16/br` provides a useful protocol lead. These artifacts are not proven to originate from the exact Kinogo-fun page `52014`; keep them separate from the Datavex capture until the target page's Initiator/script URL is matched.

References:
- [`source/sample_Response`](https://github.com/smersh16/br/blob/main/source/sample_Response) — blob SHA `20e9eaa975b13a435ef0e3a89188ba37dbf18374`.
- [`source/app.9c1d61e2.js`](https://github.com/smersh16/br/blob/main/source/app.9c1d61e2.js) — blob SHA `e2bb580ed73d29ae2254d2152f97d7626a7f8b29`.
- [`source/eP_decoded.js`](https://github.com/smersh16/br/blob/main/source/eP_decoded.js) — blob SHA `07b270f702488fde737d0f35b1f05a1d716b8a9b`.

### Initial HLS source configuration

The saved JSON response has:
- `hlsSource`: 3 audio/translation entries; each has six quality keys (360, 480, 720, 1080, 1440, 2160);
- each quality value contains three alternative URLs, with the observed host families `userplay.live`, `play-revers.live`, and `reserve-stream.com`;
- `tracks`: eight caption tracks in the sample, served from `userplay.live`;
- `pnr`: a WebSocket endpoint;
- `pnk`: a long session parameter;
- `pnw`: numeric value 90;
- `pnc`: an array of 24 fallback values.

This structure is consistent with the previously supplied observation that different qualities are served as separate tokenized HLS master URLs. It suggests that the initial signed HLS URLs are delivered together in the player configuration/API response, while the player selects the requested audio/quality URL. It does not prove that this exact saved response belongs to Kinogo-fun page ID `52014`.

### WebSocket control channel and stream-token refresh

The inspected AllPlay client bundle contains a WebSocket client that constructs the connection URL in this form:

```text
<configured-ws-url>?sid=<session-value>&v=2.1&t=<current-timestamp>
```

This matches the query shape of the user-reported `/ws/` request (`sid`, `v=2.1`, `t`). The saved response's `pnr` host differs from the user-reported `aport-as.allarknow.online` host, so the exact host/deployment match is not yet established; the client accepts the WS URL dynamically from configuration rather than hardcoding one host.

The client handles incoming JSON messages only when:
- `type` is `config_update`;
- `edge_hash` is present.

It then:
- stores the new `edge_hash`;
- stores `playlist_hash` when supplied;
- updates its token-validity timer from `ttl` (the value is converted from seconds to milliseconds);
- notifies a waiting callback with the new edge hash.

The same code exposes `getStreamToken` and `waitStreamToken` callbacks to the HLS loader. The loader calls these callbacks while preparing HLS requests; the returned edge/playlist token or fallback value is used as request authorization data. When the token is missing or stale, the client waits for/re-establishes the WebSocket channel. An invalid-segment callback resets the token manager.

**Interpretation:** in this inspected client implementation, WebSocket is a control-plane channel for dynamic stream-token/edge configuration, not merely a heartbeat channel and not the media-byte transport. It refreshes auxiliary request authorization values; it does not itself replace the original `hlsSource` master-playlist URLs.

### Meaning of POST /events

The same bundle defines a relative `/events` endpoint and an event queue. Before flushing, it builds a payload containing:
- `token`, `domain`, `loadId`, `isTrailer`, `dropped`, `playerInitAt`;
- `clientSessionId`, `clientRequestId`, `env`;
- `events` — the buffered player-event records.

It sends this batch with `navigator.sendBeacon('/events', ...)` when available, otherwise with a same-origin `fetch` POST using `keepalive`. The queue records playback state and timing information.

**Interpretation:** for this inspected client, `POST /events` is analytics/telemetry delivery, not the source of new HLS URLs or the WebSocket token-refresh response. This is a strong explanation for the user-observed successful POST to `/events`, provided the target Kinogo-fun player uses the same client implementation. The exact association still needs to be verified.

### Separation from Datavex

The saved Kinogo page in `smersh16/br/mirage/...` contains an iframe to `api.datavex.ws/embed/movie/95200`; its top-level saved HTML does not contain `userplay.live`, `hlsSource`, or `pnr`. The separate `source/page.html` artifact is a different page with Lumex/Alloha/HDVB player choices. These files must not be merged into one proven playback chain.

### Security note

The public `smersh16/br/source/sample_Response` file contains full opaque signed media URLs and a long `pnk` session value. Those values were not copied into this document. Their current validity is unknown; treat them as credentials and replace the public sample with a redacted fixture if the repository is intended to remain public.

## Revised next investigation step

Do not repeat quality switching, master-playlist retrieval, or the initial segment tests.

The next proof needed is a direct association between the target Kinogo-fun Player 2 session and the inspected AllPlay bundle:
1. identify the script URL/filename shown as Initiator for the already observed `/ws/` request, or the already saved equivalent from HAR;
2. if it is the same bundle, the current evidence supports this model: API/config response supplies the opaque `hlsSource` URLs and WS parameters; WebSocket `config_update` supplies renewable `edge_hash`/`playlist_hash` values; `/events` sends telemetry;
3. if it is a different bundle, inspect that exact script and its response schema instead of assuming protocol identity.

No code change should be made until this association and the target session's required request headers are confirmed.


## 2026-12-17 — Проверка Origin/Referer для userplay Media Playlist

### Наблюдение

Пользователь выполнил GET Media Playlist с Windows через `curl.exe`, сохранив заголовки ответа в `headers.txt`, тело — в `playlist.txt`. В успешном запросе передавались:

- `Origin: https://aport-as.allarknow.online`
- `Referer: https://aport-as.allarknow.online/`

Фактический результат:

- `HTTP/1.1 200 OK`;
- `Content-Type: application/vnd.apple.mpegurl`;
- `Content-Length: 63262`;
- локальный размер `playlist.txt`: 63262 байта;
- `ETag: "-1-f71e"`;
- `Cache-Control: max-age=7200`;
- заголовок `X-VD` в успешном ответе отсутствует;
- ответ содержит `Access-Control-Allow-Origin: *` и разрешает GET/HEAD/OPTIONS.

До этого GET без явно заданных Origin/Referer вернул `403 Forbidden` с `X-VD: origin_mismatch`. После добавления обоих заголовков запрос вернул 200. Это подтверждает, что данный конкретный запрос проходит при такой паре заголовков, а диагностический отказ origin_mismatch исчезает.

### Границы вывода

- Поскольку Origin и Referer были добавлены одновременно, пока нельзя определить, какой из них необходим отдельно.
- Не проверено, нужны ли для Media Playlist заголовки `authorizations` (Bearer) и `accepts-controls`; успешный опыт не доказывает их необязательность во всех запросах/ресурсах.
- Не проверялась привязка opaque URL token к публичному IP клиента.
- HTTP 200 и совпадение длины файла подтверждают успешную загрузку именно этого Media Playlist, но не end-to-end воспроизведение и не работу MirageTs.
- `Access-Control-Allow-Origin: *` в ответе не опровергает серверную проверку Origin, проявившуюся через `X-VD: origin_mismatch`.

### Следующий эксперимент

На одном и том же ещё действительном URL выполнить два раздельных GET-запроса, меняя только один заголовок:
1. Referer без Origin;
2. Origin без Referer.

Записать HTTP status и `X-VD`. Для дальнейшего исследования использовать свежие URL; не сохранять и не публиковать полные подписанные URL, Bearer или значения `accepts-controls`. После изоляции роли заголовков отдельно спланировать проверку IP: тот же компьютер, тот же действительный URL и те же заголовки, но подтверждённо другой публичный исходящий IP. Если сменить IP невозможно, IP-binding остаётся непроверенным.


## 2026-12-17 — Проверка заголовков userplay для HLS playlist и media segment

### Media Playlist: изолированные Origin / Referer

По результатам отдельных GET-запросов на одном действительном URL:
- только `Origin: https://aport-as.allarknow.online` — `200 OK`;
- только `Referer: https://aport-as.allarknow.online/` — `403 Forbidden`, `X-VD: origin_mismatch`.

Для Master Playlist также наблюдалось: GET с Origin вернул `200 OK`, GET без Origin — `403` с `X-VD: origin_mismatch`.

**Вывод в пределах проверенных запросов:** Origin необходим для успешного GET Master Playlist и Media Playlist; один Referer не заменяет Origin. Это не доказывает, что Origin — единственное условие авторизации для всех типов ресурсов.

### Media segment (.m4s): успешный GET

Пользователь предоставил полный набор заголовков успешного GET первого media segment:
- метод GET, статус `200 OK`;
- `Content-Type: video/mp4`;
- `Content-Length: 3193956` байт;
- `Accept-Ranges: bytes`;
- CDN remote address: `103.73.34.231:443`;
- присутствовали Origin, Referer, `authorizations: Bearer …` и `accepts-controls`.

Значения секретных URL и заголовков в документацию не включены. В другом успешном захвате сегмента значения `accepts-controls` различались; это наблюдение само по себе не устанавливает алгоритм формирования или срок действия значения.

### CORS preflight

Для OPTIONS к media segment наблюдался `204 No Content`; запрос объявлял будущий GET с заголовками `accepts-controls,authorizations`. Ответ разрешал методы GET/HEAD/OPTIONS и перечислял эти заголовки в `Access-Control-Allow-Headers`.

OPTIONS 204 подтверждает прохождение CORS preflight, но не является загрузкой сегмента и не доказывает обязательность или необязательность значений авторизационных заголовков.

### Границы доказательств и следующий шаг

- Origin подтверждён как необходимый для проверенных GET Master Playlist и Media Playlist.
- Для успешного GET .m4s одновременно присутствовали Origin, Referer, Bearer и accepts-controls; необходимость каждого из трёх последних параметров для сегмента пока не изолирована.
- Нельзя заключить, что Bearer или accepts-controls необязательны, либо что они обязательны, без контролируемых сравнительных GET.
- Следующий эксперимент: на свежем действительном URL сегмента сохранить Origin неизменным и сравнить GET с обеими авторизационными headers, без обеих, только Bearer и только accepts-controls. Referer оставить неизменным в первой серии, чтобы не смешивать факторы; затем при необходимости проверить его отдельно.
- Не выполнять повторно уже успешный полный GET без изменения условий. Не сохранять значения токенов в Git.
- IP-binding остаётся вне текущего этапа; вопрос отложен.

Успешный GET сегмента не подтверждает воспроизведение через MirageTs/Lampa и не означает, что код интеграции уже реализован.


## 2026-12-17 — Контролируемая проверка заголовков userplay для init .mp4 и .m4s

### Init segment (.mp4)

На одном свежем URL init-сегмента выполнены шесть GET-запросов:

| Тест | Origin | Referer | authorizations | accepts-controls | Результат |
|---|---|---|---|---|---:|
| A | Да | Да | Да | Да | 200 |
| B | Да | Да | Нет | Да | 200 |
| C | Да | Да | Да | Нет | 200 |
| D | Да | Да | Нет | Нет | 200 |
| E | Да | Нет | Нет | Нет | 200 |
| F | Нет | Да | Нет | Нет | 403 |

Для F получен ответ HTTP 403 с X-VD: origin_mismatch.

**Вывод для проверенного init URL/сессии:** корректный Origin достаточен для успешного GET. Referer, authorizations и accepts-controls в этом эксперименте не требовались. Без Origin запрос отклонён с origin_mismatch, несмотря на присутствующий Referer.

### Сопоставление с ранее проверенными ресурсами

| Ресурс | Подтверждённое поведение в выполненных тестах |
|---|---|
| Master Playlist | Origin-only — 200; без Origin — 403 origin_mismatch |
| Media Playlist | Origin-only — 200; Referer-only — 403 origin_mismatch |
| Media segment (.m4s) | Origin + Referer — 200; каждый из них отдельно — 403; authorizations и accepts-controls не требовались в серии A/B/C/D при наличии Origin + Referer |
| Init segment (.mp4) | Origin-only — 200; Referer-only — 403 origin_mismatch; дополнительные auth-заголовки не требовались |

Для .m4s матрица четырёх вариантов с постоянными Origin и Referer дала HTTP 200 как с обоими дополнительными заголовками, так и без них, а также при наличии только одного из них.

### Ограничения

- Это результаты конкретных URL и сессий; универсальность для всех CDN, токенов, ресурсов и последующих сессий не доказана.
- Не проверялись Range/seek через MirageTs и end-to-end playback в Lampa.
- IP-binding остаётся вне текущего этапа по решению пользователя.
- Полные подписанные URL, значения Bearer и accepts-controls в документацию не включались.

**Следствие для проектирования:** не применять один универсальный набор Origin/Referer ко всем типам HLS-ресурсов без дополнительной проверки. Для исследованных запросов поведение init .mp4 отличается от .m4s.
