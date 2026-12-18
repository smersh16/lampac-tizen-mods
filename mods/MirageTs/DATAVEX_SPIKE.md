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


## 2026-12-17 — Разбор Datavex cdn.js и разграничение WebSocket-каналов

### Проверенные артефакты

- cdn.js из каталога mirage в smersh16/br: blob SHA 1543480509036f1525b7145440d2e78ce6805be2.
- Сохранённая HTML-страница 95200.html: blob SHA 1e0f80a7dae8d29efb2d2bdc991b6a3371c8f792.
- AllPlay bundle source/app.9c1d61e2.js: blob SHA e2bb580ed73d29ae2254d2152f97d7626a7f8b29.
- Фрагмент WS-клиента source/eP_decoded.js: blob SHA 07b270f702488fde737d0f35b1f05a1d716b8a9b.

### Datavex cdn.js: URL rewrite

Функция преобразования URL работает следующим образом:

1. Скрипт запоминает локальное время загрузки m = Date.now().
2. При наличии window.unixTime вычисляет смещение g = 1000 * unixTime - m.
3. Для исходного URL получает t = Date.now() + g, затем часовой bucket n = Math.round(t / 1000 / 60 / 60).
4. Формирует строку n + "/" + pathname + search.
5. Кодирует строку через btoa, затем заменяет символы Base64 по таблице подстановки стандартного Base64-алфавита на пользовательский алфавит из исходника.
6. Полученный путь помещается после /x-en-x/ на исходном origin.

Важное уточнение по декодированному исходнику: O — это self.btoa, а не Date.now. Date.now() вызывается отдельно. Следовательно, /x-en-x/ — кодирование пути/query с часовым компонентом и заменой алфавита; в просмотренной функции это не получение HLS-конфигурации и не механизм обновления AllPlay stream token. Нельзя называть его криптографической подписью: криптографическая стойкость этим кодом не установлена.

### Два WebSocket внутри Datavex cdn.js

Декодирование XOR-строк из cdn.js и сохранённой HTML-конфигурации дало:

- wss://stats.myangular.life/ws?cdn — канал статистики. Клиент отправляет JSON с project: "cdn" и полями событий (hit, status, time, url и др.). Это telemetry, не media transport.
- Значение R.ws по умолчанию: wss://ws.getzend.digital/px.
- В сохранённой странице 95200 задан cdn_cfg.ws; после декодирования effective fallback URL для этой страницы: wss://wsr.getzend.digital/px.

Media fallback использует отдельный WebSocket-клиент. Запрос отправляется JSON-объектом с полями url, range, req: "f". Ответ обрабатывается как бинарный пакет: первые два байта содержат код/длину ID, затем ID запроса и payload. Этот канал включается в ветке обработки неуспешного Fetch, при соблюдении условий кода. Наличие адреса в конфигурации не доказывает, что fallback фактически использовался в конкретной пользовательской сессии.

### Идентификация сохранённой страницы Datavex

В HTML 95200.html подтверждены consumerHost = "kinogo-fun.tv", consumerId = 87938, playerBase = "https://js.fprxnet.ws/npm/player-venom@0.3.8/dist/", загрузка cdn.js и player.js, а также cdn_cfg.ws. В этой HTML-странице не найдены hlsSource, pnr или userplay.live.

Это подтверждает, что сохранённая страница 95200 — ветка Datavex/Venom, а не сохранённая конфигурация AllPlay Player 2. Она не доказывает, что embed ID 92642 полностью идентичен 95200; общий consumerId сам по себе не устанавливает идентичность страниц или плеерных сессий.

### Разделение каналов по имеющимся наблюдениям

| WebSocket | Подтверждённое назначение | Статус |
|---|---|---|
| s.namy.ws/ws?ref_id=87938 | Venom Player statistics (по Initiator из пользовательского DevTools) | Наблюдался в пользовательской сессии |
| stats.myangular.life/ws?cdn | Datavex CDN telemetry | Наблюдался; назначение подтверждено кодом cdn.js |
| wsr.getzend.digital/px | Datavex media fallback в сохранённой HTML-конфигурации | Конфигурирован в HTML 95200; использование в текущей сессии не подтверждено |
| aport-as.allarknow.online/ws/?sid=...&v=2.1&t=... | Отдельный AllPlay control channel в изученном bundle | Ранее наблюдался пользователем; точная связь с целевой страницей 92642 пока не подтверждена |

### AllPlay bundle: уточнение источника конфигурации и роли WS

В source/app.9c1d61e2.js подтверждено:

- ответ backend-конфигурации передаётся в процедуру инициализации плеера; в объекте конфигурации используются hlsSource, pnr, pnk, pnw и pnc;
- для HLS loader в конфигурацию внедряются callbacks getStreamToken, waitStreamToken и onInvalidSegment;
- при подготовке запросов HLS loader получает значение через getStreamToken; если оно отсутствует, используется значение query.token. Для manifest отдельно может добавляться Authorizations: Bearer ...;
- WS-клиент подключается к URL, заданному конфигурацией (pnr), с параметрами sid, v=2.1, t=Date.now();
- входящее сообщение type: "config_update" с edge_hash обновляет edge token; при наличии обновляется playlist_hash, а ttl используется для расчёта срока актуальности;
- это control plane для динамических request-token/edge-параметров. Он не является каналом передачи media bytes.

Таким образом, для изученного AllPlay bundle подтверждается двухчастная модель: конфигурационный ответ предоставляет HLS source URL и параметры сессии; WebSocket обновляет вспомогательные значения авторизации HLS-запросов. Но endpoint/ответ именно целевой Kinogo-fun страницы 92642 ещё не сопоставлен с этим bundle.

### POST /events

В том же AllPlay bundle /events — очередь player telemetry. Состояние очереди включает token/domain/loadId, clientSessionId/clientRequestId, окружение и буфер событий playback. Это не источник hlsSource и не ответ token refresh в изученном коде. Переносить этот вывод на другой плеер можно только после подтверждения, что он использует тот же bundle.

### Следующий шаг

Не повторять уже проведённые проверки HLS quality, Origin/Referer и начальные запросы. Для закрытия главного пробела требуется только точная связь целевого Player 2 на embed 92642 с AllPlay bundle: script URL/filename в Initiator уже наблюдавшегося /ws/ либо соответствующая запись HAR. Если это тот же bundle, далее исследовать фактический конфигурационный response и направление/содержимое WS frames с редактированием секретных значений. Если bundle другой — анализировать именно его.

### Ограничения и безопасность

- Все URL-токены, Bearer, session ID и accepts-controls временные; секретные значения не сохранены.
- Не доказано фактическое использование Datavex media fallback в пользовательской сессии.
- Не доказано, что embed 92642 использует AllPlay bundle из smersh16/br.
- Код MirageTs не менялся; сборка, Range/seek и end-to-end playback не проверялись.


## 2026-12-17 — Точная семантика заголовков в AllPlay loadManifest

Повторно разобран участок loadManifest в source/app.9c1d61e2.js (blob SHA e2bb580ed73d29ae2254d2152f97d7626a7f8b29). Декодированы имена свойств и строковые константы, используемые в вызовах локального декодера.

В этом конкретном методе клиент выполняет отдельный fetch с параметрами:

- method: HEAD;
- credentials: same-origin;
- redirect: follow;
- mode: cors.

Перед запросом собираются заголовки:

- Accepts-Controls получает результат вызова reloadManifestQuery.getStreamToken(false); если callback не возвращает значение, используется reloadManifestQuery.query.
- Authorizations получает значение Bearer + reloadManifestQuery.guard, если guard задан.

Таким образом, в изученном AllPlay bundle подтверждено конкретное назначение двух нестандартных заголовков в HEAD-проверке manifest URL: Accepts-Controls связан с результатом getStreamToken(false)/fallback query, а Authorizations — с guard в Bearer-формате.

**Граница вывода:** это код именно метода loadManifest и именно HEAD-запроса. Нельзя автоматически переносить этот набор заголовков на каждый GET master/media playlist, init-сегмент или .m4s. Пользовательские A/B GET-тесты остаются действительными для проверенных URL: на проверенных .m4s и init .mp4 эти заголовки не были обязательны при наличии соответствующего Origin/Referer.

В том же участке при неуспешном ответе HEAD метод возвращает ошибку/URL для fallback-логики; это отдельный probe, не доказательство того, что тело HLS-манифеста загружается этим HEAD.

### Что ещё не установлено

- Не найден HAR или сохранённый Initiator целевой страницы 92642 в доступных артефактах smersh16/br.
- В сохранённой HTML 95200 используется Datavex/Venom; она не связывает этот AllPlay bundle с целевым Player 2.
- Найденные в string table AllPlay строки с backend-подобными путями/доменом не привязаны к callsite, поэтому endpoint получения sample_Response не назначается по догадке.


## 2026-12-17 — AllPlay: источник списка переводов и сопоставление ID файлов

### Источник данных

Пользователь предоставил HTML целевой страницы Player. В inline JavaScript обнаружены:
- `userParam` — параметры запуска плеера; временные значения token, refToken, loadId и movie token в документацию не переносятся.
- `movie` — тип и внутренний идентификатор контента.
- `fileList` — структура доступных файлов/вариантов перевода для сериала.
- `translationList` — список ID переводов.
- DOM selector `data-select="translationType1"` — UI выбора перевода; элементы имеют `data-id` вида `t85`, `t241`.

### Подтверждённое соответствие для активной серии

В предоставленном HTML в `fileList.active` указано:
- тип: `serial`;
- сезон: 6;
- серия: 4;
- активный файл ID `1883410`;
- перевод `HDrezka Studio`;
- `id_translation = 85`.

В видимой части `fileList.all["6"]["4"]` указаны:
| UI key | file ID | translation | id_translation | quality |
|---|---:|---|---:|---|
| `t85` | 1883410 | HDrezka Studio | 85 | WEB-DL |
| `t241` | 1882585 | LE-Production | 241 | WEBRip |

В HTML также виден массив `translationList = [85,241,34,96,30,93,233,79,154,3]`. Это список ID переводов, а не список file ID.

Ранее пользовательские сетевые наблюдения показали POST на `/bnsi/movies/1883410` и `/bnsi/movies/1882585`. Эти ID совпадают с `fileList.all["6"]["4"]` для HDrezka Studio и LE-Production соответственно. Это прямое согласование предоставленного HTML с наблюдавшимися API URL.

### Разделение идентификаторов

Не смешивать следующие сущности:
- `fileList.*.id` — ID файла/варианта перевода, используемый как ID в пути `/bnsi/movies/{id}`;
- `id_translation` — ID перевода; UI key формируется как `t{id_translation}`;
- `hlsSource[].audioId` — отдельное поле внутри ответа AllPlay HLS-конфигурации. В двух ранее исследованных Response оно было равно `"1"`, хотя labels и default-state отличались. Равенство `audioId` не связывает его с file ID или id_translation.

В двух Response, ранее предоставленных для разных API ID:
- для одного ответа `hlsSource[0].label` был `(Undetermined) 1`, `audioId = "1"`;
- для другого `label` был `(Russian) Русский`, `audioId = "1"`, `default = true`.
Это показывает различия в аудиометаданных ответов, но само по себе не доказывает, что API ID обозначает отдельную аудиодорожку. В контексте HTML эти два API ID соответствуют разным переводам одного эпизода. Поэтому предыдущую гипотезу о том, что ID в URL — ID аудиодорожки, считать неподтверждённой; более сильное подтверждение из HTML указывает на ID файла выбранного перевода.

### Предварительная цепочка, подтверждённая материалами

1. HTML предоставляет `fileList` с сезонами, сериями и вариантами перевода.
2. Выбор элемента перевода в UI опирается на ключ `t{id_translation}`.
3. Для выбранного варианта в `fileList` доступен соответствующий `id`.
4. Сетевые наблюдения показывают POST `/bnsi/movies/{id}`; для двух вариантов ID совпали с `fileList`.
5. Ответ API содержит AllPlay-конфигурацию, включая `hlsSource`.

Обработчик UI и точный callsite формирования POST в `app.9c1d61e2.js` ещё не исследованы. Поэтому шаги 2–4 согласуются с HTML и сетью, но точная последовательность JS-вызовов остаётся предметом следующей проверки.

### Ограничения и безопасность

- HTML в сообщении был частично сокращён многоточием внутри большого JSON `fileList`; фиксируются только видимые записи и значения.
- Сессионные token/refToken/loadId, URL с токенами, рекламные параметры и прочие секретные значения не сохраняются.
- Код MirageTs не менялся; сборка, тесты, Range/seek и playback через MirageTs не выполнялись.
- Следующий шаг: статически исследовать `app.9c1d61e2.js` — обработчик `translationType1`, чтение `fileList`, выбор `fileList.all[season][episode][t{id_translation}].id` и вызов POST `/bnsi/movies/{id}`. Не делать вывод о связи с аудиодорожками до проверки callsite.


## 2026-12-17 — Статический разбор AllPlay translation handler и POST config flow

### Проверенный исходник

- Репозиторий с артефактом: smersh16/br.
- Файл: source/app.9c1d61e2.js.
- Blob SHA: e2bb580ed73d29ae2254d2152f97d7626a7f8b29.
- Анализ выполнен статически: изолированно восстановлена строковая таблица обфусцированного bundle; весь webpack/player bundle не запускался.

### Обработчик выбора перевода

В объекте обработчиков выбора присутствует translationType1:
- принимает выбранный ключ r1 (UI key вида t85);
- записывает его в bV.translation;
- получает запись из fileList.all[bV.season][bV.episode][bV.translation];
- сохраняет её в b8 (если не выполняется специальное состояние переключения);
- вызывает bJ(r2.id).

Это прямо подтверждает цепочку: UI translation key → запись fileList для выбранных сезона/серии → поле id записи → запрос конфигурации через bJ.

Соседние обработчики согласуются с этой моделью:
- episodeType1 обновляет выбранную серию и вызывает bH(fileList.all[season][episode]);
- bH перебирает варианты перевода, строит элементы меню по id_translation, выбирает активную запись и вызывает bJ(entry.id);
- seasonType1 обновляет сезон и перестраивает список серий;
- для режима фильма имеется отдельный обработчик translationMovie, который выбирает запись из fileList.all и также вызывает bJ(entry.id).

Для HTML, ранее предоставленного пользователем:
- t85 → HDrezka Studio → id=1883410;
- t241 → LE-Production → id=1882585.

### Точная схема запроса в bJ/bF

Функция bJ передаёт аргументы в асинхронную реализацию bF. В ней декодированы следующие операции:
- URL строится как /bnsi + путь типа контента + ID;
- для fileList.type === "trailer" используется /trailers/;
- для остальных типов используется /movies/;
- метод запроса — POST;
- вызов выполняется через внутренний ajax;
- заголовок Borth формируется отдельно и содержит сессионно-зависимую часть; значение заголовка в документацию не переносится.

Поля тела:
| Поле | Источник / условие |
|---|---|
| token | userParam.token |
| av1 | config.av1 |
| autoplay | userParam.autoplay, далее может корректироваться веткой вызова |
| _ref | добавляется, если задан userParam.refToken |
| lid | добавляется, если задан userParam.loadId |
| audio | добавляется только при truthy втором аргументе bJ; значение берётся из userParam.audio |
| subtitle | добавляется только при truthy втором аргументе bJ; значение берётся из userParam.subtitle |

Таким образом, отсутствие audio/subtitle в Payload обычного вызова bJ(id) соответствует исходнику. Пустые audio= и subtitle= появляются в другой ветке, когда эти параметры явно добавляются из userParam.

### Почему Payload может отличаться: повторная загрузка конфигурации

В коде есть таймерная ветка повторного вызова:
- после успешного ответа значение rb.time сохраняется в b9;
- при достижении этого времени и выполнении условий счётчика вызывается bJ(b8.id, true, true);
- второй аргумент становится truthy, поэтому в POST добавляются audio и subtitle;
- третий аргумент включает отдельную ветку обновления autoplay/инициализации.

Это согласуется с наблюдаемыми Payload, в которых при одном и том же типе API запроса дополнительные пустые поля присутствуют не всегда. Это не доказывает, что каждый такой запрос был вызван именно таймером; для конкретного сетевого события необходим Initiator/call stack.

### Разделение выбора перевода и аудиодорожки

В bundle обнаружен отдельный код меню аудио:
- setAudioMenu строит меню из options.audio / списка аудио плеера;
- обработчик player.on("audiochange", ...) извлекает метаданные выбранной аудиодорожки и передаёт их в eL;
- в этом обработчике нет вызова bJ и нет прямого формирования POST /bnsi/movies/{id}.

Следовательно, в изученном bundle:
- выбор перевода/файла через translationType1 прямо вызывает получение новой backend-конфигурации;
- изменение аудиодорожки обрабатывается отдельным механизмом плеера;
- прямой причинной связи audiochange → POST /bnsi/movies/{id} в исследованном коде не найдено.

Если POST был замечен одновременно с пользовательским действием «смена аудио», нужно сопоставить конкретный запрос с Initiator/call stack: это мог быть выбор варианта перевода, таймерное обновление конфигурации или другая ветка. Одного временного совпадения недостаточно.

### Обработка ответа

В успешной ветке bF:
- проверяется наличие pnr и pnk;
- создаётся/подключается control WebSocket по конфигурации ответа;
- в объект конфигурации передаются query, guard, callbacks getStreamToken, waitStreamToken, onInvalidSegment;
- выбранная запись сохраняется как fileList.active = b8;
- полученный объект передаётся в инициализацию плеера.

Это связывает выбор fileList entry с backend JSON response и последующей инициализацией HLS/WS в данном bundle.

### Вывод и оставшиеся проверки

Подтверждено исходником: handler translationType1 выбирает запись fileList и вызывает POST-config loader с её id; обычный путь запроса и условия включения дополнительных полей Payload декодированы.

Не установлено: точный Initiator конкретного пользовательского запроса, который был замечен во время переключения аудио; не доказано, что именно этот сетевой запрос был вызван таймером или translation selector.

Следующий шаг: если нужно окончательно объяснить тот конкретный запрос при смене аудио, сопоставить его Request call stack/Initiator с обработчиком translationType1, таймерной веткой или аудио UI. Не менять MirageTs до этой проверки и до отдельного согласования интеграции.

### Безопасность и границы

- Временные token/refToken/loadId, Borth, подписанные HLS URL и WS session values не сохранены.
- Код MirageTs не изменялся.
- Сборка, тесты, Range/seek и playback через MirageTs не запускались.


## Дополнение — audiochange, eL и WebSocket state sync (2026-12-18)

Источник: приватный исследовательский репозиторий [smersh16/br](https://github.com/smersh16/br), файл [source/app.9c1d61e2.js](https://github.com/smersh16/br/blob/main/source/app.9c1d61e2.js). На момент проверки ветка `main` репозитория `br` указывала на commit `e51170441c50113be439605aee31547fd153905b`; blob исследуемого JS — `e2bb580ed73d29ae2254d2152f97d7626a7f8b29`.

**ВЫПОЛНЕНО И ПРОВЕРЕНО — статический анализ обработчиков аудио и WebSocket:**
- `player.on("audiochange", ...)` получает текущий audio track/источник плеера, ищет соответствующую запись в `player._wsHlsSource` и при наличии нужных полей вызывает `eL(currentQuality, source.audioId)`.
- `player.on("qualitychange", ...)` использует аналогичную схему и также вызывает `eL(currentQuality, source.audioId)`. Значит, механизм синхронизации вызывается как при смене качества, так и при смене аудио.
- `eL(quality, audioId)` преобразует оба аргумента в строки и сохраняет их в общем состоянии `jp` и `jT`. При изменении пары сбрасывается часть состояния ожидания/повторного подключения.
- При активном WebSocket-соединении `eL` передаёт управление в `eb(...)`; при необходимости использует ожидание/переинициализацию соединения. `eb` формирует JSON-сообщение с полями `type`, `current_time`, `resolution`, `track_id`, `speed`, `subtitle`, `ts` и отправляет его через `WebSocket.send()`, когда сокет открыт.
- Таким образом, смена аудиодорожки синхронизирует выбранные quality/audioId с WS control channel. Это отдельная цепочка от POST конфигурации фильма.

**Сопоставление двух сетевых путей:**
- Переключение перевода/файла: `translationType1 → fileList.all[season][episode][translationKey] → bJ(entry.id) → POST /bnsi/movies/{id}`.
- Смена аудио: `player audiochange → поиск записи в _wsHlsSource → eL(quality, audioId) → eb(...) → WebSocket.send(JSON)`.
- Прямого вызова `bJ` или POST `/bnsi/movies/{id}` из обработчика `audiochange` в исследованном коде не обнаружено.
- Ранее предоставленный Call Stack конкретного POST содержит `translationType1 → bJ`; это подтверждает путь вызова именно того запроса, но само по себе не устанавливает, почему обработчик выбора перевода был запущен одновременно с наблюдавшейся сменой аудио.

**Границы вывода:**
- Подтверждена клиентская отправка состояния аудио/качества через WebSocket. Значение каждого конкретного обфусцированного event type и серверная обработка сообщения отдельно не исследовались.
- Нельзя утверждать, что сервер после WS-сообщения обязательно возвращает новую конфигурацию или меняет HLS URL.
- Статический анализ исходника; runtime трассировка конкретной пользовательской операции и сопоставление WS frame с ней не выполнялись.

**Код MirageTs:** не изменялся. Сборка, тесты и playback не запускались.
**Безопасность:** временные session IDs, токены, opaque URLs и значения параметров не сохранялись.


## Дополнение — входящие AllPlay WebSocket-сообщения и callback config_update (2026-12-18)

Источники в `smersh16/br` на проверенном HEAD `e51170441c50113be439605aee31547fd153905b`:
- `source/app.9c1d61e2.js`, blob `e2bb580ed73d29ae2254d2152f97d7626a7f8b29`.
- `source/eP_decoded.js`, blob `07b270f702488fde737d0f35b1f05a1d716b8a9b`.

**ВЫПОЛНЕНО И ПРОВЕРЕНО — статический анализ входящего WS flow:**
- В `eP` установлен единственный обработчик `onmessage` данного control WebSocket. Он парсит JSON и обрабатывает сообщение только при `type === "config_update"` и наличии `edge_hash`.
- Обработчик обновляет `edge_hash`, при наличии — `playlist_hash`, учитывает `ttl`, обновляет счётчики/таймеры состояния и вызывает callback `jX(jq)`, если callback ожидает новое значение.
- `jX` назначается внутри ожидания в `eL(quality, audioId)`: callback снимает таймер ожидания и разрешает Promise значением обновлённого edge hash. Это механизм ожидания WS config/token state, а не вызов обработчика выбора перевода.
- В теле WS `onmessage` не обнаружено вызовов `translationType1`, `bJ`, изменения селектора перевода или диспетчеризации DOM-событий.
- Отдельно проверен UI dispatcher селекторов: обработчик клика по элементу выпадающего списка выбирает функцию из map по типу селектора и вызывает её с выбранным значением. В map присутствует `translationType1`; этот маршрут способен вызвать `bJ(entry.id)` при выборе соответствующего пункта интерфейса.

**Вывод:** входящий `config_update` не является подтверждённым источником запуска `translationType1` или POST `/bnsi/movies/{id}`. Он обновляет состояние WS-конфигурации и разрешает ожидающий Promise в цепочке `eL`. Обнаружен отдельный UI click-dispatch маршрут к `translationType1`, но он не доказывает, что именно этот маршрут был причиной ранее наблюдавшегося POST. Другие callers `bJ` также существуют; конкретный Initiator запроса остаётся неатрибутированным.

**Границы:** статический анализ исходников; runtime-трассировка конкретной операции и сопоставление WS frames с POST не выполнялись. Серверная обработка `config_update` не исследована.

**Код MirageTs:** не изменялся. Сборка и тесты не запускались. Временные токены, session IDs и opaque значения не сохранялись.


## Дополнение — повторная проверка цепочки audiochange и всех найденных POST-config callers (2026-12-18)

Источник: smersh16/br/source/app.9c1d61e2.js, branch HEAD e51170441c50113be439605aee31547fd153905b, blob e2bb580ed73d29ae2254d2152f97d7626a7f8b29.

**ВЫПОЛНЕНО И ПРОВЕРЕНО — статическая трассировка control flow:**
- В eL(quality, audioId) при изменении пары обновляются jp/jT, сбрасывается ожидание и при открытом WS создаётся Promise ожидания ответа; устанавливается callback jX, затем вызывается eb(...) для отправки state message. В ветках ожидания используются WS reconnect/wait helpers; прямого вызова bJ из eL нет.
- WS reconnect helper ey() закрывает/сбрасывает текущее соединение, очищает таймеры и состояние, вызывает очистку и повторную инициализацию control channel. В его теле нет вызова bJ или HTTP POST config loader.
- Callback onInvalidSegment вызывает ey(); это WS lifecycle/reconnect path, а не прямой вызов POST /bnsi/movies/{id}.
- В HLS/player event handlers audiochange и qualitychange вызывается eL; обработчики seeked, playing, pause, hlsterminated и invalid-segment управляют WS telemetry/state/reconnect. В проверенном участке этих обработчиков прямого вызова bJ не обнаружено.

**Другие обнаруженные источники вызова bJ (не WebSocket audiochange path):**
- Обработчики выбора серии/эпизода обновляют выбранную запись fileList и вызывают bJ(entry.id).
- UI handler map содержит translationMovieType, translationMovie, translationType1, episodeType2; соответствующие ветки вызывают bJ для выбранной записи.
- Одноразовый обработчик события #player вызывает bJ(fileList.active.id, true) для загрузки/инициализации конфигурации.
- Есть отдельная периодическая ветка: после ответа bJ значение rb.time сохраняется в b9; interval сравнивает b9 с Date.now(), проверяет отсутствие активного запроса bM и лимит счётчика bP, затем вызывает bJ(fileList.active.id, false, false). После успешного ответа счётчик сбрасывается и время берётся из нового ответа. Код использует rb.time как временную границу следующего обновления; точное серверное значение/семантика поля не установлены.

**Уточнённый вывод:** исследованная цепочка audiochange → eL → eb/WebSocket, включая ожидание ответа и reconnect helper ey, не содержит перехода к bJ. Существует независимый таймерный вызов bJ, который может по времени совпасть с переключением аудио; это возможное объяснение наблюдаемого совпадения, но для конкретного POST оно не доказано. Также остаются UI selection и другие lifecycle callers.

**Не установлено:** какой именно caller инициировал ранее замеченный POST в конкретной сессии. Для окончательной атрибуции требуется runtime Initiator/Call Stack именно этого запроса с временной привязкой к действиям; статический анализ не может восстановить фактическую последовательность событий.

**Код MirageTs:** не изменялся. Сборка, тесты и playback не запускались. Секреты и временные session values не сохранялись.


## 2026-12-18 — Сверка текущего MirageTs с AllPlay Player 2

**Проверенные версии:**
- Основной репозиторий: `smersh16/lampac-tizen-mods`, ветка `test/kinogo-fun-datavex`, исходный HEAD аудита `f5b3df44faab209a45a5b7a50d25da90d05154c4`.
- `mods/MirageTs/Controller.cs`: blob `dd9f62d574c2de3dff743f12627cbc964d3d3308`.
- Исследовательский репозиторий: `smersh16/br`, ветка `main`, HEAD `b22ceb53a8553feb71b0dc04079e6aeeddc4452`.
- `mirage/app.56333d54.js`: blob `f865ec626c855eeaf238e1ca28ffad8ac129602e`, 802026 символов. Имя bundle совпадает с файлом из ранее предоставленного Call Stack.

**Подтверждено в текущем AllPlay bundle:**
- Присутствуют `hlsSource`, `pnr`, `getStreamToken`, `waitStreamToken`, обработка `config_update), события `audiochange`/`qualitychange), POST `/bnsi/movies/{id}` и функция отправки `/stat`.
- `/stat` вызывается функцией `gm` как отдельная статистическая отправка; источник HLS-конфигурации и обновления stream token в этой функции не формируется.
- Обновление edge/playlist token выполняется через WebSocket control flow внутри страницы плеера. При сохранении живой Playwright-страницы MirageTs может использовать этот механизм браузера; отдельная реализация WS в MirageTs пока не обоснована.
- Существующий Playwright route в MirageTs уже переписывает ID в POST URL `/movies/{id}`, сохраняя POST body, и пропускает остальную сетевую работу плеера; `/stat` намеренно abort-ится.

**Подтверждённые ограничения текущего MirageTs:**
- В `goMovie` первый media response определяется только по наличию `.ts` или `.m4s` в URL.
- В response handler сохраняются только GET URL, содержащие `.m3u8`, `.ts`, `.mp4` или `.m4s`; Content-Type не используется для классификации ресурсов.
- Имя файла в кеше формируется через `Path.GetFileName(new Uri(e.Url).AbsolutePath)`. Полный host/path/query не участвует в ключе кеша.
- Поэтому разные подписанные URL с одинаковым basename могут перезаписывать один файл. Это особенно важно для AllPlay: в сохранённом `source/sample_Response` URL вариантов HLS имеют длинный уникальный путь, но общий basename `master.m3u8`; в каждой из трёх дорожек есть шесть качеств и по три альтернативных URL на качество. Этот sample — отдельный артефакт; принадлежность его токенов конкретной живой сессии не предполагается.
- `Trans`/`TsTrans` принимают только basename с расширением и не имеют отображения «полный upstream URL → локальный resource ID».
- `RewritePlaylist` сводит URI к basename, обрабатывает `EXT-X-MAP) и переименование `.m4s` → `.ts`, но не сохраняет идентичность разных upstream URL.
- В сохранённом фрагменте HLS наблюдались один child playlist `index-f1-v1-a1.m3u8`, init MP4 и нумерованные `.m4s` segments. Эти суффиксы текущий capture распознаёт. Для URL без расширения capture не сработает; тип конкретного ранее наблюдавшегося opaque URL без его Content-Type здесь не приписывается.

**Практический вывод:**
Основной подтверждённый структурный дефект — basename-based cache вместо URL-identity mapping. Он создаёт риск коллизий между разными подписанными ресурсами и не позволяет надёжно проксировать media endpoints без расширения. Простое добавление новых суффиксов проблему идентичности URL не решит.

**Предлагаемое направление исправления (код не изменён):**
1. Ввести in-memory mapping полного upstream URI (включая query) к непрозрачному локальному resource ID; секретные URI не писать в логи и документацию.
2. Классифицировать media responses по Content-Type с fallback на расширение.
3. Переписывать URI в HLS playlist в локальные resource IDs с разрешением relative URI относительно URL playlist; учитывать URI-атрибуты HLS tags, включая `EXT-X-MAP`.
4. Сохранить текущий Playwright browser context как владельца upstream cookies, Origin/Referer и AllPlay WebSocket token refresh.
5. Отдельно проверить lazy segment capture/seek, Range и end-to-end playback. Не считать поддержку этих сценариев подтверждённой до runtime-тестов.

**Границы:**
- В этом этапе исходный код MirageTs не менялся.
- Сборка текущего HEAD проверена GitHub Actions run `50226206965` (#118): `success`.
- End-to-end playback, seek, смена качества/аудио через MirageTs и обработка URL без расширения не проверялись.
- Архитектурное изменение cache/resource mapping требует отдельного согласования до внесения кода.


## 2026-12-18 — Реализация URL identity mapping в отдельной ветке

**Ветка:** fix/miragets-resource-mapping, создана от test/kinogo-fun-datavex на HEAD d2bb1ae03030f3417e43923f6ea740c202dccf0d. Основная ветка не изменялась.

**Изменения кода:**
- Добавлен mods/MirageTs/ResourceCache.cs: in-memory map полного абсолютного upstream URI (с query string, без fragment) к SHA-256 resource ID; тело ресурса хранится в cache/mirage/{id}.bin. Исходные URI и query не включаются в локальный URL и диагностические сообщения.
- goMovie захватывает HLS и media responses по Content-Type с fallback на расширение URL.
- Для opaque URL без расширения добавлено распознавание HLS (#EXTM3U), MPEG-TS sync byte и ISO-BMFF box signatures; для opaque fragmented MP4 учитывается MIME video/mp4.
- Первый manifest возвращается через локальный resource ID; больше нет фиксированного master.m3u8.
- Trans и TsTrans принимают resource ID, а не basename.
- HLS URI в строках плейлиста и URI-атрибутах тегов разрешаются относительно URL исходного playlist и переписываются на локальные resource endpoints.
- Сохранена прежняя логика TS remux для поддерживаемого fMP4; encrypted/byterange fMP4 не отправляется в remux path и остаётся на byte-preserving endpoint.
- Playwright route, POST /movies/{id}, browser context и AllPlay WebSocket не переписывались.

**Проверки:**
- GitHub Actions #132, commit 806b0edd679a3669f552f46bd2b59cf3243cbd20: success (сборка всех модулей).
- После #132 внесены небольшие уточнения sniffing для opaque fragmented MP4 и порядка регистрации root manifest; их итоговая CI-проверка на момент этой записи ещё выполняется.
- Ранее CI выявлял две ошибки в промежуточных commits: отсутствующий #endregion и удалённый при замене helper HeightOf. Обе исправлены; успешный #132 включает обе правки.
- Проверен баланс #region/#endregion в актуальном Controller.cs: открытых/лишних директив нет.

**Не проверено:**
- End-to-end playback на реальном Tizen.
- Перемотка/lazy segment capture после паузы Playwright.
- Реальные ответы opaque URL в пользовательской сессии и соответствие их MIME sniffing.
- HTTP 206 / Content-Range и HLS BYTERANGE: кеширование частичных upstream response не реализовано как сборка полного ресурса; не считать Range полностью поддержанным.
- Переключение качества/аудио через локальные resource endpoints.

**Статус:** ВЫПОЛНЕНО, НО НЕ ПОЛНОСТЬЮ ПРОВЕРЕНО — реализация resource mapping внесена в отдельную ветку; базовая CI-сборка прошла на 806b0edd, итоговая CI для последующих уточнений ожидает завершения. Runtime playback validation не выполнена.

**Следующий шаг:** получить результат CI для актуального HEAD, затем runtime-тест на целевом Tizen: запуск, загрузка master/child playlists, последовательные сегменты, seek, audio/quality switch; отдельно проверить Range/byterange перед заявлением полной поддержки.
