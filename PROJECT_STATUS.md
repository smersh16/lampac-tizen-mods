# PROJECT_STATUS

Дата обновления: 2026-12-17

## Проект

Репозиторий: https://github.com/smersh16/lampac-tizen-mods  
Рабочая ветка: `test/kinogo-fun-datavex`  
Область текущей работы: исследование совместимости `MirageTs` со схемами плееров Kinogo-fun.

## Текущий статус

**В ПРОЦЕССЕ — исследование протокола.**  
**ВЫПОЛНЕНО И ПРОВЕРЕНО — документирование предоставленных сетевых наблюдений в репозитории.**  
**НЕ ВЫПОЛНЕНО — интеграция Kinogo-fun playback в MirageTs.**

## Подтверждённое состояние кода

По просмотренному состоянию `mods/MirageTs/Controller.cs`:
- существующий `goMovie()` остаётся привязан к текущему Mirage playback flow;
- имеется диагностический Datavex probe, который открывает embed и собирает метаданные сетевых ответов;
- обработчик сетевых ответов сохраняет распознанные по расширению HLS/media responses в `cache/mirage`;
- универсальный request mapper для opaque signed URLs не реализован;
- текущий механизм не подтверждает работоспособность Kinogo-fun Player 2.

Существующий MIME fix для `.m4s` ранее был отправлен коммитом `75e0f135c371843bbdefd7eef8c9afbc3628323b`. Это отдельная правка MIME и не является доказательством интеграции Kinogo-fun.

## Результаты исследования

Подробности и границы доказательств: [mods/MirageTs/DATAVEX_SPIKE.md](mods/MirageTs/DATAVEX_SPIKE.md).

Кратко:
- Player 1: предоставлен статический DASH MPD с раздельными WebM/AV1 видео и WebM/Opus аудио.
- Player 2: предоставлены три отдельные HLS master-playlist выборки для профилей 854x358, 1280x536 и 1920x804; media-playlist фрагмент использует MP4 init и `.m4s`.
- Для Player 2 сообщены HTTP 200 на GET master playlist, init segment и первый media segment; WebSocket handshake — 101; POST `/events` — 200.
- В отдельном сохранённом AllPlay клиентском bundle найдена реализация WebSocket `config_update`: `edge_hash`, `playlist_hash`, `ttl`; HLS loader использует callbacks `getStreamToken` и `waitStreamToken`. Это подтверждает назначение WS как control plane для динамических stream tokens в этом bundle.
- В том же bundle `/events` реализован как очередь telemetry/player events с POST через `sendBeacon` или `fetch keepalive`.
- В `source/sample_Response` сохранена конфигурация `hlsSource` с URL по качествам и альтернативным CDN, а также `pnr`/`pnk`/`pnw`/`pnc`.
- Формат WS URL совпадает с пользовательским наблюдением (`sid`, `v=2.1`, `t`), но WS host в сохранённом sample отличается от `aport-as.allarknow.online`. Прямая связь этих артефактов с конкретным Player 2 страницы Kinogo-fun `52014` ещё не подтверждена.
- Связь между Player 1 Datavex `/x-en-x/` и Player 2 `userplay.live` не доказана.

## Неизвестные / блокирующие вопросы

1. Использует ли точный Kinogo-fun Player 2 тот же AllPlay bundle и схему `sample_Response`?
2. Какой API endpoint в целевой сессии возвращает `hlsSource` и параметры WS?
3. Совпадает ли WS host `aport-as.allarknow.online` с динамически задаваемым endpoint из изученного bundle?
4. Каковы фактические cookies и HTTP-заголовки, обязательные для CDN и локального прокси?
5. Работают ли Range и seek с проксированием MirageTs?
6. Подтверждено ли воспроизведение через MirageTs в Lampa на целевом устройстве?

## Следующий шаг

Установить связь целевого Kinogo-fun Player 2 с найденным AllPlay bundle: использовать уже имеющийся Initiator/script URL для `/ws/` либо соответствующую запись HAR. Не повторять переключение качества и начальные HLS-запросы. Если bundle совпадает, дальше проверить API response schema и точные request headers; если нет — исследовать фактический bundle целевой страницы.

## Проверки и ограничения

- Код в этом этапе не изменялся.
- Сборка и playback tests в рамках этого этапа не запускались.
- Успешное воспроизведение Kinogo-fun через MirageTs не подтверждено.
- Для коммита `fd9e26aec6b97e80db90a9d4af329e126e058a05` GitHub Actions run `50104882745` (#77) завершился с `success`. Для последующих документационных коммитов отдельный workflow run в выборке не найден.

## Дополнение — userplay Origin/Referer test (2026-12-17)

- Получен `403 Forbidden` с `X-VD: origin_mismatch` при GET без явно заданных Origin/Referer.
- GET с `Origin: https://aport-as.allarknow.online` и `Referer: https://aport-as.allarknow.online/` вернул `200 OK`; `Content-Type: application/vnd.apple.mpegurl`; `Content-Length` и фактический размер сохранённого файла совпали — 63262 байта.
- Результат подтверждает успешный GET при совместной передаче Origin и Referer. Не установлено, какой из этих заголовков необходим отдельно.
- Не установлены обязательность Bearer/`accepts-controls` и зависимость токена от публичного IP.
- Следующий шаг: раздельные запросы Origin-only и Referer-only на одном действительном URL; затем, если доступна смена публичного IP, контролируемый тест IP-binding.



## Дополнение — userplay GET media segment и уточнение Origin (2026-12-17)

- Раздельный GET Media Playlist: Origin-only вернул `200 OK`; Referer-only вернул `403 Forbidden` с `X-VD: origin_mismatch`.
- Для Master Playlist GET с Origin вернул `200 OK`, без Origin — `403` с `X-VD: origin_mismatch`.
- Следовательно, Origin необходим для успешного GET проверенных Master Playlist и Media Playlist; один Referer его не заменяет. Единственность этого условия для остальных ресурсов не доказана.
- Получен успешный GET media segment `.m4s`: `200 OK`, `Content-Type: video/mp4`, `Content-Length: 3193956`, `Accept-Ranges: bytes`; в запросе присутствовали Origin, Referer, Bearer (`authorizations`) и `accepts-controls`.
- OPTIONS preflight для сегмента вернул `204 No Content` и разрешал GET с `accepts-controls,authorizations`. Это только CORS preflight, не media GET.
- Обязательность Bearer и `accepts-controls` для GET сегмента не установлена: оба заголовка присутствовали в успешном запросе одновременно.
- Следующий шаг: контролируемая матрица GET для сегмента с постоянными Origin и Referer и раздельным включением/исключением двух auth headers.
- IP-binding отложен по решению пользователя. Код MirageTs не менялся; интеграция и end-to-end playback не подтверждены.


## Дополнение — userplay init segment и уточнённая матрица заголовков (2026-12-17)

- Init .mp4: шесть контролируемых GET на одном свежем URL. Origin-only вернул 200; Referer-only вернул 403 с X-VD: origin_mismatch.
- Для init .mp4 запросы с Origin + Referer вернули 200 при всех комбинациях authorizations и accepts-controls, включая отсутствие обоих.
- Следовательно, в проверенной init-сессии Origin был достаточен; Referer, authorizations и accepts-controls не требовались.
- Для проверенного .m4s совместные Origin + Referer дали 200, каждый заголовок по отдельности — 403; оба дополнительных auth-заголовка оказались необязательны в серии A/B/C/D.
- Для Master Playlist и Media Playlist ранее подтверждён Origin-only 200 и отказ без Origin с origin_mismatch (для Media Playlist проверен Referer-only).
- Выводы ограничены конкретными URL/сессиями. Нельзя считать их универсальной спецификацией CDN.
- Код MirageTs не изменялся; сборка, Range/seek через прокси и end-to-end playback не проверялись. IP-binding отложен по решению пользователя.
- Следующий шаг: продолжить установление связи целевого Player 2 с AllPlay bundle/API response; не переходить к реализации только на основании этих header-тестов.


## Дополнение — исследование Datavex cdn.js и AllPlay (2026-12-17)

**ВЫПОЛНЕНО И ПРОВЕРЕНО — анализ сохранённого cdn.js:**
- /x-en-x/ формируется из часового bucket, pathname и search; далее применяется btoa и таблица подстановки Base64-алфавита. Функция O — self.btoa; Date.now() вызывается отдельно.
- stats.myangular.life/ws?cdn — telemetry канал Datavex.
- Media fallback — отдельный WS (R.ws); в сохранённой HTML 95200 он переопределён на wsr.getzend.digital/px. Реальное использование fallback в пользовательской сессии не подтверждено.
- Сохранённая HTML 95200 содержит Datavex/Venom (consumerHost=kinogo-fun.tv, consumerId=87938, Venom playerBase, cdn.js, player.js), но не содержит hlsSource, pnr или userplay.live.

**Уточнение AllPlay bundle:**
- app.9c1d61e2.js внедряет в HLS loader callbacks getStreamToken, waitStreamToken, onInvalidSegment.
- Конфигурационный ответ плеера использует hlsSource и WS-конфигурацию; WS config_update обновляет edge_hash, опционально playlist_hash и TTL.
- /events в этом bundle — telemetry/player events, а не источник HLS-конфигурации.
- Точная связь этого bundle с целевым embed 92642 пока не доказана.

**Следующий шаг:** получить только Initiator/script URL для AllPlay /ws/ в целевой сессии 92642 (или использовать соответствующую запись HAR), чтобы подтвердить/опровергнуть идентичность bundle. Не повторять уже выполненные HLS и заголовочные эксперименты.

**Код MirageTs:** не изменялся. Сборка и playback tests не запускались.


## Дополнение — AllPlay manifest HEAD probe

- В app.9c1d61e2.js декодирован метод loadManifest: он выполняет fetch с method HEAD, credentials same-origin, redirect follow, mode cors.
- В этом HEAD-запросе Accepts-Controls берётся из reloadManifestQuery.getStreamToken(false) с fallback на reloadManifestQuery.query; Authorizations формируется как Bearer + reloadManifestQuery.guard, если guard задан.
- Это подтверждает назначение заголовков в отдельной HEAD-проверке, но не доказывает, что они обязательны для всех GET media-запросов.
- Результаты пользовательских A/B GET-тестов .m4s и init .mp4 не противоречат этому коду.
- Endpoint получения конфигурационного sample_Response и связь bundle с embed 92642 не установлены; HAR/Initiator для целевой страницы среди сохранённых артефактов не найден.


## Дополнение — HTML fileList и API ID вариантов перевода (2026-12-17)

**ВЫПОЛНЕНО И ПРОВЕРЕНО — разбор предоставленного HTML фрагмента:**
- Целевая страница содержит `fileList`, `translationList`, `fileList.active` и selector `data-select="translationType1"`.
- Для активного эпизода: сезон 6, серия 4, активный file ID `1883410`, перевод HDrezka Studio, `id_translation=85`.
- Для той же серии видны две записи: `t85` → file ID `1883410`, HDrezka Studio, WEB-DL; `t241` → file ID `1882585`, LE-Production, WEBRip.
- `translationList` содержит ID переводов `[85,241,34,96,30,93,233,79,154,3]`; это не file ID.
- Два наблюдавшихся API URL `/bnsi/movies/1883410` и `/bnsi/movies/1882585` совпадают с file ID двух переводов в HTML.

**Уточнение идентификаторов:**
- ID в `/bnsi/movies/{id}` в этих примерах соответствует `fileList.*.id` варианта перевода/файла.
- `id_translation` и UI key `t{id_translation}` — отдельные значения.
- `hlsSource[].audioId` — отдельное поле; в двух изученных Response оно было `"1"`, несмотря на различающиеся label/default. Равенство audioId не означает равенства file ID.
- Предыдущая гипотеза, что API ID в URL обозначает аудиодорожку, не подтверждена; предоставленный HTML связывает эти ID с переводами. Требуется проверить JS handler, чтобы окончательно восстановить runtime sequence.

**В ПРОЦЕССЕ:** анализ обработчика выбора перевода в `app.9c1d61e2.js` и точного вызова POST.

**Код MirageTs:** не менялся. Сборка и тесты не запускались.
**Безопасность:** временные token/refToken/loadId и подписанные URL не сохранялись.


## Дополнение — подтверждённый JS flow AllPlay (2026-12-17)

ВЫПОЛНЕНО И ПРОВЕРЕНО — статический анализ source/app.9c1d61e2.js (SHA e2bb580ed73d29ae2254d2152f97d7626a7f8b29):
- translationType1 читает fileList.all[season][episode][translationKey] и вызывает bJ(entry.id).
- episodeType1 передаёт выбранную серию в bH; bH формирует список переводов и выбирает запись по id_translation, затем вызывает bJ(entry.id).
- POST строится как /bnsi/movies/{id} для обычных типов и /bnsi/trailers/{id} для trailer; метод POST.
- Базовые поля тела: token, av1, autoplay; _ref добавляется из userParam.refToken, lid — из userParam.loadId.
- audio и subtitle добавляются только в специальной ветке вызова bJ с truthy вторым аргументом.
- Таймерная ветка после rb.time вызывает bJ(b8.id, true, true), что включает audio и subtitle; это объясняет, почему дополнительные пустые поля могут присутствовать не во всех Payload.
- Ветка успешного ответа проверяет pnr/pnk, подключает WS control flow, передаёт callbacks токенов в конфигурацию и сохраняет выбранную запись как fileList.active.

Разделение аудио и перевода:
- setAudioMenu использует аудиосписок плеера.
- player.on("audiochange", ...) обрабатывает метаданные аудио и передаёт событие в eL; прямого вызова bJ/POST из этого обработчика нет.
- Поэтому прямой переход «смена аудиодорожки → /bnsi/movies/{id}» исходником не подтверждён. Для конкретного запроса требуется Initiator/call stack.

Статус: обработчик выбора перевода и основная логика POST установлены. Причина конкретного POST, который наблюдался пользователем одновременно со сменой аудио, остаётся неустановленной без call stack.

Код MirageTs: не менялся. Сборка и тесты не запускались.


## Дополнение — подтверждённый audiochange → WebSocket flow (2026-12-18)

**ВЫПОЛНЕНО И ПРОВЕРЕНО — статический анализ `smersh16/br/source/app.9c1d61e2.js`:**
- Обработчик `player.on("audiochange")` выбирает запись из `player._wsHlsSource` для текущего аудиопотока и вызывает `eL(currentQuality, audioId)`.
- `qualitychange` использует тот же механизм синхронизации.
- `eL` обновляет состояние quality/audioId (`jp`/`jT`) и передаёт событие в `eb`; `eb` формирует JSON с типом события, текущим временем, разрешением, track_id, скоростью, субтитрами и timestamp и отправляет его через открытый WebSocket.
- Это клиентская отправка состояния через WS, а не прямой вызов POST конфигурации фильма.
- Цепочка `translationType1 → bJ(entry.id) → POST /bnsi/movies/{id}` остаётся отдельной. Прямой вызов `bJ` из `audiochange` не найден.
- Call Stack ранее наблюдавшегося POST подтверждает `translationType1 → bJ`, но не устанавливает причину запуска translationType1 в момент смены аудио.

**Источник и идентификация:**
- Репозиторий `smersh16/br` — приватный вспомогательный репозиторий с исходными скриптами/артефактами; его следует использовать как основной источник при дальнейшем анализе bundle.
- Проверенная ветка `br/main`: commit `e51170441c50113be439605aee31547fd153905b`.
- Исходник `source/app.9c1d61e2.js`: blob SHA `e2bb580ed73d29ae2254d2152f97d7626a7f8b29`.
- Основной проект: `smersh16/lampac-tizen-mods`, рабочая ветка `test/kinogo-fun-datavex`.

**Не установлено:** значение конкретного обфусцированного event type, серверная обработка WS state message и причина конкретного POST, который наблюдался одновременно со сменой аудио.

**Код MirageTs:** не изменялся. Сборка, тесты и playback не запускались.
**Следующий шаг:** если требуется атрибутировать именно тот POST, исследовать инициатор запуска `translationType1` в той пользовательской операции; для WS отдельно можно сопоставить направление/содержимое frame с переключением аудио.


## Дополнение — AllPlay inbound WebSocket config_update (2026-12-18)

**ВЫПОЛНЕНО И ПРОВЕРЕНО — статический анализ `smersh16/br`:**
- Актуальная ветка `br/main` на момент проверки: `e51170441c50113be439605aee31547fd153905b`.
- `source/app.9c1d61e2.js`: blob `e2bb580ed73d29ae2254d2152f97d7626a7f8b29`; `source/eP_decoded.js`: blob `07b270f702488fde737d0f35b1f05a1d716b8a9b`.
- WS `onmessage` обрабатывает JSON только для `type=config_update` с `edge_hash`; обновляет `edge_hash`, опциональный `playlist_hash`, TTL и состояние ожидания.
- Callback `jX` назначается функцией `eL` для разрешения ожидающего Promise после получения обновлённого edge hash. Это не вызов `translationType1`.
- В WS message handler не обнаружено вызовов `translationType1`, `bJ` или DOM selector dispatcher.
- UI click dispatcher отдельно вызывает handler из map по типу селектора; в map присутствует `translationType1`. Это подтверждённый отдельный путь выбора перевода, но не доказательство причины конкретного POST.

**Текущий вывод:** входящий AllPlay `config_update` не объясняет POST `/bnsi/movies/{id}` по исследованному клиентскому коду. Причина конкретного POST, замеченного во время смены аудио, всё ещё не установлена.

**Ограничения:** runtime Initiator конкретного запроса и серверная обработка WS не исследованы. Код MirageTs не изменялся; сборка и тесты не запускались.


## Дополнение — проверка audiochange → WS и альтернативных callers bJ (2026-12-18)

**ВЫПОЛНЕНО И ПРОВЕРЕНО — статический анализ:**
- audiochange и qualitychange вызывают eL; та передаёт состояние через eb в WebSocket. Внутри eL прямого вызова bJ нет.
- WS reconnect helper ey закрывает/сбрасывает WS state и инициирует повторное подключение; вызова bJ/POST config в нём нет. Callback invalid segment вызывает этот reconnect helper, а не POST loader.
- Независимая interval-ветка использует b9 (значение rb.time из предыдущего ответа) и после наступления времени, при отсутствии активного запроса и в пределах счётчика повторов, вызывает bJ(fileList.active.id, false, false). Это реальный независимый POST caller; значение/серверная семантика rb.time не установлены.
- Другие callers: UI selection handlers для фильма/перевода/эпизода, обработчик #player при инициализации и выбор серии/эпизода.

**Вывод:** прямой путь от audiochange через WS state/reconnect к bJ в исследованном коде не найден. Таймерная ветка может совпасть по времени со сменой аудио, но конкретный POST ей пока не атрибутирован.

**Ограничения:** runtime Initiator/Call Stack конкретного POST отсутствует. Код MirageTs не менялся; сборка и тесты не запускались.


## Дополнение — аудит MirageTs против актуального AllPlay Player 2 (2026-12-18)

**ВЫПОЛНЕНО И ПРОВЕРЕНО — чтение актуального кода и исходных артефактов:**
- Рабочая ветка `test/kinogo-fun-datavex`, исходный HEAD аудита: `f5b3df44faab209a45a5b7a50d25da90d05154c4`.
- `Controller.cs` blob: `dd9f62d574c2de3dff743f12627cbc964d3d3308`.
- В `smersh16/br/main` найден актуальный bundle `mirage/app.56333d54.js`, blob `f865ec626c855eeaf238e1ca28ffad8ac129602e`; имя совпадает с Call Stack запроса `/stat`.
- GitHub Actions run #118 для исходного HEAD завершился `success`.

**Результаты аудита реализации:**
- Текущий `goMovie` уже запускает AllPlay в Playwright, переписывает ID POST `/movies/{id}` и оставляет браузерную сессию активной для сетевого control flow.
- `/stat` в проверенном bundle — статистическая отправка `gm`; текущий abort этого endpoint не установлен как причина отсутствия HLS.
- Кеширование по `Path.GetFileName` теряет host/path/query. Одинаковые basename у разных подписанных URL могут перезаписывать содержимое.
- Capture и первый media response зависят от расширений URL; Content-Type не участвует в обнаружении. Opaque media URL без расширения будет пропущен.
- Локальные `Trans`/`TsTrans` маршруты и `RewritePlaylist` также работают через basename, без upstream URI mapping.
- Сохранённые HLS-выборки с child playlist `index-f1-v1-a1.m3u8`, init `.mp4` и media `.m4s` распознаются текущим фильтром по расширениям. Следовательно, нельзя утверждать, что текущий код пропускает все ресурсы Player 2.
- Сохранённый `source/sample_Response` содержит несколько качеств/дорожек и альтернативных подписанных URL с общим basename `master.m3u8`; точное соответствие sample конкретной пользовательской сессии не доказано.

**Текущий статус:**
- ВЫПОЛНЕНО И ПРОВЕРЕНО — аудит существующей реализации и выявление basename/URL identity gap.
- В ПРОЦЕССЕ — проектирование минимального resource mapper.
- НЕ ВЫПОЛНЕНО — исправление resource mapping, runtime Range/seek и end-to-end playback через MirageTs.

**Следующий шаг:** согласовать и реализовать in-memory URL-to-resource mapping и переписывание HLS URI, не меняя существующий API lookup/Playwright token-refresh flow. Не переносить WS и `/stat` в MirageTs без отдельного доказательства необходимости.


## 2026-12-18 — Реализация MirageTs resource mapping в отдельной ветке

**Ветка:** fix/miragets-resource-mapping, ответвлена от test/kinogo-fun-datavex на d2bb1ae03030f3417e43923f6ea740c202dccf0d. Основная ветка не менялась.

**ВЫПОЛНЕНО:**
- Добавлен mods/MirageTs/ResourceCache.cs: URL identity map и SHA-256 локальные ID; upstream URI с query остаются только в памяти.
- В Controller.cs захват media responses переведён на Content-Type + extension fallback; добавлен sniffing HLS/TS/ISO-BMFF для opaque URL.
- Переписаны Trans, TsTrans, master/media playlist rewrite: URI-строки и URI-атрибуты переводятся в локальные ID.
- Убрана зависимость от общего basename вроде master.m3u8; одинаковые имена на разных CDN/path/query получают разные ID.
- Существующий Playwright / AllPlay browser context и token-refresh flow оставлены без изменений.

**Проверка сборки:**
- GitHub Actions #132 на commit 806b0edd679a3669f552f46bd2b59cf3243cbd20: success.
- В commits после #132 добавлены уточнения opaque fMP4 sniffing и порядка фиксации root manifest; итоговый CI для актуального HEAD ещё ожидает завершения.
- Промежуточные CI ошибки (региональная директива и helper HeightOf) исправлены и последующий #132 прошёл.

**ОГРАНИЧЕНИЯ / НЕ ПРОВЕРЕНО:**
- Нет runtime playback теста на Tizen.
- Seek/lazy capture и смена качества/аудио не проверены.
- HTTP 206 / Content-Range / HLS BYTERANGE не подтверждены; частичные upstream ответы пока не агрегируются в полный resource.
- Sniffing opaque URL требует подтверждения на реальном ответе пользовательской сессии.

**Текущий статус:** В ПРОЦЕССЕ — кодовая реализация внесена и базовая сборка подтверждена; итоговая CI и runtime validation ещё не завершены.

**Следующий шаг:** проверить итоговый CI актуального HEAD, затем провести runtime playback/seek/audio/quality test на Tizen. Не переносить ветку в основную до прохождения этих проверок.


## Актуальное состояние MirageTs — 2026-12-18 (после диагностической правки)

**Рабочая ветка:** `fix/miragets-resource-mapping`  
**Последний известный исходный commit до правки:** `8da7078765dc292620d8cc443f077390600e6793` (включает `ResourceCache.cs` в dynamic compilation manifest).

### Текущее состояние

- **ВЫПОЛНЕНО И ПРОВЕРЕНО:** исправление dynamic compilation manifest; пользователь подтвердил, что ошибка компиляции исчезла. GitHub Actions run #139 для commit `8da7078765dc292620d8cc443f077390600e6793` завершился success.
- **ВЫПОЛНЕНО, НО НЕ ПРОВЕРЕНО:** диагностические сообщения в `Controller.cs` для локальных cache hit/miss, неизвестных resource ID, ожидания/timeout, seek decision, HTTP error upstream, результатов `Trans`/`TsTrans`, pause и TS remux. Кодовые commits: `c2317dbcfdd604a6b924b3a3d3e2510d489982fd`, `e5ab23597bd3db99ed2195b3c5da6dee7a4fb736`.
- **ВЫПОЛНЕНО, НО НЕ ПРОВЕРЕНО:** инструкция диагностики добавлена в `mods/MirageTs/README.md`; журнал обновлён.
- **НЕ ВЫПОЛНЕНО:** подтверждение playback на Tizen. Пользователь сообщил, что видео не воспроизводится.
- **НЕ ВЫПОЛНЕНО:** проверка CI для нового диагностического HEAD; требуется получить фактический итоговый SHA после документационных commits и проверить workflow.
- **НЕ ВЫПОЛНЕНО:** runtime трассировка конкретной неудачной сессии.

### Границы изменений

Диагностическая правка не меняет upstream acquisition, HLS rewrite, pause/seek логику, таймауты и публичные endpoints. Подписанные URL/query, cookies и токены не должны выводиться в логи. `manifest.json` уже включал `ResourceCache.cs`, поэтому не менялся.

### Следующий шаг

1. Проверить GitHub Actions на итоговом HEAD ветки.
2. При успешной сборке обновить модуль Lampac.
3. Временно включить `debug: true`, воспроизвести один проблемный поток.
4. Передать строки `[Mirage]` для этого запуска без секретов и полных URL.
5. По фактической последовательности определить первый сбой до функциональных изменений.

До успешной CI и runtime проверки диагностические изменения не считать проверенными, а playback — исправленным.


### Дополнение по безопасности логов — 2026-12-18

При контрольной проверке устранено избыточное раскрытие upstream path: `SafeEndpoint` теперь сохраняет только scheme, host и расширение, а полный path заменяет на `[path-redacted]`. Query, fragment и opaque path не выводятся. Дополнительный code commit: `2b6946af1d4655f22ec48cb79d0ee916f7854dae`.

**Итоговый код и документация внесены в ветку; CI для финального HEAD после этого дополнения требуется проверить отдельно.**
