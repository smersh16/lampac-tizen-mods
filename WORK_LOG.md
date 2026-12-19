## 2026-12-19 — Первые runtime-тесты Kinogo → Aport

Цель:
- Проверить, работает ли исправленный реальный переход Mirage → Kinogo → Aport на целевой среде.

Выполнено:
- Пользователь сообщил результат первых тестов на сборке с кодовым commit `794319d55f4af8a06f456d4b394fca27e263f1ac`: видео запустилось, перемотка работает.
- Ранее GitHub Actions run `50512399749` для этого code commit завершился `completed/success`.

Изменённые файлы:
- Только документация: `PROJECT_STATUS.md`, `WORK_LOG.md` (в рамках этой записи); код не менялся.

Команды и проверки:
- Runtime-результат получен от пользователя; свежие runtime-логи в этом этапе не анализировались.
- Компиляция подтверждена ранее: run `50512399749`, commit `794319d55f4af8a06f456d4b394fca27e263f1ac`.

Фактические результаты:
- Видео запускается.
- Перемотка работает.
- Это подтверждение базового playback на тестовом запуске, но не полная проверка всех сценариев и длительной устойчивости.

Обнаруженные проблемы / ограничения:
- Не проверены длительное воспроизведение, многократные seek, переключение аудио/субтитров/качества, повторный запуск другого фильма и восстановление после выхода.
- Отдельные внутренние переходы metadata → Kinogo HTML → Aport iframe не подтверждены новыми логами в рамках этого этапа.

Принятые решения:
- Не возвращаться к повторному HAR fingerprint-анализу.
- Следующий этап — расширенная практическая проверка playback; при сбое анализировать свежий runtime log конкретного запуска.
- Не менять upstream `smersh16/lampac`.

Статус:
- ВЫПОЛНЕНО И ПРОВЕРЕНО (по сообщению пользователя): запуск видео и перемотка.
- ЗАПЛАНИРОВАНО: расширенные runtime-тесты.

Коммит кода:
- `794319d55f4af8a06f456d4b394fca27e263f1ac`.

Следующий шаг:
- Проверить длительное воспроизведение, несколько seek в разные позиции и повторный запуск другого фильма; зафиксировать любой сбой вместе с безопасными runtime-логами.

---

## 2026-12-19 — Расширение fingerprint-диагностики

Цель:
- Сопоставить token/auth значения по всему пути Mirage → Aport → /movies → /events → manifest без вывода самих секретов.

Выполнено:
- HMAC-SHA256 отпечатки для token-полей, query-параметров и чувствительных заголовков.
- Обработка секретных полей внутри JSON, form-urlencoded и JSON payload событий.
- Добавлена безопасная проверка token-подобных значений в HTML-ответе iframe.
- Добавлены fingerprints для API metadata и ответа /movies.
- Исправлено экранирование C# verbatim regex string после повторного чтения файла.

Изменённые файлы:
- `mods/MirageTs/Controller.cs`
- `PROJECT_STATUS.md`
- `WORK_LOG.md`

Команды и проверки:
- Перед началом проверены ветка и HEAD `ee9b387c7e5af31ca9524aaf87356fb60b168725`.
- Последний кодовый commit: `9c1d92258b3d2896d7760e883e31dcf8823e5024`.
- Controller blob SHA после повторного чтения: `1c8771ab62bc9f2e74fa63289746d6c919a23abb`.
- Проверены участки helper-методов и места вызова; C# build не запускался.
- GitHub Actions API для последнего code commit вернул `total_count=0`; workflow run отсутствует в доступном результате.

Фактические результаты:
- Изменения сохранены в GitHub рабочей ветке.
- Runtime fingerprints не получены.
- Компиляция и CI не подтверждены.

Обнаруженные проблемы:
- Для последнего code commit не найден GitHub Actions run; причина неизвестна.
- Нельзя безопасно разворачивать непроверенный код.

Принятые решения:
- Секреты остаются скрытыми; сравниваются HMAC fingerprints.
- Ключ fingerprint эфемерен и меняется при рестарте процесса.
- До подтверждения сборки сервер не обновлять.

Статус:
- ВЫПОЛНЕНО, НО НЕ ПРОВЕРЕНО: код внесён.
- ЗАБЛОКИРОВАНО: CI/build подтверждение отсутствует.

Следующий шаг:
- Разобраться, почему workflow не стартовал/не виден для commit; затем получить подтверждение успешной сборки.

---

## 2026-12-19 — Безопасные отпечатки токенов и auth-полей

Цель:
- Установить, где токены появляются, пропадают или меняются между API Mirage, Aport iframe, /movies, /events и запросами manifest, не публикуя секретные значения в логах.

Выполнено:
- В `mods/MirageTs/Controller.cs` добавлен HMAC-SHA256 fingerprint helper с 256-битным случайным ключом, создаваемым при загрузке процесса.
- Логируются только наличие, длина и первые 16 hex-символов HMAC-отпечатка.
- Добавлены summaries для `init.token`, `token_movie`, query-параметров, POST JSON/form-urlencoded, JSON внутри `payload`, Borth и auth/cookie headers.
- Отпечатки стабильны внутри одного процесса, но меняются после перезапуска из-за нового случайного ключа.
- Исходные секреты не выводятся; существующая маскировка URL и секретных полей сохранена.

Изменённые файлы:
- `mods/MirageTs/Controller.cs`
- `PROJECT_STATUS.md`
- `WORK_LOG.md`

Команды и проверки:
- Перед изменением проверен branch HEAD `ee9b387c7e5af31ca9524aaf87356fb60b168725`.
- Исходный Controller blob SHA: `00dbba6273f5c8eee4066490767db4cbf2d47edb`.
- Кодовые commits: `6a23a12ff1a5153928f7a7cd3f3a4fcf322e7fde`, `e9013b53576fa87690d7111c036c2f81e8e5fa8b`.
- Последний Controller blob SHA: `efeadf2e84690be6285d7c725f0383d3194b7d9d`.
- Выполнено повторное чтение изменённого Controller и проверка ключевых участков. Автоматическая компиляция/CI и runtime пока не подтверждены.

Фактические результаты:
- Инструментирование добавлено в код; реальные fingerprints ещё не получены.
- Диагностика не раскрывает исходные token/cookie/auth значения.
- Сравнение между перезапусками не предполагается: ключ отпечатков эфемерен.

Обнаруженные проблемы:
- CI для последнего commit ещё требуется проверить.
- Причина `token_decrypt` и расхождение auth-цепочки не установлены.

Принятые решения:
- Не писать реальные токены в постоянные логи.
- Сравнивать только HMAC-отпечатки в рамках одного процесса Lampac.
- Не развёртывать до успешного CI.

Статус:
- ВЫПОЛНЕНО, НО НЕ ПРОВЕРЕНО: изменение отправлено в рабочую ветку.
- ЗАПЛАНИРОВАНО: проверить GitHub Actions, затем получить runtime log.

Следующий шаг:
- Дождаться успешной сборки; затем выполнить один контролируемый запуск Mirage с debug=true и снять лог полного цикла.

---

# WORK_LOG

## 2026-12-19 — Безопасное извлечение form-urlencoded POST field names

Цель:
- Получить имена полей POST /movies из runtime log, чтобы сравнить реальный запрос Mirage с успешным Kinogo HAR, не раскрывая секретные значения.

Выполнено:
- В `mods/MirageTs/Controller.cs` расширен `SafePostFieldNames`: после прежней попытки JSON parsing выполняется разбор form-urlencoded через `HttpUtility.ParseQueryString`.
- В лог выводятся только нормализованные имена полей; значения не форматируются и не выводятся.
- Имена очищаются регулярным выражением до `A-Z a-z 0-9 _ -`, дубликаты удаляются без учёта регистра, максимум 32 поля.
- Изменение изолировано: transport B/C, headers, UA, Borth, CDN и player lifecycle не менялись.

Изменённые файлы:
- `mods/MirageTs/Controller.cs`.

Команды и проверки:
- Проверен branch HEAD до изменения: `7c7c015588162f2fe4dd35daf9f775cb4343b6be`.
- Controller до изменения blob SHA: `6704b48dd20798fb41422bdee5379546ffdb65c6`.
- GitHub update_file создал commit `af62c0fb35ecd808ef9ad6b0761fd4f49af79b82`.
- Повторное чтение Controller подтвердило blob SHA `6dd1f522dd06bcf0cc923c8f447726cebf9a52fd` и новый parser.
- Workflow run `50500037934` был `in_progress`: JSON validation завершилась success, Build every module ещё выполнялся.
- Отдельный unit-test harness для метода не обнаружен; пример urlencoded тела проверен как ожидаемый контракт, но не как исполненный C# unit-test.

Фактические результаты:
- Parser теперь способен извлекать имена form-urlencoded полей, не добавляя значения к диагностической строке.
- Фактический набор runtime POST field names ещё не получен; сравнение с HAR не выполнено.

Обнаруженные проблемы:
- CI для кодового commit на момент записи ещё не завершился.
- Причина отсутствующих PNR/PNK/PNW/PNC и 403 не установлена.

Принятые решения:
- Не менять другие параметры запроса или playback logic.
- Сначала получить безопасные field names штатного B и сопоставить их с HAR; затем выполнить C с тем же target ID.

Статус:
- ВЫПОЛНЕНО, НО НЕ ПРОВЕРЕНО: parser изменение отправлено; сборка ожидала завершения.
- ЗАПЛАНИРОВАНО: runtime B field-name capture и затем controlled C.

Коммит: `af62c0fb35ecd808ef9ad6b0761fd4f49af79b82`.


## 2026-12-17 — Фиксация результатов исследования Kinogo-fun для MirageTs

**Цель:** сохранить проверенные наблюдения, текущие ограничения и следующий обоснованный шаг интеграции Kinogo-fun в `MirageTs`.

**Выполнено:**
- Проверена рабочая ветка `test/kinogo-fun-datavex` и существующая документация модуля.
- Изучено текущее содержимое `mods/MirageTs/DATAVEX_SPIKE.md` и относящиеся к задаче участки `mods/MirageTs/Controller.cs`.
- Зафиксированы предоставленные пользователем результаты исследования Kinogo-fun Player 1 (DASH) и Player 2 (HLS/WebSocket/events).
- Разделены подтверждённые факты, выводы и неизвестные механизмы.
- Зафиксировано, что токенизированные URL, session ID и секретные значения не сохраняются.
- Добавлены документы текущего статуса и журнала работ.

**Изменённые файлы:**
- `mods/MirageTs/DATAVEX_SPIKE.md` — дополнен результатами Kinogo-fun, таблицами профилей HLS, сведениями MPD, сетевыми статусами, неизвестными вопросами и критериями прототипа.
- `PROJECT_STATUS.md` — создан; отражает подтверждённое состояние кода, исследования, блокеры и следующий шаг.
- `WORK_LOG.md` — создан; содержит запись этого этапа.

**Команды и проверки:**
- GitHub API: поиск рабочей ветки.
- GitHub API: чтение `README.md`, `mods/MirageTs/README.md`, `mods/MirageTs/DATAVEX_SPIKE.md`, `mods/MirageTs/Controller.cs`, `mods/MirageTs/ModuleConf.cs`.
- GitHub API: последовательная запись документации в ветку `test/kinogo-fun-datavex`.
- После записи требуется повторно прочитать документы для проверки сохранённого содержимого.

**Фактические результаты:**
- Player 1: предоставлен MPD с раздельными WebM/AV1 видео и WebM/Opus аудио.
- Player 2: предоставлены три отдельные master-playlist выборки с H.264/AAC профилями 854x358, 1280x536 и 1920x804; media-playlist фрагмент использует MP4 init и `.m4s`.
- Сообщены успешные HTTP статусы для master playlist, init segment и первого media segment; WebSocket handshake — 101; POST `/events` — 200.
- Назначение `/events`, содержимое WebSocket frames, получение/обновление токена и связь двух плееров не установлены.

**Обнаруженные проблемы:**
- Не установлен источник первоначального подписанного URL Player 2.
- Не установлено, участвуют ли `/events` и WebSocket в обновлении токена.
- Нет подтверждённого end-to-end playback через MirageTs/Lampa.
- Существующий MirageTs response cache не является универсальным mapper для opaque signed URL.

**Принятые решения:**
- Не менять код до выяснения source/token lifecycle.
- Исследовать Player 2 HLS как первый кандидат на прототип; Player 1 DASH оставить отдельным объёмом работ.
- Не смешивать Datavex `/x-en-x/` и Kinogo-fun Player 2 `userplay.live` без доказательств общей схемы.
- Не повторять уже выполненный анализ Initiator и переключения качества.

**Статус:** исследование задокументировано; интеграция не реализована.

**Коммиты документации:** `63f4ededd178e04c61672e7705640da54f2b4e87` (DATAVEX_SPIKE.md), `be2c188c24006376baae09f7ae9fd1ac385b054b` (PROJECT_STATUS.md), `4a39263dec42bb7bb5c7bdce92740fc44f2dc68` (WORK_LOG.md). Последний из перечисленных был HEAD ветки сразу после добавления трёх документов.

**Следующий шаг:** проверить сохранённый HAR/экспорт на payload/response POST `/events` и входящие/исходящие WebSocket frames. Если их там нет — запросить только эти недостающие данные.


## 2026-12-17 — Анализ userplay / AllPlay WebSocket и /events

**Цель:** продолжить исследование после предоставленных пользователем HLS, WebSocket и POST /events наблюдений; установить назначение control-channel и точку выдачи источников по сохранённым артефактам.

**Выполнено:**
- Проверен текущий HEAD рабочей ветки test/kinogo-fun-datavex (c873afa9f9f2fd8894e305fe94a4425228064dc7) и фактическое состояние Controller.cs; код MirageTs не менялся.
- Повторно изучен ранее загруженный Markdown. HAR/экспорта с payload /events и WebSocket frames в доступных файлах нет.
- Изучены файлы репозитория smersh16/br: source/sample_Response, source/app.9c1d61e2.js, source/eP_decoded.js.
- В sample_Response установлена структура hlsSource: 3 аудио/переводных варианта × 6 уровней качества; в каждой записи качества присутствуют 3 альтернативных URL. Есть tracks, pnr, pnk, pnw, pnc.
- В клиентском bundle найдена реализация WebSocket с query-параметрами sid, v=2.1, t, обработчиком config_update и полями edge_hash, playlist_hash, ttl.
- Установлено, что HLS loader получает getStreamToken и waitStreamToken; WS обновляет вспомогательные stream/edge tokens и срок их актуальности. Это control plane, а не транспорт байтов видеосегментов.
- В том же bundle /events реализован как telemetry queue: батч playback events отправляется через sendBeacon либо same-origin fetch POST с keepalive.
- Проверено, что WS host из сохранённого sample отличается от пользовательского aport-as.allarknow.online; точная связь с целевой страницей Kinogo-fun 52014 не доказана.
- Проверен GitHub Actions run 50104882745 (#77): завершился с success.

**Изменённые файлы:**
- mods/MirageTs/DATAVEX_SPIKE.md — добавлены результаты анализа userplay/AllPlay, схема WS token refresh, назначение /events, ограничения сопоставления и предупреждение о секретах в исходном sample.
- PROJECT_STATUS.md — обновлены подтверждённые результаты, блокирующие вопросы, следующий шаг и CI status.
- WORK_LOG.md — добавлена эта запись.

**Команды и проверки:**
- GitHub API: чтение ветки и текущего Controller.cs.
- GitHub API: чтение smersh16/br/source/sample_Response, source/app.9c1d61e2.js, source/eP_decoded.js, source/page.html, сохранённого Kinogo HTML.
- Статический анализ JSON/JS без выполнения скрипта и без использования подписанных URL.
- GitHub Actions run 50104882745: completed / success.
- После записи документов требуется повторное чтение изменённых файлов.

**Фактические результаты:**
- В сохранённом AllPlay bundle WebSocket config_update обновляет edge_hash/playlist_hash и ttl.
- HLS loader использует callbacks получения/ожидания stream token.
- /events в этом bundle служит отправке событий воспроизведения и диагностической телеметрии.
- Сохранённый sample_Response содержит HLS URL по аудио и качеству, а также данные для WS control channel.
- Это объясняет архитектуру исследованного bundle, но пока не доказывает, что точная сессия Kinogo-fun Player 2 использует именно его.

**Обнаруженные проблемы / ограничения:**
- source/sample_Response в публичном smersh16/br содержит полные opaque signed URLs и длинное значение pnk. Их актуальность неизвестна. Значения не копировались в lampac-tizen-mods; рекомендуется заменить публичный sample на redacted fixture.
- WS host в сохранённом sample не совпадает с пользовательским host; точная связь требует подтверждения через уже существующий Initiator/script URL или HAR.
- source/page.html относится к отдельной странице с Lumex/Alloha/HDVB; не использовать его для доказательства цепочки Kinogo-fun Player 2.
- Нет успешного end-to-end playback через MirageTs/Lampa.

**Принятые решения:**
- Не считать /events источником токенов: в исследованном bundle он является telemetry endpoint.
- Рассматривать WebSocket как канал обновления вспомогательных stream tokens (edge_hash/playlist_hash) с TTL, но только для данного bundle.
- Считать первичную выдачу HLS URL частью конфигурационного API response, если целевая страница подтвердит ту же схему.
- Не менять MirageTs code до подтверждения bundle/API response целевого Player 2 и обязательных заголовков.

**Статус:** исследование продвинулось; назначение WS и /events установлено для сохранённого AllPlay bundle; связь с точной Kinogo-fun сессией ещё не подтверждена.

**Git:** изменения сохранены в test/kinogo-fun-datavex. Коммиты текущего этапа: 4d9cd01290e78d61474f372ed3ab11b5ff15615d (DATAVEX_SPIKE.md), e6fa9162b37ec5c4a86daac492cb587d3d5923db (PROJECT_STATUS.md), 54c7e5fb1276097b0b8c43c8b6eab5ac557b1441 (WORK_LOG.md), e355b6ed4d0c1a6e44c8a494b92dcfa90bc52752 (фиксация журнала). CI run 50104882745 для предыдущего документационного коммита — success.

**Следующий шаг:** сопоставить Initiator URL/имя скрипта уже наблюдавшегося /ws/ с source/app.9c1d61e2.js; затем подтвердить endpoint и схему ответа, которая содержит hlsSource.

## 2026-12-17 — Проверка Origin/Referer для userplay Media Playlist

**Цель:** выяснить причину ранее полученного `403 origin_mismatch` и проверить, удаётся ли получить HLS Media Playlist напрямую из Windows без браузерного плеера.

**Выполнено:**
- Проверено актуальное состояние рабочей ветки `test/kinogo-fun-datavex`; перед документированием HEAD был `8b8c8dd69c8aa81aaf6ed902d5bd16227edb1a4a`.
- Первоначальный запрос без явно заданных Origin/Referer вернул `403 Forbidden`, `X-VD: origin_mismatch`.
- После передачи Origin и Referer для `https://aport-as.allarknow.online` выполнен успешный GET Media Playlist через `curl.exe`.
- HTTP status: `200 OK`; Content-Type: `application/vnd.apple.mpegurl`; Content-Length: 63262; фактический размер `playlist.txt`: 63262 байта; ETag: `"-1-f71e"`; Cache-Control: `max-age=7200`.
- В успешном ответе заголовок X-VD отсутствовал.
- Секретные URL и значения авторизационных заголовков в документацию не включались.

**Изменённые файлы:**
- `mods/MirageTs/DATAVEX_SPIKE.md` — добавлены наблюдение, интерпретация, ограничения и следующий эксперимент.
- `PROJECT_STATUS.md` — добавлен подтверждённый результат и актуализирован следующий исследовательский шаг.
- `WORK_LOG.md` — добавлена запись рабочего сеанса.

**Команды и проверки:**
- Windows PowerShell: `curl.exe -sS -D headers.txt -o playlist.txt -H "Origin: $o" -H "Referer: $o/" "$u"`.
- Проверены `headers.txt` и фактический размер `playlist.txt`.
- Размер тела совпал с Content-Length: 63262 байта.
- После записи требуется повторно прочитать изменённые файлы и проверить актуальный HEAD ветки.

**Фактические результаты:**
- Запрос с совместно переданными Origin и Referer завершился HTTP 200.
- Предыдущий `origin_mismatch` при таком запросе не воспроизвёлся.
- Прямое получение Media Playlist из Windows подтверждено.

**Обнаруженные проблемы и ограничения:**
- Origin и Referer пока не изолированы: они передавались одновременно.
- Обязательность Bearer и `accepts-controls` не установлена.
- Зависимость URL token от публичного IP не проверялась.
- Загрузка плейлиста не равна подтверждённому воспроизведению через MirageTs.
- Ранее опубликованный полный URL содержит opaque token; его следует считать раскрытым и для новых опытов использовать свежую сессию. Секреты не помещать в Git.

**Принятые решения:**
- Не делать вывод о необязательности Bearer/`accepts-controls` на основании этого опыта.
- Следующим шагом отдельно проверить Referer-only и Origin-only на одном действительном URL.
- Проверку IP-binding проводить только при возможности получить другой публичный исходящий IP, сохраняя остальные параметры запроса.

**Статус:** ВЫПОЛНЕНО И ПРОВЕРЕНО — успешный GET при совместной передаче Origin и Referer. В ПРОЦЕССЕ — исследование обязательных заголовков. IP-binding — НЕ ПРОВЕРЕНО. Интеграция MirageTs — не выполнялась.

**Git:** документальные изменения отправлены в ветку `test/kinogo-fun-datavex`; SHA коммитов и итоговый HEAD будут зафиксированы после проверки ветки.

**Следующий шаг:** выполнить два раздельных GET: Referer-only и Origin-only; сравнить HTTP status и X-VD.



## 2026-12-17 — Проверка userplay GET media segment и изоляция Origin

**Цель:** уточнить требования userplay CDN к Origin/Referer и зафиксировать полный успешный GET media segment.

**Выполнено:**
- Получены результаты раздельных GET Media Playlist: Origin-only — HTTP 200; Referer-only — HTTP 403 с `X-VD: origin_mismatch`.
- Подтверждено для Master Playlist: GET с Origin — HTTP 200; без Origin — HTTP 403 с `X-VD: origin_mismatch`.
- Изучен предоставленный полный GET-захват `.m4s`: HTTP 200, Content-Type `video/mp4`, Content-Length 3193956, Accept-Ranges `bytes`.
- В успешном запросе сегмента одновременно присутствовали Origin, Referer, `authorizations` (Bearer) и `accepts-controls`.
- Учтён отдельный OPTIONS preflight: HTTP 204; Access-Control-Allow-Headers разрешает `Accepts-Controls` и `Authorizations`, Access-Control-Allow-Methods содержит GET/HEAD/OPTIONS.

**Изменённые файлы:**
- `mods/MirageTs/DATAVEX_SPIKE.md` — добавлены результаты Origin/Referer, GET сегмента, OPTIONS preflight и границы выводов.
- `PROJECT_STATUS.md` — актуализирован статус исследования и следующий эксперимент.
- `WORK_LOG.md` — добавлена запись текущего этапа.

**Фактические результаты:**
- Origin необходим для успешных GET Master Playlist и Media Playlist в проверенных условиях; Referer-only не заменяет Origin.
- GET сегмента успешен при одновременном наличии Origin, Referer, Bearer и accepts-controls.
- Не установлено, какие из Referer, Bearer и accepts-controls необходимы для GET сегмента по отдельности.
- OPTIONS 204 является preflight, а не загрузкой media.

**Обнаруженные проблемы / ограничения:**
- Нет A/B-результатов для Bearer и accepts-controls на GET сегмента.
- Успешный CDN GET не подтверждает локальное проксирование, seek или воспроизведение в MirageTs/Lampa.
- IP-binding не исследуется на этом этапе по решению пользователя.

**Принятые решения:**
- Не менять код MirageTs до завершения исследования request headers и source/token lifecycle.
- Следующий эксперимент — матрица GET сегмента с постоянными Origin и Referer и четырьмя сочетаниями Bearer/accepts-controls.
- В документацию не включать значения URL-токенов и авторизационных заголовков.

**Статус:** ВЫПОЛНЕНО И ПРОВЕРЕНО — раздельная проверка Origin/Referer для плейлистов и успешный GET сегмента при полном наборе заголовков. В ПРОЦЕССЕ — изоляция Bearer и accepts-controls для сегмента. MirageTs integration — НЕ ВЫПОЛНЕНО.

**Git:** изменения сохранены в ветке `test/kinogo-fun-datavex`; SHA коммитов и итоговый HEAD указать после повторного чтения файлов.

**Следующий шаг:** выполнить A/B GET-запросы сегмента с постоянными Origin и Referer, изменяя только наличие Bearer и accepts-controls.


## 2026-12-17 — Матрица заголовков userplay init .mp4 и завершение серии .m4s

**Цель:** определить, какие из Origin, Referer, authorizations и accepts-controls необходимы для GET init-сегмента, и сопоставить результат с ранее проверенным .m4s.

**Выполнено:**
- Проверено состояние репозитория и рабочей ветки перед записью. HEAD ветки до этого этапа: 5ff4dcc293489833214af75f32c0553c858d32f3.
- Для одного свежего init .mp4 выполнены A/B/C/D: все четыре комбинации наличия/отсутствия authorizations и accepts-controls при постоянных Origin + Referer вернули HTTP 200.
- Тест E (только Origin) вернул HTTP 200.
- Тест F (только Referer) вернул HTTP 403; заголовок ответа подтвердил X-VD: origin_mismatch.
- Сопоставлены с ранее полученными результатами .m4s: Origin + Referer дали 200 при всех комбинациях двух дополнительных заголовков; Origin-only и Referer-only дали 403.
- Ранее для Master Playlist и Media Playlist установлено, что Origin-only возвращает 200, а отсутствие Origin в проверенных условиях приводит к origin_mismatch.

**Изменённые файлы:**
- mods/MirageTs/DATAVEX_SPIKE.md — добавлена матрица init .mp4, сопоставление с .m4s и границы выводов.
- PROJECT_STATUS.md — добавлено актуальное состояние исследования заголовков и ограничения.
- WORK_LOG.md — добавлена запись этого рабочего этапа.

**Команды и проверки:**
- Пользовательские GET-запросы через Windows PowerShell / curl.exe; результаты HTTP-кодов и ответ X-VD предоставлены пользователем.
- Документы прочитаны из ветки перед обновлением.
- После последовательной записи требуется повторно прочитать все три файла и проверить HEAD ветки.
- Сборка и тесты кода не запускались: исходный код не изменялся.

**Фактические результаты:**
- Для проверенного init .mp4 достаточно Origin; Referer-only отклонён с origin_mismatch.
- Для проверенного .m4s необходима совместная пара Origin + Referer; каждый из них по отдельности был недостаточен.
- authorizations и accepts-controls не требовались в контролируемых сериях init .mp4 и .m4s при наличии необходимого набора Origin/Referer.
- Наблюдения относятся к конкретным URL/сессиям и не являются доказательством универсального поведения всех CDN или всех будущих сессий.

**Обнаруженные проблемы / ограничения:**
- Не проверены другие CDN/сессии, Range/seek через MirageTs и end-to-end playback в Lampa.
- Связь целевого Kinogo-fun Player 2 с изученным AllPlay bundle/API response остаётся не подтверждённой.
- IP-binding не исследовался по решению пользователя.
- Значения подписанных URL и временных заголовков в Git не сохранялись.

**Принятые решения:**
- Не менять исходный код MirageTs на основании только этой матрицы.
- Сохранять различия требований по типам HLS-ресурсов; не задавать один набор заголовков для всех запросов без проверки.
- Продолжить исследование связи целевого Player 2 с фактическим bundle/API response.

**Статус:** ВЫПОЛНЕНО И ПРОВЕРЕНО — матрица заголовков для конкретных .m4s и init .mp4 URL. В ПРОЦЕССЕ — исследование control flow и источника HLS-конфигурации. MirageTs integration — НЕ ВЫПОЛНЕНО.

**Git:** изменения отправлены последовательно в ветку test/kinogo-fun-datavex. Коммиты этапа: 86de136337321da54ce19b1c38ff27cd38f18b9c (DATAVEX_SPIKE.md), 8e5508386b5448ab7d57417ced71e681dfba84f6 (PROJECT_STATUS.md); WORK_LOG.md будет записан следующим коммитом. Итоговый HEAD и сохранность содержимого проверить после записи.

**Следующий шаг:** проверить уже имеющиеся материалы Initiator/HAR для связи целевого Player 2 с AllPlay bundle; при отсутствии данных запросить только URL/имя скрипта-инициатора для /ws/.


## 2026-12-17 — Разбор Datavex cdn.js и уточнение AllPlay control plane

**Цель:** установить назначение WebSocket-каналов Datavex, проверить преобразование /x-en-x/ и уточнить модель получения HLS-конфигурации/stream token в сохранённом AllPlay bundle.

**Выполнено:**
- Повторно проверены README, PROJECT_STATUS, DATAVEX_SPIKE и последние записи WORK_LOG в рабочей ветке.
- PROJECT_CONTEXT.md в ветке отсутствует (GitHub API вернул 404); отсутствие документа не восполнялось предположениями.
- Прочитан сохранённый cdn.js из smersh16/br, SHA 1543480509036f1525b7145440d2e78ce6805be2.
- Проверено декодирование встроенных XOR-строк: stats WS — wss://stats.myangular.life/ws?cdn; default media fallback — wss://ws.getzend.digital/px; HTML override — wss://wsr.getzend.digital/px.
- По исходнику установлено, что /x-en-x/ формируется из часового bucket, пути и query через btoa и замену Base64-алфавита. Уточнено, что O указывает на self.btoa, а не на Date.now.
- Подтверждено, что stats WS отправляет telemetry JSON с project: "cdn"; media fallback WS — отдельный канал, который передаёт url, range, req: "f" и принимает бинарные ответы.
- Прочитана сохранённая HTML 95200.html, SHA 1e0f80a7dae8d29efb2d2bdc991b6a3371c8f792: Datavex/Venom конфигурация с consumerHost=kinogo-fun.tv, consumerId=87938, playerBase Venom и подключением cdn.js/player.js; в HTML не обнаружены hlsSource, pnr, userplay.live.
- Повторно исследован source/app.9c1d61e2.js, SHA e2bb580ed73d29ae2254d2152f97d7626a7f8b29: подтверждены HLS callbacks getStreamToken, waitStreamToken, onInvalidSegment, WS config_update обработка edge_hash/playlist_hash/ttl и telemetry роль /events.

**Изменённые файлы:**
- mods/MirageTs/DATAVEX_SPIKE.md — добавлены разбор URL rewrite, два Datavex WS канала, конфигурация HTML 95200, сопоставление с AllPlay и границы доказательств.
- PROJECT_STATUS.md — обновлены подтверждённые результаты и следующий шаг.
- WORK_LOG.md — добавлена запись текущего этапа.

**Команды и проверки:**
- GitHub API: проверены репозиторий, рабочая ветка, HEAD и содержимое файлов.
- GitHub fetch: прочитаны сохранённые исходники cdn.js, app.9c1d61e2.js, eP_decoded.js, sample_Response, HTML 95200.html.
- Декодирование XOR-строк выполнено локально по алгоритму из исходника.
- После записи все три документа повторно прочитаны через GitHub API; новые разделы обнаружены. HEAD ветки повторно проверен.
- Сборка/тесты не запускались: исходный код MirageTs не изменялся.

**Фактические результаты:**
- stats.myangular.life — Datavex telemetry, не AllPlay token control plane.
- wsr.getzend.digital/px — отдельный media fallback Datavex, его использование в текущей сессии не подтверждено.
- /x-en-x/ — кодированное представление часового bucket + pathname + query; это не источник HLS-конфигурации.
- AllPlay bundle действительно содержит отдельную WS-модель обновления HLS request tokens, но его связь с embed 92642 не установлена.
- /events в изученном AllPlay bundle — telemetry.

**Обнаруженные проблемы / ограничения:**
- PROJECT_CONTEXT.md отсутствует в рабочей ветке.
- Не получен Initiator/script URL для AllPlay /ws/ в целевой сессии 92642.
- Не подтверждено фактическое использование Datavex media fallback.
- Не проверены Range/seek и end-to-end playback через MirageTs/Lampa.

**Принятые решения:**
- Не смешивать Datavex/Venom и AllPlay Player 2.
- Не трактовать stats.myangular.life как канал обновления токенов.
- Не менять код MirageTs до подтверждения bundle целевой сессии и реальной схемы получения конфигурации.
- Не сохранять временные URL, Bearer, session ID и другие значения сессии.

**Статус:** ВЫПОЛНЕНО И ПРОВЕРЕНО — статический анализ сохранённого cdn.js и AllPlay bundle. В ПРОЦЕССЕ — доказательство связи целевого embed 92642 с AllPlay bundle. MirageTs integration — НЕ ВЫПОЛНЕНО.

**Git:** рабочая ветка test/kinogo-fun-datavex. Исходный HEAD: c4b93e380970c82905da66794153c9d69137e9de. Коммиты этапа: 8645235f371206c3034e83fc35804e9ea3821856 (DATAVEX_SPIKE.md), a86ef54357fda6983f48bc6598bb55780034490c (PROJECT_STATUS.md), 7ddfcdbebdb65c9173b745b695385ecda9e3d43d (WORK_LOG.md). Итоговый HEAD проверен: 7ddfcdbebdb65c9173b745b695385ecda9e3d43d.

**Следующий шаг:** получить Initiator/script URL для уже наблюдавшегося /ws/ в сессии embed 92642 либо проверить соответствующую запись HAR. Не повторять HLS и header tests.


## 2026-12-17 — Декодирование заголовков AllPlay manifest HEAD probe

**Цель:** уточнить, как AllPlay bundle применяет Accepts-Controls и Bearer-заголовки, и не смешивать HEAD-проверку manifest URL с GET-загрузкой HLS media.

**Выполнено:**
- Повторно прочитан source/app.9c1d61e2.js из smersh16/br, SHA e2bb580ed73d29ae2254d2152f97d7626a7f8b29.
- Выполнен изолированный запуск только пролога string-table decoder (до webpackChunk), без исполнения player bundle; массив строк успешно восстановлен.
- По локальному wrapper K4 декодированы строки, используемые в методе loadManifest.
- Подтверждены method HEAD, credentials same-origin, redirect follow, mode cors.
- Подтверждено: Accepts-Controls берётся из reloadManifestQuery.getStreamToken(false), с fallback на reloadManifestQuery.query; Authorizations формируется из Bearer + reloadManifestQuery.guard.
- Сопоставлено с ранее проведёнными пользовательскими A/B GET-тестами: эти заголовки не были обязательны на проверенных .m4s и init .mp4 при наличии соответствующего Origin/Referer.

**Изменённые файлы:**
- mods/MirageTs/DATAVEX_SPIKE.md — добавлена точная семантика заголовков для HEAD probe и ограничения применимости.
- PROJECT_STATUS.md — добавлено уточнение в текущее состояние.
- WORK_LOG.md — добавлена запись этапа и исправляется точность предыдущего Git HEAD в журнале.

**Команды и проверки:**
- GitHub API: перед изменением прочитаны все три документа и проверена ветка.
- Статический анализ bundle; изолированный decoder не выполнял webpack/player код.
- После записи все три документа повторно прочитать и проверить HEAD.
- Сборка и тесты не запускались: исходный код MirageTs не менялся.

**Фактические результаты:**
- AllPlay loadManifest использует HEAD probe с Accepts-Controls и Authorizations, сформированными из полей runtime config.
- Эти сведения не устанавливают обязательность заголовков для GET сегментов или плейлистов.
- В доступном наборе файлов не найден HAR/Initiator, связывающий AllPlay bundle с embed 92642.
- Backend endpoint для сохранённого sample_Response остаётся неустановленным; строковые константы из string table без подтверждённого callsite не интерпретируются как endpoint.

**Обнаруженные проблемы / ограничения:**
- Нет сетевого HAR/Initiator целевой страницы 92642 в сохранённых артефактах.
- Точная связь bundle с текущей страницей и endpoint конфигурации не подтверждены.
- Range/seek и E2E playback MirageTs не проверялись.

**Принятые решения:**
- Не переносить HEAD-набор заголовков на GET media автоматически.
- Не менять MirageTs до получения сетевой цепочки целевого Player 2.
- Не назначать API-роль доменам/путям из одной только string table.

**Статус:** ВЫПОЛНЕНО И ПРОВЕРЕНО — декодирован конкретный HEAD probe в AllPlay bundle. В ПРОЦЕССЕ — идентификация bundle и backend response целевого embed 92642. MirageTs integration — НЕ ВЫПОЛНЕНО.

**Git:** рабочая ветка test/kinogo-fun-datavex. HEAD до этого этапа: 89882734f3d3c8a02dc3f750dca7d45f1747f11f. Предыдущая запись WORK_LOG называла итогом 7ddfcdb..., однако сам WORK_LOG был затем изменён отдельным коммитом 89882734...; поэтому HEAD перед текущим этапом — 89882734... Коммиты текущего этапа и конечный HEAD указать после повторной проверки.

**Следующий шаг:** получить Initiator/script URL для AllPlay /ws/ в embed 92642 или соответствующий HAR; без этого не утверждать, что найденный bundle относится к целевому Player 2.


**Уточнение Git после записи этого этапа:** документы повторно прочитаны через GitHub API; подтверждены коммиты b94759bf209a690144fb17a8eb04b100fcd4a522 (DATAVEX_SPIKE.md), 18a4c26220771b207500f6471023d00ab514b1f3 (PROJECT_STATUS.md), 8edb14ccf71743b71955fdf094e4ce45ce44b416 (WORK_LOG.md). HEAD ветки после этой записи был 8edb14ccf71743b71955fdf094e4ce45ce44b416. Последующая фиксация этой строки в WORK_LOG создаёт ещё один коммит; итоговый HEAD — SHA коммита следующей записи, проверенный отдельно.


## 2026-12-17 — Разбор HTML fileList и сопоставление AllPlay API ID

**Цель:** установить источник списка переводов в Player 2 и определить, что означает ID в пути POST `/bnsi/movies/{id}`.

**Выполнено:**
- Изучен предоставленный пользователем HTML целевой страницы Player.
- Найдены inline-структуры `fileList.active`, `fileList.all`, `translationList`, `movie`, `userParam` и UI selector `data-select="translationType1"`.
- Для активного сезона 6, серии 4 подтверждён активный вариант HDrezka Studio: file ID `1883410`, `id_translation=85`.
- Для той же серии виден вариант LE-Production: file ID `1882585`, `id_translation=241`.
- Сопоставлены эти file ID с ранее наблюдавшимися POST URL `/bnsi/movies/1883410` и `/bnsi/movies/1882585`.
- Разделены file ID, translation ID/UI key и `hlsSource[].audioId`; прежняя трактовка API ID как ID отдельной аудиодорожки отмечена как неподтверждённая.

**Изменённые файлы:**
- `mods/MirageTs/DATAVEX_SPIKE.md` — добавлены структура fileList, соответствие ID, различие идентификаторов, границы доказательств.
- `PROJECT_STATUS.md` — обновлены результаты и следующий шаг.
- `WORK_LOG.md` — добавлена запись текущего этапа.

**Команды и проверки:**
- GitHub API: проверена ветка `test/kinogo-fun-datavex`; HEAD перед изменением подтверждён как `196e0842ebbb650a8e9efc6b2dd718bb262e1456`.
- Перед записью повторно прочитаны все три документа из рабочей ветки.
- HTML анализировался по предоставленному в чате содержимому; большой объект `fileList` в сообщении частично сокращён многоточием, поэтому фиксируются только видимые записи.
- После каждого последовательного обновления документы будут повторно прочитаны, HEAD ветки проверен.
- Сборка и тесты не запускались: исходный код MirageTs не менялся.

**Фактические результаты:**
- Для видимых записей сезона 6, серии 4 API IDs 1883410 и 1882585 соответствуют HDrezka Studio и LE-Production.
- `translationList` содержит ID переводов, не file IDs.
- `hlsSource[].audioId` — независимое поле; одинаковое значение в двух Response не позволяет приравнять его к ID API URL.

**Обнаруженные проблемы:**
- Не исследован JS handler `translationType1` и точный callsite POST.
- Не доказана связь между изменением API ID и переключением аудиодорожки; HTML указывает на переключение перевода/файла.
- Не проверены сборка, Range/seek и end-to-end playback MirageTs.

**Принятые решения:**
- Не трактовать `/bnsi/movies/{id}` как ID аудиодорожки без подтверждения callsite.
- Не менять код MirageTs до завершения исследования обработчика и API flow.
- Не сохранять сессионные токены, loadId, refToken и подписанные URL.

**Статус:** ВЫПОЛНЕНО И ПРОВЕРЕНО — сопоставление двух file ID с вариантами перевода по HTML и сетевым наблюдениям. В ПРОЦЕССЕ — анализ JS handler. MirageTs integration — НЕ ВЫПОЛНЕНО.

**Git:** рабочая ветка `test/kinogo-fun-datavex`; HEAD до этапа `196e0842ebbb650a8e9efc6b2dd718bb262e1456`. Коммиты каждого документа и итоговый HEAD будут указаны после последовательной записи и проверки.

**Следующий шаг:** исследовать в `app.9c1d61e2.js` обработчик `translationType1`, lookup в `fileList.all` и формирование POST `/bnsi/movies/{id}`.


**Уточнение Git после записи и повторной проверки:**  
- `mods/MirageTs/DATAVEX_SPIKE.md`: коммит `05e146a57bff75630fe117e69d3afb1b8d7469bd`; актуальный blob SHA `a24b3cc6167408bc513a43a02b54c403faebddfa`.  
- `PROJECT_STATUS.md`: коммит `b58566a5ce61ba4fd2682439566190d19e7b1fec`; актуальный blob SHA `4cd6044de8da3fca421a8c0d26187a2e03ba23a7`.  
- `WORK_LOG.md`: коммит с записью этапа `b2dd4a28ff53c699f9ed4e307ac76062372a78bf`; актуальный blob SHA до этой уточняющей записи `37d8555e6288100cfc535781226292eeba042483`.  
- Каждый документ повторно прочитан из GitHub после записи; добавленные разделы присутствуют. Текущий HEAD ветки на момент проверки: `b2dd4a28ff53c699f9ed4e307ac76062372a78bf`. После этой уточняющей записи HEAD изменится; итоговый SHA фиксируется ниже.


## 2026-12-17 — Разбор translationType1, bJ/bF и аудио-событий AllPlay

Цель: восстановить точный JS flow от выбора перевода до POST /bnsi/movies/{id} и отделить его от выбора аудиодорожки.

Выполнено:
- Повторно получен из GitHub smersh16/br/source/app.9c1d61e2.js, blob SHA e2bb580ed73d29ae2254d2152f97d7626a7f8b29.
- Изолированно восстановлена строковая таблица обфусцированного bundle; весь webpack/player bundle не исполнялся.
- Разобран handler translationType1: ключ выбора записывается в bV.translation, выполняется lookup fileList.all[season][episode][translationKey], затем вызывается bJ(entry.id).
- Разобраны episodeType1 и bH: при смене серии список переводов строится по map записей, UI key составляется как t + id_translation, выбранная запись приводит к вызову bJ(entry.id).
- Разобрана функция bJ/bF: POST URL строится из /bnsi, /movies/ (либо /trailers/ для trailer) и file ID.
- Декодированы источники form fields: token, av1, autoplay, _ref, lid; audio и subtitle добавляются только при truthy втором аргументе.
- Найдена таймерная ветка: при достижении rb.time выполняется bJ(b8.id, true, true), поэтому в таком запросе добавляются audio/subtitle.
- Разобрана успешная ветка ответа: проверка pnr/pnk, установка WS/token callbacks и обновление fileList.active.
- Проверен аудио-код: setAudioMenu формирует аудиоменю; player.on("audiochange", ...) передаёт аудиометаданные в eL, не вызывая bJ.

Изменённые файлы:
- mods/MirageTs/DATAVEX_SPIKE.md — добавлены точные handler/API details, различие translation и audio, таймерное обновление и ограничения.
- PROJECT_STATUS.md — обновлён статус JS flow и оставшаяся неопределённость.
- WORK_LOG.md — добавлена запись исследования.

Команды и проверки:
- GitHub API: перед изменением проверены ветка и HEAD test/kinogo-fun-datavex.
- Перед записью повторно прочитаны все три документа.
- Исходник app.9c1d61e2.js получен повторно; SHA совпал с ранее сохранённым артефактом.
- Строковая таблица и decoder анализировались локально в изолированном контексте; webpack/player runtime не запускался.
- После записи документы будут повторно прочитаны, HEAD ветки проверен.
- Сборка/тесты не запускались: исходный код MirageTs не менялся.

Фактические результаты:
- Выбор translation/file entry напрямую инициирует backend config POST с entry.id.
- Базовый Payload и условные audio/subtitle поля объясняют различия наблюдавшихся запросов.
- Прямого вызова POST из audiochange listener в исследованном bundle нет.
- Причина конкретного POST, замеченного одновременно со сменой аудио, без Initiator/call stack остаётся неустановленной.

Обнаруженные проблемы:
- Не сопоставлен Initiator конкретного запроса, замеченного при смене аудио.
- Не проверены сборка, Range/seek и end-to-end playback MirageTs.

Принятые решения:
- Не отождествлять перевод/файл с HLS audio track.
- Не объяснять конкретный POST только временным совпадением с audiochange.
- Не менять MirageTs до отдельного решения об интеграции.
- Не сохранять временные токены, Borth и подписанные URL.

Статус: ВЫПОЛНЕНО И ПРОВЕРЕНО — статический разбор handler и POST flow. В ПРОЦЕССЕ — причинная атрибуция конкретного запроса при смене аудио. MirageTs integration — НЕ ВЫПОЛНЕНО.

Следующий шаг: получить Initiator/call stack именно для POST, который наблюдается при переключении аудиодорожки, и сопоставить его с известными вызовами bJ или иным handler.


Git verification after the current research write:
- DATAVEX_SPIKE.md commit: 089cfcc5cac48ec4cd65350b19f5e5de1a13087f; blob: 58106984814722bd82ee97568280517f90d5eee6.
- PROJECT_STATUS.md commit: dfcc0299e44ca290a2f987c8d9eb4e87635bdc5e; blob: b879b54e0043d81fb932b9ab393b2a53dfc2f997.
- WORK_LOG.md commit containing the research record: 3188af5e8f660f0f21337d82ad10abc9c447c0cd; blob before this hash note: 528a637ddd512f613ef7d411eef57836b685b115.
- All three files were fetched again after update and the new section was found. Branch HEAD at verification: 3188af5e8f660f0f21337d82ad10abc9c447c0cd. This note creates the next WORK_LOG commit; verify the final HEAD after writing.


## 2026-12-18 — Анализ audiochange и синхронизации через AllPlay WebSocket

Цель:
Установить, куда ведёт событие `audiochange` в AllPlay bundle и связано ли оно напрямую с POST `/bnsi/movies/{id}`.

Выполнено:
- Повторно проверен приватный исследовательский репозиторий `smersh16/br`; основная ветка `main` на момент анализа: `e51170441c50113be439605aee31547fd153905b`.
- Повторно загружен `source/app.9c1d61e2.js`; blob SHA `e2bb580ed73d29ae2254d2152f97d7626a7f8b29`.
- Проверен обработчик `player.on("audiochange")`: он определяет текущую запись в `_wsHlsSource` и передаёт качество и `audioId` в `eL`.
- Проверен аналогичный `qualitychange` handler: он также использует `eL`.
- Проверена функция `eL`: она сохраняет текущую пару quality/audioId в состоянии WS-клиента и инициирует/ожидает отправку события через `eb`.
- Проверена функция `eb`: формирует JSON-сообщение с type, current_time, resolution, track_id, speed, subtitle и ts; при открытом WebSocket отправляет его через `send()`.
- Сопоставлено с ранее разобранным `translationType1`: выбор перевода/file entry вызывает `bJ(entry.id)`, который отправляет POST на `/bnsi/movies/{id}`. Прямого вызова `bJ` из `audiochange` не обнаружено.
- Сохранено различие между клиентской WS-синхронизацией выбранного аудио/качества и POST, загружающим конфигурацию файла/перевода.

Изменённые файлы:
- `mods/MirageTs/DATAVEX_SPIKE.md` — добавлены цепочка audiochange → eL → eb → WebSocket, аналогичный qualitychange и границы доказательств.
- `PROJECT_STATUS.md` — добавлен подтверждённый WS flow и текущие неизвестные.
- `WORK_LOG.md` — добавлена эта запись.

Команды и проверки:
- GitHub API: проверены репозитории `smersh16/br` и `smersh16/lampac-tizen-mods`, ветки `main` и `test/kinogo-fun-datavex`.
- Перед обновлением прочитаны текущие версии документов и их blob SHA.
- Исходный JS получен из `smersh16/br` повторно; SHA совпал с ранее исследованным bundle.
- После последовательной записи требуется повторно прочитать все три документа и проверить итоговый HEAD ветки.
- Сборка и тесты не запускались: исходный код MirageTs не изменялся.

Фактические результаты:
- Смена аудио вызывает клиентскую синхронизацию пары quality/audioId по WebSocket.
- `audiochange` напрямую не вызывает `bJ`/POST `/bnsi/movies/{id}` в исследованном коде.
- Ранее полученный Call Stack конкретного POST указывает на `translationType1 → bJ`; причина вызова `translationType1` в момент смены аудио всё ещё не установлена.

Обнаруженные проблемы и ограничения:
- Не декодировано семантическое имя конкретного обфусцированного event type.
- Серверная обработка WS state message не исследована.
- Нет runtime сопоставления конкретного пользовательского действия с WS frame и POST initiator.

Принятые решения:
- Не объединять WS audiochange flow и POST translation/config flow.
- Не менять MirageTs до отдельного решения об интеграции.
- Продолжать использовать `smersh16/br` как первичный репозиторий исходных скриптов и артефактов; не запрашивать у пользователя повторно фрагменты, уже доступные в нём.
- Не сохранять токены, session IDs, подписанные URL и иные временные параметры.

Статус:
- ВЫПОЛНЕНО И ПРОВЕРЕНО — статическая цепочка audiochange → eL → eb → WebSocket.
- В ПРОЦЕССЕ — причинная атрибуция конкретного POST, замеченного во время смены аудио.
- НЕ ВЫПОЛНЕНО — интеграция Kinogo-fun в MirageTs.

Git:
- Основной репозиторий: `smersh16/lampac-tizen-mods`.
- Ветка: `test/kinogo-fun-datavex`.
- SHA коммитов и итоговый HEAD фиксируются после повторной проверки всех документов.
- В `smersh16/br` изменений не вносилось.

Следующий шаг:
Если необходимо объяснить конкретный POST при переключении аудио, исследовать причину запуска `translationType1` в этой операции. Не повторять уже подтверждённую цепочку audiochange → WS и не менять MirageTs без согласования.


Git verification after the 2026-12-18 documentation update:
- `mods/MirageTs/DATAVEX_SPIKE.md`: commit `b5728eccf5b012faf4e9fb3a4bc60e8bd6a9a3fc`; blob `74b9bd0c83e67a9cbb7ff36212df0ada3b4aa605`.
- `PROJECT_STATUS.md`: commit `266da6ae0ddf6a18cdbd83fd4464bedaf0c0292c`; blob `23750ffc2bf42e45cec98fa4aad4753b827e2b67`.
- `WORK_LOG.md`: commit `35e8dbd9bd93f534469354bb5cfaeb82dcef3efb`; blob `aa1d313ccce3e75a13aeb2f9a9cf4cbf3d27a601`.
- All three files were fetched again after writing; the new audiochange/WebSocket section was present in each.
- Branch HEAD after the three writes: `35e8dbd9bd93f534469354bb5cfaeb82dcef3efb`. This verification note is a subsequent WORK_LOG update; verify the final HEAD after writing it.


## 2026-12-18 — Проверка входящих AllPlay WebSocket-сообщений

Цель:
Проверить, может ли входящий AllPlay WebSocket frame вызвать `translationType1` или POST `/bnsi/movies/{id}`.

Выполнено:
- Повторно проверен HEAD `smersh16/br/main`: `e51170441c50113be439605aee31547fd153905b`.
- Получен исходник `source/app.9c1d61e2.js`, blob SHA `e2bb580ed73d29ae2254d2152f97d7626a7f8b29`.
- Получен декодированный фрагмент WS-клиента `source/eP_decoded.js`, blob SHA `07b270f702488fde737d0f35b1f05a1d716b8a9b`.
- Проверен `eP.onmessage`: JSON разбирается; обрабатывается `config_update` при наличии `edge_hash`; обновляются edge/playlist hash, TTL и внутренние счётчики; вызывается ожидающий callback `jX(jq)`.
- Прослежен callback `jX`: он устанавливается внутри `eL` для разрешения ожидающего Promise после получения обновлённого edge hash. Вызова `translationType1` или `bJ` в этом маршруте нет.
- Проверен UI click dispatcher селекторов: выбранная функция извлекается из handler map по типу селектора и вызывается с выбранным значением; в map есть `translationType1`.

Изменённые файлы:
- `mods/MirageTs/DATAVEX_SPIKE.md` — дополнен разбор входящего WS flow и UI dispatcher.
- `PROJECT_STATUS.md` — отражён новый подтверждённый результат и оставшаяся неопределённость.
- `WORK_LOG.md` — добавлена запись данного этапа.

Проверки:
- GitHub branch refs и исходные файлы перечитаны перед записью; SHA источников зафиксированы выше.
- Сборка и тесты не запускались, так как код MirageTs не менялся.
- После обновления документы и итоговый HEAD должны быть перечитаны для проверки.

Фактические результаты:
- Входящий WS `config_update` обновляет состояние конфигурации/edge hash и разрешает ожидающий Promise в `eL`.
- В исследованном WS handler нет прямого перехода к `translationType1`, `bJ` или POST.
- UI click dispatcher является отдельным путём к `translationType1`, но причина конкретного пользовательского POST не доказана.

Обнаруженные проблемы и ограничения:
- Не установлена причина запуска `translationType1` в момент пользовательской смены аудио.
- Не исследована серверная обработка WS-сообщений.
- Runtime correlation между действием, WS frames и POST отсутствует.

Принятые решения:
- Не объединять WS config/token refresh flow и перевод/file selection flow.
- Не менять код MirageTs без отдельного согласования.
- Не сохранять токены, session IDs и opaque значения.

Статус:
- ВЫПОЛНЕНО И ПРОВЕРЕНО — статический разбор входящего WS `config_update` и callback `eL → jX`.
- В ПРОЦЕССЕ — причинная атрибуция конкретного POST.

Следующий шаг:
Если требуется закрыть причинную атрибуцию, нужен runtime Initiator/call stack конкретного POST и сопоставление его с UI click dispatcher/другими callers `bJ`; повторный разбор WS handler не требуется.


## 2026-12-18 — Трассировка audiochange, WS reconnect и альтернативных bJ callers

Цель:
Установить, может ли смена аудио через WebSocket косвенно привести к POST /bnsi/movies/{id}, и перечислить независимые источники вызова POST loader.

Выполнено:
- Повторно проверены HEAD и blob SHA исходника smersh16/br/source/app.9c1d61e2.js.
- Прослежен eL(quality, audioId): изменение пары обновляет состояние, устанавливает callback ожидания WS config и вызывает eb для отправки state message.
- Прослежен ey(): сброс/закрытие WS и повторная инициализация control channel; вызова bJ нет.
- Проверен callback invalid segment: вызывает ey(), не POST loader.
- Проверены player handlers audiochange, qualitychange, seeked, playing, pause, hlsterminated и invalid-segment: это WS state/telemetry/reconnect path; вызов bJ из этой цепочки не найден.
- Повторно перечислены независимые bJ callers: выбор серии/эпизода, UI handlers translationMovieType/translationMovie/translationType1/episodeType2, одноразовое событие #player и interval refresh.
- В interval refresh rb.time сохраняется в b9; после наступления времени, при !bM и допустимом счётчике bP, вызывается bJ(fileList.active.id, false, false). После успешного ответа счётчик сбрасывается и срок берётся из нового ответа.

Изменённые файлы:
- mods/MirageTs/DATAVEX_SPIKE.md — дополнена трассировка WS reconnect и перечень POST callers.
- PROJECT_STATUS.md — отражено отсутствие прямого audiochange→POST пути и наличие независимого timer caller.
- WORK_LOG.md — добавлена запись этапа.

Проверки:
- Исходный JS и проектные документы получены из актуальной ветки перед записью.
- После обновления документы и итоговый HEAD должны быть перечитаны.
- Сборка/тесты не запускались: производственный код не менялся.

Фактические результаты:
- audiochange → eL → eb/WebSocket и WS reconnect helper ey не вызывают bJ в изученном коде.
- Независимый timer caller bJ(fileList.active.id, false, false) подтверждён.
- Таймер является кандидатом на совпадение по времени, но конкретный сетевой запрос ему не приписан.

Обнаруженные проблемы:
- Не хватает runtime Initiator/Call Stack конкретного POST.
- Точная семантика rb.time со стороны сервера не установлена.

Принятые решения:
- Считать WS audio state и backend file-config refresh отдельными механизмами.
- Не менять MirageTs без согласования.
- Не сохранять токены/session IDs/opaque values.

Статус:
- ВЫПОЛНЕНО И ПРОВЕРЕНО — статическая трассировка audiochange → WS/reconnect и обнаружение независимого timer POST caller.
- В ПРОЦЕССЕ — runtime атрибуция конкретного POST.

Следующий шаг:
Нужен Call Stack/Initiator конкретного POST при переключении аудио; особенно важно отличить timer callback от UI selector/lifecycle caller. Не требуется повторять анализ WS handler.


## 2026-12-18 — Аудит текущего MirageTs против AllPlay Player 2

**Цель:** сопоставить актуальную реализацию MirageTs с фактическим AllPlay bundle и определить конкретный минимальный участок исправления.

**Выполнено:**
- Проверены репозиторий, рабочая ветка и HEAD `test/kinogo-fun-datavex`: `f5b3df44faab209a45a5b7a50d25da90d05154c4`.
- Прочитаны README, PROJECT_STATUS, WORK_LOG, DATAVEX_SPIKE, README модуля и исходники `Controller.cs`, `ModuleConf.cs`, `ModInit.cs`, `Remux.cs`.
- Проверен актуальный `smersh16/br/main`: HEAD `b22ceb53a8553feb71b0dc04079e6aeeddc4452`; получен `mirage/app.56333d54.js`, blob `f865ec626c855eeaf238e1ca28ffad8ac129602e`, длина 802026 символов.
- Подтверждено наличие в актуальном bundle AllPlay HLS/token/WebSocket flow, `audiochange`/`qualitychange`, POST `/bnsi/movies/{id}` и статистического `/stat`.
- Прослежено текущее кеширование: response handler выбирает ресурсы по расширению URL и записывает тело под `Path.GetFileName(AbsolutePath)`; локальные маршруты и playlist rewrite также используют basename.
- Сопоставлено с сохранённым `source/sample_Response`: у подписанных HLS URL общий basename `master.m3u8` при разных opaque path; конфигурация включает несколько дорожек/качеств и альтернативные CDN.
- Проверены сохранённые HLS-наблюдения: child playlist `index-f1-v1-a1.m3u8`, init MP4 и media `.m4s`; эти расширения текущий код распознаёт.
- Проверен GitHub Actions run #118 для исходного HEAD: `success`.

**Изменённые файлы:**
- `mods/MirageTs/DATAVEX_SPIKE.md` — добавлены результаты аудита, ограничения и предлагаемое направление исправления.
- `PROJECT_STATUS.md` — обновлены подтверждённый статус и следующий шаг.
- `WORK_LOG.md` — добавлена запись аудита.

**Фактические результаты:**
- Уже реализованный Playwright flow сохраняет браузерную среду AllPlay, в которой работают upstream headers и WebSocket token refresh.
- Основной подтверждённый дефект архитектуры кеша: basename не является уникальным ключом для подписанных upstream ресурсов; разные URI могут перезаписывать один cache file.
- URL без расширения не распознаётся текущим media capture, поскольку классификация по Content-Type отсутствует.
- `/stat` — telemetry; нет оснований считать его источником HLS URL или token refresh.
- Само по себе наличие этого дефекта ещё не подтверждает, что он является единственной причиной конкретного playback failure.

**Обнаруженные проблемы / ограничения:**
- Нет runtime end-to-end проверки MirageTs на целевом устройстве.
- Не проверены Range/seek, смена качества и аудио через локальный прокси.
- Для конкретного opaque URL без расширения не сопоставлен Content-Type.
- Сохранённый `sample_Response` не приравнивается автоматически к конкретной текущей сессии.

**Принятые решения:**
- Не переписывать AllPlay WebSocket и не имитировать `/stat`: использовать существующий Playwright context, пока он обеспечивает token refresh.
- Не сохранять токены, session IDs, подписанные URL или query-параметры.
- Для исправления рассматривать in-memory URL-to-resource mapping, MIME-aware capture и HLS URI rewriting вместо простого добавления расширений.
- Исходный код MirageTs в этом этапе не менялся; реализация mapper требует отдельного согласования.

**Статус:** ВЫПОЛНЕНО И ПРОВЕРЕНО — аудит текущего кода и подтверждение cache identity gap. В ПРОЦЕССЕ — согласование минимального изменения. НЕ ВЫПОЛНЕНО — исправление и runtime playback validation.

**Git до записи:** ветка `test/kinogo-fun-datavex`, HEAD `f5b3df44faab209a45a5b7a50d25da90d05154c4`. Сборка исходного HEAD: GitHub Actions run `50226206965`, success.
**Следующий шаг:** после согласования заменить basename-based cache на in-memory URL identity mapping и переписывать HLS URI в локальные IDs; затем проверить build, Range/seek и playback на Tizen.


## 2026-12-18 — Реализация URL identity mapping MirageTs в отдельной ветке

**Цель:** заменить basename-based cache на отображение полного upstream URI к локальному непрозрачному resource ID, сохранив текущую интеграцию AllPlay/Playwright.

**Git до изменений:** test/kinogo-fun-datavex HEAD d2bb1ae03030f3417e43923f6ea740c202dccf0d.
**Новая ветка:** fix/miragets-resource-mapping.

**Выполнено:**
- Добавлен mods/MirageTs/ResourceCache.cs: SHA-256 ID из абсолютного URI; query учитывается в identity, fragment исключается; upstream URI не попадает в локальный endpoint.
- В Controller.cs заменено сохранение по basename на resource map и cache-файлы по ID.
- Захват HLS/media ответов использует MIME и расширение URL; для opaque URL добавлено распознавание HLS/TS/ISO-BMFF по содержимому, включая fMP4 fragments с MIME video/mp4.
- Убрана фиксированная ссылка на master.m3u8; root manifest выдаётся по вычисленному resource ID.
- Trans/TsTrans работают по resource ID.
- Переписываются URI-строки и URI-атрибуты HLS с разрешением relative URI относительно исходного playlist URL.
- Сохранён TS remux для поддерживаемого fMP4; неподдерживаемые encrypted/byterange playlist направляются на byte-preserving endpoint.
- Не менялись lookup/API, POST /movies/{id}, Playwright browser context и WebSocket token refresh.

**Изменённые файлы:**
- mods/MirageTs/Controller.cs
- mods/MirageTs/ResourceCache.cs
- mods/MirageTs/DATAVEX_SPIKE.md
- PROJECT_STATUS.md
- WORK_LOG.md
- mods/MirageTs/README.md

**Проверки:**
- GitHub Actions #132, SHA 806b0edd679a3669f552f46bd2b59cf3243cbd20: success.
- После #132 внесены уточнения opaque fragmented MP4 sniffing и регистрации root manifest; CI на итоговый HEAD на момент записи ещё выполняется.
- Промежуточные compile errors из-за #endregion и отсутствующего HeightOf зафиксированы, исправлены; #132 подтвердил успешную сборку с этими исправлениями.
- #region/#endregion в актуальном Controller.cs сбалансированы.

**Фактические результаты:** базовая версия URL mapper компилируется. Это подтверждает сборку, но не работоспособность потока в браузере или на телевизоре.

**Обнаруженные ограничения:**
- Range/Content-Range и HLS BYTERANGE не реализованы как полноценное объединение частичных upstream ответов.
- Нет end-to-end playback/seek/audio/quality runtime теста.
- Opaque response sniffing ещё не сопоставлен с реальным MIME/body в пользовательской сессии.

**Принятые решения:**
- Не переносить WebSocket token refresh в MirageTs.
- Не логировать upstream URL/query и не сохранять сессионные значения.
- Не мержить ветку в основную до успешного CI актуального HEAD и runtime тестов.

**Статус:** В ПРОЦЕССЕ — код внесён в отдельную ветку; базовая CI сборка #132 успешна; итоговый CI и runtime проверки ожидаются.

**Следующий шаг:** дождаться итогового CI, затем проверить на Tizen master/child playlist, segment capture, seek, смену audio/quality; отдельно определить необходимость полноценной поддержки byte ranges.


## 2026-12-18 — Диагностика локальных HLS-запросов MirageTs

Цель:
Получить причинную последовательность событий при отсутствии воспроизведения: upstream HTTP response → cache registration/save → pause исходного Player → запрос локального resource ID → cache wait/seek → HTTP-результат Trans/TsTrans.

Проверка перед изменением:
- Ветка: `fix/miragets-resource-mapping`.
- Исходные файлы перечитаны из GitHub непосредственно перед правкой.
- В `Controller.cs` уже существовали базовые `Diag`/ `DiagException` и отдельные сообщения для захвата сети и ожидания кеша. Новые сообщения дополняют их, а не дублируют всю трассировку.
- `manifest.json` уже включает `ResourceCache.cs`; менять manifest не потребовалось.

Выполнено:
- В `WaitCacheFile` добавлены отдельные результаты unknown resource ID, cache hit/miss, elapsed, bytes, timeout и число seek attempts.
- Добавлена диагностика решения о seek: отправка или пропуск с безопасными числовыми параметрами; исключение отправки теперь не теряется молча.
- В `Trans` и `TsTrans` добавлены входящие resource IDs и фактические исходы 200/404/502 с причинами, MIME, объёмом данных и наличием Range-заголовка.
- Для TS remux добавлены причины отсутствия init segment, ошибки чтения и ошибки remux, а также объём входа/выхода.
- В обработчике Playwright Response неуспешные HTTP-ответы HLS/media-кандидатов теперь фиксируются как `network-response`; успешный capture flow не менялся.
- Добавлены сообщения о запросе и результате pause после первого media segment.
- README дополнен инструкцией временно включить `debug: true` и перечнем диагностических событий.

Изменённые файлы:
- `mods/MirageTs/Controller.cs`
- `mods/MirageTs/README.md`
- `WORK_LOG.md`
- `PROJECT_STATUS.md`

Проверки:
- GitHub исходники и SHA blob перечитаны перед изменениями.
- Изменения внесены в текущую feature branch отдельными последовательными GitHub commits; история основной ветки не переписывалась.
- Локальная сборка в этой среде не запускалась.
- GitHub Actions для итогового commit ещё требуется проверить.
- Runtime playback на Tizen не запускался; диагностическая правка не подтверждает исправление воспроизведения.

Ограничения:
- Playwright RequestFailed (сетевые ошибки без HTTP response) пока отдельно не трассируется.
- Полноценная обработка HTTP Range/BYTERANGE не добавлялась.
- Поведение AllPlay, pause, seek, таймауты и маршруты не менялись.

Принятые решения:
- Не менять механизм получения upstream ресурсов до анализа фактических логов.
- Не выводить query string, signed URL, cookies, token и другие сессионные данные.
- Не считать отсутствие playback исправленным до runtime проверки.

Статус:
- ВЫПОЛНЕНО, НО НЕ ПРОВЕРЕНО — диагностические изменения внесены в GitHub; compile/CI ещё ожидается.
- В ПРОЦЕССЕ — сборка итогового commit и сбор логов с Lampac.
- НЕ ВЫПОЛНЕНО — подтверждение воспроизведения на Tizen.

Кодовые commits:
- `c2317dbcfdd604a6b924b3a3d3e2510d489982fd` — локальные cache wait и upstream response diagnostics.
- `e5ab23597bd3db99ed2195b3c5da6dee7a4fb736` — TS remux outcome diagnostics.

Следующий шаг:
Проверить GitHub Actions для итогового HEAD. После успешной сборки пользователь включает debug, воспроизводит один проблемный поток и передаёт только относящиеся к запуску строки `[Mirage]`, предварительно удалив любые секретные данные.


**Дополнение по защите диагностических данных (2026-12-18):**
- При финальной проверке обнаружено, что прежний `SafeEndpoint` скрывал query string, но оставлял полный path. Для подписанных opaque URL это недостаточно.
- `SafeEndpoint` изменён: в диагностике теперь остаются только scheme, host и расширение ресурса; весь path заменяется на `[path-redacted]`. При ошибке разбора выводится фиксированное `[endpoint-redacted]`.
- Дополнительный commit: `2b6946af1d4655f22ec48cb79d0ee916f7854dae`.
- Проверка CI для финального commit после этого дополнения обязательна; предыдущий run относится к более раннему состоянию Controller.cs.


## 2026-12-18 — Сквозная диагностика запуска воспроизведения MirageTs

Цель:
Определить в одном воспроизведении, почему Lampa не вызывает /lite/mirage/video: неверная ветка Index, пустой/неверный EpisodeTpl, неверный ответ ContentTpl, отсутствие клиентского вызова, либо дальнейший отказ Playwright/AllPlay/HLS.

Проверка перед изменением:
- Репозиторий smersh16/lampac-tizen-mods, ветка fix/miragets-resource-mapping.
- HEAD до изменения: b9891c1079caccded020c452244e8eb69c0e6826.
- Перечитаны Controller.cs, ResourceCache.cs, ModuleConf.cs, ModInit.cs, README.md, PROJECT_STATUS.md, WORK_LOG.md.
- Проверен smersh16/br/main, HEAD b22ceb53a8553feb71b0dc04079e6aeeddc4452.
- Изучены Lampac EpisodeTpl и ContentTpl: DTO содержит method/url/stream; ContentTpl выдаёт JSON или HTML и возвращает ошибку для пустого шаблона.

Изменения:
- Добавлены безопасные входные параметры Index, имена query-параметров, serial/season/translation и решение WAF.
- Добавлены причины пустого search/iframe, время выполнения search/iframe и структура frame.all.
- Добавлены выбранная ветка разбора, season key/type, количество голосов, выбранный перевод, обработанные/совпавшие/добавленные записи и сведения о первом DTO.
- Все шаблоны Index проходят через ContentTplDiagnostic: тип/пустота шаблона, режим запроса, ActionResult, HTTP status и Content-Type.
- Добавлен ранний лог Video до WAF.
- Playwright теперь фиксирует релевантные request/request-failed, ошибки JS/console, main-frame navigation и открытие WS.
- POST /movies/: логируются endpoint mapping, status, content type и только структура JSON; тело запроса/ответа не выводится.
- Добавлена диагностика iframe response, media candidate rejection, resource registration failure, captured resources и агрегатных счётчиков при timeout.
- Добавлен лог начала GotoAsync; фактическое завершение навигации отслеживается через FrameNavigated, RequestFailed и PageError. Вызов GotoAsync сохранён без изменения.
- Ошибки и сообщения консоли очищаются от URL и известных секретных полей; длинные opaque values редактируются.

Изменённые файлы:
- mods/MirageTs/Controller.cs
- mods/MirageTs/README.md
- PROJECT_STATUS.md
- WORK_LOG.md

Проверки:
- Все точки текстовых изменений проверены на уникальность в исходном Controller.cs.
- Статические проверки структуры изменений выполнены.
- Компиляция и GitHub Actions ожидаются после коммита.
- Runtime playback на Tizen не запускался.

Фактические результаты:
- Пользователь подтвердил отсутствие серверных запросов к /lite/mirage/video и /lite/mirage/video.m3u8.
- До изменения логов причина не установлена; новая трассировка должна показать, вернул ли сервер непустой EpisodeTpl с method=call и корректными url/stream.

Ограничения:
- Сервер не может наблюдать внутренний callback Lampa после получения ответа. Если сервер зафиксирует корректный DTO и Content-Type, но Video не появится, следующий артефакт — фактический ответ /lite/mirage?s=... на стороне клиента (JSON/HTML) и состояние выбранного элемента.
- Playwright events появляются только после входа в Video action.

Статус:
- ВЫПОЛНЕНО, НО НЕ ПРОВЕРЕНО — диагностические изменения подготовлены; CI ожидается.
- В ПРОЦЕССЕ — проверка CI.
- НЕ ВЫПОЛНЕНО — подтверждение воспроизведения на Tizen.

Git:
- Ветка fix/miragets-resource-mapping.
- Родительский HEAD b9891c1079caccded020c452244e8eb69c0e6826.
- Основная ветка не изменяется.

Следующий шаг:
Проверить CI, затем один раз воспроизвести проблему и передать полный блок [Mirage] от index-request до ошибки.


## 2026-12-18 — Исправление compile error в диагностике

- GitHub Actions #148 для commit f772d969f6ce69ab1eddc47b96d1a68c9828f169 завершился failure.
- Единственная ошибка MirageTs: CS0815 в Controller.cs — PlaywrightBase.GotoAsync возвращает void, поэтому результат нельзя присвоить var navigationTask.
- Исправлено: сохранён исходный вызов PlaywrightBase.GotoAsync без присваивания; оставлены безопасные события player-navigation (запрос перехода и FrameNavigated), network-failed и player-page-error.
- Логика получения потока, таймаут, pause, seek и обработка сегментов не менялись.
- Следующий шаг: повторный GitHub Actions и проверка полного build job.


## 2026-12-18 — Сохранение исходного поведения Index при диагностике

- При финальной проверке обнаружено, что диагностический catch Index не должен подменять исходный exception ответом OnError.
- Исправлено: после DiagException и записи stage/elapsed исключение повторно выбрасывается через throw;.
- Убраны новые ранние return OnError для пустой коллекции сезонов и отсутствующего season key. Теперь диагностическое сообщение записывается, а дальнейшее поведение остаётся таким же, как до добавления диагностики.
- Это сохраняет границы задачи: добавление наблюдаемости без изменения результата/ветвления воспроизведения.
- Кодовый commit: следующий после 7ea24c3; CI ожидается.


## 2026-12-18 — Проверка CI #150 и сверка контракта Lampac

Цель:
Закрыть незавершённую проверку сквозной диагностики и восстановить актуальную точку продолжения работ.

Проверки:
- GitHub Actions run #150: https://github.com/smersh16/lampac-tizen-mods/actions/runs/50273102708
- Ветка: `fix/miragets-resource-mapping`.
- HEAD: `bfa4afcc91da0eb8a0b6d3c7099225262bf3473c`.
- Run завершился `completed / success`.
- Единственный job `compile` завершился success.
- Шаги `Check JSON` и `Build every module` завершились success.
- В логе сборки: `Build succeeded`, 0 errors; присутствуют NU1608 warnings по Microsoft.CodeAnalysis и предупреждение GitHub Actions о Node.js 20.
- Исследовательский репозиторий `smersh16/br` проверен: ветка `main`, HEAD `b22ceb53a8553feb71b0dc04079e6aeeddc4452`; bundle `mirage/app.56333d54.js` присутствует.
- Сверены исходники Lampac `BaseOnlineController`, `ContentTpl`, руководство online modules и пример RuDub: `ContentTpl` отдаёт JSON/HTML в зависимости от `rjson`, проверяет пустой шаблон и вызывает `OnlineContentTpl` hooks; шаблоны серий формируются через `EpisodeTpl` и `ContentTpl`.
- В MirageTs подтверждены маршруты Index, Video, trans и ts; `MirageController` вызывает базовый конструктор с `ModInit.conf`.

Изменённые файлы:
- `PROJECT_STATUS.md`
- `WORK_LOG.md`

Фактические результаты:
- Компиляционная проверка диагностики завершена успешно.
- Статическая сверка подтверждает использование основных контрактов Lampac на уровне controller/template API.
- Это не подтверждает корректность клиентского callback Lampa и фактическую выдачу сегментов в Tizen.

Обнаруженные ограничения:
- `PROJECT_STATUS.md` ранее ссылался на устаревшие HEAD и CI runs; состояние синхронизировано с #150.
- End-to-end playback по-прежнему не проверен.
- Предположение о cache miss без upstream fetch остаётся статической гипотезой до получения runtime логов.

Статус:
- ВЫПОЛНЕНО И ПРОВЕРЕНО — CI #150 и статическая сверка контракта Lampac.
- В ПРОЦЕССЕ — runtime диагностика воспроизведения.
- НЕ ВЫПОЛНЕНО — подтверждение playback на Tizen.

Git:
- Ветка: `fix/miragets-resource-mapping`.
- Кодовый HEAD до этой записи: `bfa4afcc91da0eb8a0b6d3c7099225262bf3473c`.
- Push документационного обновления будет подтверждён отдельным commit SHA после записи.

Следующий шаг:
Установить актуальную сборку, выполнить один тест воспроизведения и исследовать полный блок `[Mirage]` по временной последовательности запросов.

 
## 2026-12-18 — Локализация границы до входа в MirageTs.Video

Цель:
Уточнить значение отсутствующих событий video-request после подтверждения пользователя, что он нажимал на конкретную серию и запускал воспроизведение.

Выполнено:
- Пользователь подтвердил фактический выбор серии и запуск воспроизведения.
- Повторно проверены mods/MirageTs/Controller.cs, mods/MirageTs/README.md, PROJECT_STATUS.md, WORK_LOG.md в ветке fix/miragets-resource-mapping.
- Проверен Lampac EpisodeTpl.cs на commit b57c2df058fbcc5bc6b2284077a32b19f4ea2d2c: DTO содержит method, url, stream; передача аргументов MirageTs соответствует сигнатуре Append.
- Проверен клиентский Lampac/Online/plugin.js репозитория lampame/LampaC, commit 34aaa374323abfdd0e30bc6e4fad6df9a1ce799c, версия плагина 1.9.2. Для выбранной серии с method=call вызывается getFileUrl, который отправляет network.native(account(file.url)); account() добавляет query-параметры аккаунта, не меняя путь. Для MirageTs первичный запрос должен идти на /lite/mirage/video. Поле stream/streamlink применяется к другим элементам playlist в зависимости от типа player; оно не является первичным URL выбранной серии в обычном сценарии.
- Проверен контракт Lampac ContentTpl: при rjson_arg=False HTML Content-Type ожидаем; наличие query key rjson без значения true не включает JSON. EmptyResult штатен, так как ContentTpl пишет тело самостоятельно.
- Проверен GitHub Actions push-run #152 для HEAD документации 5e751cc4c1b25c9db0c310d684566a5baed0bfcb: completed / success.

Изменённые файлы:
- PROJECT_STATUS.md
- WORK_LOG.md

Проверки:
- Статический анализ сигнатуры EpisodeTpl.Append, сериализуемых полей EpisodeDto и вызова клиентского getFileUrl.
- Проверен маршрут Video: /lite/mirage/video и /lite/mirage/video.m3u8 ведут в один action; диагностическая запись стоит первой строкой action до WAF.
- Проверен Staticache middleware Lampac: manually: true без явно настроенного custom route пропускает запрос к следующему middleware, то есть сам по себе не объясняет отсутствие action log.
- CI #152: success.

Фактические результаты:
- Пользовательский тест был выполнен, но присланный серверный фрагмент не содержит входа в Video.
- На основании клиентского контракта выбранная серия должна инициировать GET по url (/lite/mirage/video).
- Значение streamlink и HTML-ответ EpisodeTpl не являются подтверждённой причиной отсутствия video-request.
- Отказ локализован только до границы action; точная причина не установлена. Нельзя пока обвинять HLS, Playwright, cache mapping или сегменты.

Обнаруженные ограничения:
- Проверенный клиентский исходник Lampac Online plugin имеет версию 1.9.2 и является публичным исходником репозитория lampame/LampaC; точное совпадение установленной у пользователя версии плагина на Tizen отдельно не подтверждено.
- В текущем фрагменте нет reverse-proxy access log или клиентского Network/Initiator, поэтому нельзя установить, был ли GET создан клиентом, ушёл ли на ожидаемый host и дошёл ли до ASP.NET endpoint.

Принятые решения:
- Не менять Video, goMovie, Playwright, HLS resource cache, pause/seek или playlist mapping без доказательств.
- Следующий артефакт — Network/access-log запись по /lite/mirage/video и /lite/mirage/video.m3u8 с method/status/Initiator, без query values, cookie и токенов.

Статус:
- ВЫПОЛНЕНО И ПРОВЕРЕНО — статическая сверка Lampac EpisodeTpl/client handler и подтверждение CI #152.
- В ПРОЦЕССЕ — локализация отказа между Lampa Tizen и входом в MirageTs.Video.
- НЕ ПОДТВЕРЖДЕНО — фактический HTTP GET после выбора серии и точная runtime причина.

Git:
- Ветка: fix/miragets-resource-mapping.
- CI #152 для исходного документационного HEAD 5e751cc4c1b25c9db0c310d684566a5baed0bfcb: success.
- Коммиты документации создаются последовательно; итоговый SHA будет проверен после записи.

Следующий шаг:
Получить клиентский Network trace или reverse-proxy access log для воспроизводимого сценария и сопоставить наличие/отсутствие GET /lite/mirage/video с серверной диагностикой.


## 2026-12-18 — Повторный сквозной аудит Lampa → Lampac → MirageTs

Цель:
Провести статический анализ уже имеющихся исходников и логов без запроса новых материалов пользователя.

Выполнено:
- Повторно прочитан актуальный Controller.cs MirageTs, EpisodeTpl.cs и VideoTpl.cs Lampac, а также Lampac/Online/plugin.js (LampaC commit 34aaa...).
- Проверен путь HTML: EpisodeTpl.ToBuilderHtml создаёт .videos__item с data-json; клиентский parseJsonDate читает JSON из data-json и сохраняет method/url/stream.
- При выборе серии клиентский onEnter вызывает getFileUrl(item). Для Tizen не срабатывает Apple-only ветка; для method=call выполняется network.native(account(file.url)).
- account() добавляет параметры авторизации/идентификации к URL, не меняя path.
- Ответ MirageTs Video() в режиме play=false формируется через VideoTpl.ToJson("play", hls, ...), DTO содержит url, который ожидает Lampa getFileUrl; значит контракт method=call → JSON(url) согласован.
- Проверены оба маршрута /lite/mirage/video и /lite/mirage/video.m3u8 на одном action Video; входная диагностика video-request находится первой инструкцией action, до IsRequestBlocked.
- Проверена реализация CoreInit.Host(HttpContext) в Lampac: при отсутствии listen.host использует Request.Host; схема берётся из Request.Scheme или доверенного xscheme; функция напрямую не использует X-Forwarded-Host.
- В пользовательском логе безопасно отображён фактический advertised host для URL серий: приватный адрес 192.168.10.40.

Фактические результаты:
- DTO EpisodeTpl, клиентский парсер и callback выбора серии статически согласованы. Ошибка в method=call, поле url, поле stream или формате JSON ответа Video не обнаружена.
- Самый конкретный выявленный риск — абсолютные URL серий формируются на основе Request.Host. Если Tizen использует внешний hostname/HTTPS reverse proxy, а Lampac получает Host как 192.168.10.40, Lampa будет отправлять GET воспроизведения на приватный адрес и action на ожидаемом внешнем маршруте его не увидит.
- Это согласуется с отсутствием video-request и уже имеющимся приватным host в first_url/first_stream. Но исходный адрес, открытый на Tizen, и конфигурация listen.host/reverse proxy неизвестны; поэтому причина остаётся гипотезой, не подтверждённым дефектом.
- HLS capture, Playwright, cache mapping и сегменты не являются текущей границей отказа: выполнение ещё не подтверждено на входе Video.

Изменённые файлы:
- PROJECT_STATUS.md
- WORK_LOG.md

Проверки:
- Статически сверены сигнатуры EpisodeTpl.Append, сериализация EpisodeDto, клиентский parseJsonDate/getFileUrl/onEnter, VideoTpl DTO и Controller.Video.
- Дополнительно проверены настройки генерации host в Lampac CoreInit.Host.
- Исходный код MirageTs не менялся; runtime/CI для этого анализа не запускались.

Ограничения:
- Неизвестно, открывает ли пользователь Lampa через http://192.168.10.40 либо через внешний hostname/reverse proxy.
- Нет доступной конфигурации listen.host и reverse proxy; поэтому private-host finding нельзя считать подтверждённой причиной.
- Установленная на Tizen версия Lampac plugin отдельно не подтверждена; проверен публичный исходник версии 1.9.2.

Принятые решения:
- Не менять HLS, Playwright, ResourceCache, pause/seek или DTO: несоответствий в статическом контракте не найдено.
- Приоритетная проверка — соответствие сформированного advertised host адресу, который реально использует Lampa. Если отличается, корректировать конфигурацию Lampac/reverse proxy, а не Mirage playback logic.

Статус:
- ВЫПОЛНЕНО И ПРОВЕРЕНО — статическая сверка DTO, клиентского callback и Video response.
- ВЫПОЛНЕНО И ПРОВЕРЕНО — обнаружено использование Request.Host при генерации абсолютных ссылок.
- В ПРОЦЕССЕ — подтверждение/исключение несоответствия private advertised host.
- НЕ ПОДТВЕРЖДЕНО — точная runtime причина отсутствия video-request.

Следующий шаг:
Сверить private host 192.168.10.40 из уже имеющегося лога с внешним адресом Lampac, используемым приложением Lampa; при несовпадении исправить advertised host в конфигурации Lampac/reverse proxy.


## 2026-12-18 — Исключение host mismatch и проверка native GET

Цель:
Уточнить предыдущую гипотезу после подтверждения пользователя, что Lampa изначально подключается к Lampac через 192.168.10.40.

Выполнено:
- Адресная гипотеза пересмотрена: пользователь подтвердил, что именно 192.168.10.40 является исходным адресом Lampac в Lampa. Признак private host в first_url не является ошибкой маршрутизации.
- Повторно проверен Lampac Online plugin.js и lampa-source/src/utils/reguest.js из lampame/LampaC, commit 34aaa374323abfdd0e30bc6e4fad6df9a1ce799c.
- getFileUrl(file, call) для метода call вызывает network.native(account(file.url), success, error, false, {headers:addHeaders()}).
- network.native передаёт URL в общий go() request path. Для обычной платформы используется $.ajax, method по умолчанию GET, dataType по умолчанию json, crossDomain:true. Ошибка запроса вызывает callback, который передаёт call(false,{}).
- Первичная загрузка Lampac Online plugin также использует network.silent с тем же общим request path; список серий уже успешно загружается. Значит общая сетевой механизм и базовый доступ к Lampac работают, но это не доказывает успешность именно GET /lite/mirage/video.
- Проверен BaseController.ContentTo: JSON-строка, начинающаяся с {, получает application/json; charset=utf-8; в отсутствие StaticacheFeature возвращается обычный ContentResult. При ручном Staticache без совпавшего custom route middleware пропускает запрос к MVC, StaticacheFeature не создаётся.
- Сверены сигнатура MirageTs.Video(long id_file, string token_movie, bool play, string ts=null), атрибуты HttpGet/Route, VideoTpl.ToJson и ответ JSON с url. В контракте явной ошибки не обнаружено.

Фактические результаты:
- Несовпадение advertised host и фактического адреса Lampac исключено на основании уточнения пользователя.
- В клиентском исходнике LampaC 1.9.2 запрос выбранной серии — GET, ожидающий JSON; серверный ContentTo(VideoTpl.ToJson(...)) формирует JSON Content-Type. Контракт согласован.
- Если запрос достигает action, video-request должен логироваться до локального IsRequestBlocked. Поэтому отсутствие записи указывает на то, что запрос не вошёл в action либо был обработан более ранним middleware/кешем/маршрутом; точная ветка пока не доказана.
- Возможные ранние перехватчики, которые ещё требуется проверить по конфигурации и фактическому pipeline: Staticache custom route/cache hit, WAF или иной middleware, CORS/preflight при меж-origin запросе. Стандартный список серий работает, поэтому глобальная недоступность Lampac не подтверждается.

Изменённые файлы:
- PROJECT_STATUS.md
- WORK_LOG.md

Проверки:
- Статический анализ клиентского getFileUrl, network.native, общего go()/$.ajax и addHeaders.
- Статический анализ Lampac ContentTo и Staticache.Invoke.
- Исходный код MirageTs не менялся; runtime и CI не запускались.

Ограничения:
- Проверен публичный LampaC commit и plugin version 1.9.2; совпадение установленного на Tizen plugin bundle не подтверждено.
- Не проверена пользовательская конфигурация Staticache custom routes/WAF и точная origin-схема Tizen webview.
- Не установлено, есть ли GET/OPTIONS на проводе при выборе серии.

Принятые решения:
- Исключить advertised-host mismatch; не менять listen.host/reverse proxy.
- Не менять MirageTs playback/HLS/Playwright/cache до анализа раннего HTTP pipeline.
- Продолжить проверку Staticache/WAF/CORS и сравнение с legacy Mirage controller, учитывая, что route и базовый контракт Video у legacy модуля совпадают.

Статус:
- ВЫПОЛНЕНО И ПРОВЕРЕНО — host mismatch исключён пользовательским подтверждением.
- ВЫПОЛНЕНО И ПРОВЕРЕНО — статическая сверка GET/JSON контракта LampaC и MirageTs.
- В ПРОЦЕССЕ — локализация раннего перехвата/отказа запроса до входа в Video action.
- НЕ ПОДТВЕРЖДЕНО — точная runtime причина отсутствия video-request.

Следующий шаг:
Продолжить аудит middleware/pipeline Lampac и конфигурационных условий, способных завершить GET/OPTIONS до вызова action; не запрашивать повторно уже известный адрес Lampac.


## 2026-12-18 — Аудит WAF до MVC action

Цель:
Проверить ранние middleware Lampac, которые способны завершить запрос до первой строки MirageTs.Video и тем самым объяснить отсутствие video-request.

Выполнено:
- Изучен Core/Middlewares/WAF.cs Lampac commit b57c2df058fbcc5bc6b2284077a32b19f4ea2d2c.
- WAF выполняется до MVC action. Если лимит превышен, возвращает HTTP 429 и не вызывает следующий middleware/action.
- В стандартной конфигурации WAF включён, bruteForceProtection включён; общий limit_map содержит `.*` с лимитом 50 запросов за 1 секунду. WAF группирует счётчик по requestInfo.IP и pattern; для общего `.*` все запросы данного IP учитываются вместе.
- MirageTs static constructor добавляет повышенный лимит 1000/сек только для `^/lite/mirage/(trans|ts)/`. Маршрут `/lite/mirage/video` остаётся под общим лимитом Lampac.
- RequestInfo.IsLocalIp сам по себе не отключает WAF: ранний bypass WAF использует IsLocalRequest / IsAnonymousRequest; bypassLocalIP по умолчанию false. Поэтому LAN-клиент не гарантированно исключён из rate limiting.
- Повторно проверен Staticache: при `manually:true` без custom route middleware вызывает следующий этап, но при настроенном совпадающем custom route может создать StaticacheFeature и обслужить cache hit до action.

Фактические результаты:
- Обнаружена конкретная возможная причина отсутствия video-request: ранний HTTP 429 от WAF при превышении общего лимита 50 запросов/сек на IP. Доказательств, что лимит сработал в пользовательском тесте, нет.
- Вторая возможная причина — Staticache cache hit на настроенном custom route для /lite/mirage/video; конфигурация пользователя неизвестна.
- Ни WAF, ни Staticache не позволяют объявить причину установленной без подтверждения конкретного ответа/конфигурации; однако обе ветки теперь локализованы по исходному коду и их поведение известно.

Изменённые файлы:
- PROJECT_STATUS.md
- WORK_LOG.md

Проверки:
- Статический анализ WAF.Invoke, MapLimited, RateLimited, RequestInfo.Invoke и Staticache.Invoke.
- Код MirageTs не менялся; runtime/CI не запускались.

Статус:
- ВЫПОЛНЕНО И ПРОВЕРЕНО — установлено, что WAF может завершить GET до MVC и что /lite/mirage/video подпадает под общий лимит 50 req/s.
- ВЫПОЛНЕНО И ПРОВЕРЕНО — установлены условия Staticache cache hit до action.
- НЕ ПОДТВЕРЖДЕНО — срабатывание WAF или Staticache на фактическом нажатии пользователя.

Следующий шаг:
Продолжить анализ точного middleware pipeline и конфигурационных значений, не менять код воспроизведения и не запрашивать у пользователя уже известные сведения.


## 2026-12-18 — Трассировка запроса через middleware Lampac

Цель:
Локализовать GET /lite/mirage/video между клиентским нажатием и входом в MirageController.Video без сбора секретных значений query.

Выполнено:
- Повторно проверен актуальный код рабочей ветки. Ветка уже содержала постороннее изменение bb68a7e для домена Kinogo; оно сохранено, не перезаписывалось.
- Изучен Lampac Core/Startup.cs на commit b57c2df058fbcc5bc6b2284077a32b19f4ea2d2c: UseRouting → Staticache → первый UseModule → ранний OverrideResponse → static/proxy → WAF → Authorization → Accsdb → второй UseModule → поздний OverrideResponse → RateLimiter → endpoints.
- Изучен AnonymousRequest: для endpoint он устанавливает IsAnonymousRequest только при наличии IAllowAnonymous. MirageTs MirageController и BaseController не имеют [AllowAnonymous].
- WAF defaults: enable=true, bypassLocalIP=false, общий .* limit=50 requests/second. RequestInfo вычисляет IsLocalIp, но WAF пропускает локальный IP только при bypassLocalIP=true; сам rate limiter WAF локальный IP автоматически не исключает. Фактический пользовательский WAF config неизвестен.
- MirageTs добавляет лимит 1000/сек только для /lite/mirage/trans/ и /lite/mirage/ts/; /lite/mirage/video остаётся под общим лимитом.
- Staticache расположен до первого UseModule. При manually:true, always=false и отсутствии custom route он пропускает запрос дальше; при cache route/cache hit способен ответить до первого module hook. Пользовательская конфигурация Staticache неизвестна.
- UseRateLimiter расположен после второго UseModule и позднего OverrideResponse.
- В mods/MirageTs/ModInit.cs добавлена подписка EventListener.Middleware с безопасной трассировкой двух проходов: first-module, second-module, а также Response.OnCompleted с итоговыми status, content type и content length. Диагностика работает только при debug: true, только для /lite/mirage/video*; выводит имена query keys, endpoint display name и булевы признаки RequestInfo. Значения query, token, cookie и URL не логируются.
- Обработчик подписывается в Loaded, снимается в Dispose, всегда возвращает true и не меняет решение о продолжении pipeline.

Изменённые файлы:
- mods/MirageTs/ModInit.cs
- PROJECT_STATUS.md
- WORK_LOG.md
- mods/MirageTs/README.md

Проверки:
- Статически сверены сигнатура EventListener.Middleware, реализация Module.Invoke, RequestModel, порядок Startup middleware и условия WAF/Staticache.
- Push кодового commit 77c587085f542d545e278d605d78cdec2d340d80 запустил GitHub Actions run #162 (50282555654). На момент записи: Check JSON success, Build every module in progress. Компиляция ещё не подтверждена.
- Runtime не запускался; диагностические записи ожидают следующего запуска Lampac с debug: true.

Фактические результаты:
- WAF действительно находится до MVC, но его конкретное срабатывание пока не установлено.
- Два диагностических прохода позволяют разделить ранний перехват до WAF, отказ на WAF/Authorization/Accsdb и отказ после второго hook на поздних middleware/RateLimiter.
- Отсутствие first-module остаётся неоднозначным: запрос мог не прийти, быть обработан Staticache до hook либо завершиться в ещё более раннем middleware.

Ограничения:
- Пользовательский init.conf, WAF limit_map, Staticache routes/always, listen.LimitHttpRequests не доступны в репозитории.
- Совпадение установленного на Tizen плагина с проверенным LampaC 1.9.2 исходником не подтверждено.
- Runtime HTTP статус для нажатия серии ещё не получен.

Принятые решения:
- Не менять listen.host, reverse proxy, HLS, Playwright и ResourceCache.
- Сначала получить подтверждение компиляции нового диагностического hook, затем один runtime проход с выбором серии.

Статус:
- ВЫПОЛНЕНО И ПРОВЕРЕНО — статический аудит middleware order, WAF и Staticache.
- ВЫПОЛНЕНО, НО НЕ ПРОВЕРЕНО — добавлена трассировка middleware в ModInit.cs; CI #162 ещё выполняется.
- НЕ ПОДТВЕРЖДЕНО — точная причина отсутствия video-request.

Git:
- Кодовый commit: 77c587085f542d545e278d605d78cdec2d340d80.
- CI run #162: https://github.com/smersh16/lampac-tizen-mods/actions/runs/50282555654.
- Push документации не выполнен на момент этой записи.

Следующий шаг:
Дождаться CI #162, затем проверить runtime логи первого и второго middleware hook и итогового HTTP ответа после одного выбора серии.


## 2026-12-18 — Результат CI для middleware-диагностики

- GitHub Actions run #162 для кодового commit 77c587085f542d545e278d605d78cdec2d340d80 завершился `completed / success`.
- Job `compile`: Checkout modules, Checkout lampac-nextgen, Setup .NET, Check JSON и Build every module — success.
- Диагностический код в `mods/MirageTs/ModInit.cs` имеет статус ВЫПОЛНЕНО И ПРОВЕРЕНО на уровне компиляции.
- Runtime поведение ещё не проверено: нужен запуск Lampac с `debug: true` и один выбор серии на Tizen.
- README, PROJECT_STATUS и WORK_LOG обновлены; изменения документации не меняют код. CI run #162 подтверждает именно кодовый commit 77c5870.
- Следующий шаг: получить `[pipeline] first-module`, `[pipeline] second-module`, `[pipeline] response` и сопоставить их с `video-request`.


## [2026-12-18] — Защита жизненного цикла диагностического контекста

Цель:
Устранить падение Lampac, вызванное чтением HttpContext.TraceIdentifier из отложенных Playwright callbacks после завершения HTTP-запроса.

Выполнено:
- В начале Video() и DatavexProbe() захватывается TraceIdentifier; callbacks получают строковый идентификатор через замыкание.
- Diag() и DiagException() сделаны no-throw: сбой диагностического форматирования или записи не выходит в обработчик Playwright.
- goMovie() использует локальные PlayerDiag/PlayerDiagException с захваченным TraceIdentifier; события PageError, Console, FrameNavigated и WebSocket дополнительно защищены.
- DatavexProbe Response callback сообщает диагностические исключения безопасным способом.
- MiddlewareDiagnostic захватывает TraceIdentifier до Response.OnCompleted и защищает запись итоговой строки.
- Изменения ограничены диагностикой; логика захвата HLS и воспроизведения не менялась.

Изменённые файлы:
- mods/MirageTs/Controller.cs
- mods/MirageTs/ModInit.cs
- mods/MirageTs/README.md
- PROJECT_STATUS.md
- WORK_LOG.md

Проверки:
- Статический анализ: проверены все обращения к TraceIdentifier в Controller.cs, сигнатура и вызов goMovie(), диагностические вызовы в Playwright callbacks, захват идентификатора в ModInit.cs. Остался ровно один прямой доступ к HttpContext.TraceIdentifier — внутри защищённого CaptureTraceId().
- GitHub Actions run `50292914928` для HEAD `f38a0e32d4c3fd8ab3b54dd0a28770f5445cb2b8`: Check JSON success; Build every module in progress.
- Runtime на Lampac и Android/Tizen ещё не выполнялся.

Статус:
- В ПРОЦЕССЕ — изменения опубликованы; CI выполняется, runtime не подтверждён.

Git:
- Базовый commit: f973c0433e5d031f0ac0c7b8cf2161a4413c8138.
- Рабочая ветка: fix/miragets-diag-lifecycle.


Фиксация публикации:
- HEAD ветки: f38a0e32d4c3fd8ab3b54dd0a28770f5445cb2b8.
- GitHub Actions run #50292914928: https://github.com/smersh16/lampac-tizen-mods/actions/runs/50292914928.
- Check JSON: success; Build every module: in progress на момент фиксации.
- Изменения находятся только в fix/miragets-diag-lifecycle; основная ветка не изменялась. Pull request не создавался.

## [2026-12-18] — Fallback-загрузка отсутствующих HLS-ресурсов

Цель:
Устранить 404 для ресурсов, которые были зарегистрированы в локальном HLS-плейлисте, но не попали в файловый кеш из-за пропуска upstream-запроса или ошибки чтения `response.BodyAsync()`.

Выполнено:
- Добавлен fallback через `page.Context.APIRequest.GetAsync(resource.Url)` для cache miss после короткой задержки.
- Тот же fallback запускается при исключении `BodyAsync()` для распознанных media/playlist response.
- Для одного resource ID в пределах сессии используется общий `Lazy<Task<bool>>`, чтобы конкурентные события не запускали повторные upstream GET.
- В fallback передаются только безопасно выбранные request headers: Accept, Accept-Language, Referer и User-Agent. Cookie вручную не копируются; используется APIRequestContext текущего BrowserContext.
- Сохраняются только HTTP 200 и прошедшие базовую проверку тела ресурсы. HTTP 206 намеренно не принимается как полный ресурс.
- При неудаче fallback прежний seek остаётся запасным механизмом.
- Добавлена диагностика cache-fallback start/success/failed без полного URL и секретных параметров.
- README дополнен описанием поведения и ограничений.

Изменённые файлы:
- mods/MirageTs/Controller.cs
- mods/MirageTs/README.md
- WORK_LOG.md
- PROJECT_STATUS.md

Проверки:
- Статически проверена цепочка регистрации resource ID, обработка BodyAsync exception, единая задача fallback, сохранение в ResourceCache и порядок fallback → seek.
- Проверены используемые API Playwright в исходниках Lampac: BrowserContext создаётся с настройками proxy; APIRequestContext доступен через BrowserContext и разделяет его cookie storage.
- CI для кодового commit `7b5e75fba018390249e80b03e6334554f7f5ffb1` ещё не подтверждён.
- Локальная сборка в текущей среде не выполнялась.
- Runtime-доступность CDN через APIRequestContext, фактическое использование proxy и поведение userplay.live ещё не проверены.

Фактические результаты:
- Изменения опубликованы в feature branch.
- Код теперь пытается восстановить отсутствующий ресурс напрямую до выполнения прежнего seek.
- Успешная докачка и устранение 404 пока не подтверждены на реальном Lampac.

Обнаруженные проблемы:
- CDN может отклонить APIRequest GET (например, 403) либо потребовать заголовки, которых нет в разрешённом списке.
- HTTP 206 не сохраняется, чтобы не записать частичное тело как полный HLS-ресурс.

Принятые решения:
- Не менять формулу seek, HLS rewriting, ResourceCache identity, remux и pause flow.
- Не копировать Cookie/Authorization вручную; опираться на cookie storage BrowserContext.
- Не принимать HTTP 206 без отдельной реализации корректной сборки диапазонов.

Статус:
- ВЫПОЛНЕНО, НО НЕ ПРОВЕРЕНО — изменения внесены и опубликованы; требуется CI и runtime-проверка.

Git:
- Ветка: `fix/miragets-diag-lifecycle`.
- Кодовый commit: `f92e967c6508070a368bf574b47d46628f540fe5`.
- Исправление очистки состояния сессии: `7b5e75fba018390249e80b03e6334554f7f5ffb1`.
- README commit: `925875d5d8a1f6b328e4303e01ae11d0bcfd96de`.
- Основная ветка не изменялась; PR не создавался.

Следующий шаг:
Получить CI для актуального HEAD, исправить возможные ошибки сборки, затем выполнить runtime-тест сегмента, который ранее давал cache miss, включая крупный 2160p ресурс и проверку fallback при 403/206.

### Уточнение после дополнительной сверки Playwright

- Дополнительный commit `13ec84d046e965c4ece7386112efd94604dbb2d8` исправляет классификацию opaque video/mp4 response: после успешного fallback тип тела определяется по сигнатуре, чтобы fMP4 media fragment корректно распознавался как сегмент и сохранялся исходный pause flow.
- Исходник Playwright `BrowserContextAPIRequestContext._defaultOptions()` подтверждает: proxy берётся из настроек BrowserContext или глобальных настроек браузера. В Lampac BrowserContext создаётся с `Proxy = proxy_data`. Документация также подтверждает общее cookie storage для `BrowserContext.APIRequest`.
- Следовательно, код использует cookies и proxy соответствующего BrowserContext; остаётся проверить не конфигурацию API, а фактическое принятие запроса CDN и ответ конкретного upstream.
- CI run `50311100397` для commit `13ec84d046e965c4ece7386112efd94604dbb2d8` запущен; на момент записи этап Build every module выполняется.

### Контроль памяти APIRequestContext

- Commit `88123361beb82cdc159212d4a14f87f55ca38054` оборачивает обработку APIResponse в `try/finally` и вызывает `DisposeAsync()` после чтения/проверки/сохранения тела. Это важно для больших 12–15 МБ сегментов: Playwright удерживает тела APIResponse в контексте до освобождения response.
- README дополнен этим ограничением.
- CI для commit `88123361beb82cdc159212d4a14f87f55ca38054` ещё не получен; runtime не выполнялся.

### Исправление по результату первого CI

- CI run `50311100397` завершился failure на сборке MirageTs: фактический тип параметров Playwright GET — `APIRequestContextOptions`, а не `APIRequestContextGetOptions` (CS0246, Controller.cs:642).
- Сверка с generated interface Microsoft.Playwright подтвердила сигнатуру `IAPIRequestContext.GetAsync(string, APIRequestContextOptions?)`. Исправлено в commit `298ffea96c7f19e0c07b8a13165702fec0c6af93`.
- Проверено по исходникам Microsoft.Playwright, что `IAPIResponse.DisposeAsync()` существует; освобождение response оставлено.
- Новый CI run `50311488331` для исправленного commit поставлен в очередь. Успешная сборка пока не подтверждена.

### Таймаут fallback и сохранение seek как резерва

- Commit `4eabde6afb736861bb8352f0dba9380eee2f51ea` ограничивает APIRequest GET десятью секундами. Локальное ожидание остаётся 20 секунд; после неудачной докачки остаётся время для seek, где он применим.
- CI run `50311488331` для предыдущего commit `298ffea96c7f19e0c07b8a13165702fec0c6af93` завершился success: Check JSON и Build every module — success.
- Для commit `4eabde6afb736861bb8352f0dba9380eee2f51ea` выполняется отдельный CI run `50311678183`; его итог ещё не подтверждён.


## [2026-12-18] — Повтор fallback после получения request headers и retry seek

Цель:
Устранить гонку, при которой локальный HLS endpoint запрашивает уже зарегистрированный ресурс до того, как Playwright завершил upstream-запрос, и первый fallback уходит без заголовков. Обеспечить повторную попытку после получения заголовков и не блокировать повторный seek навсегда.

Выполнено:
- В `ResourceCache` добавлен поиск ранее зарегистрированного ресурса по точному upstream URL без регистрации посторонних запросов.
- В обработчике Playwright `Request` заголовки allowlist сохраняются до получения ответа upstream; существующее сохранение на `Response` оставлено.
- Если первая попытка fallback стартовала без заголовков, а затем они появились, `WaitCacheFile` выполняет одну дополнительную попытку в рамках того же локального ожидания.
- Завершившаяся неудачей общая задача fallback удаляется условно по паре resource ID/task. Успешная задача остаётся общей для сессии. Это позволяет повторить GET позже, не удаляя задачу, созданную конкурентным запросом.
- Повторный seek того же target разрешён после 8-секундного cooldown; параллельные обращения в cooldown не отправляют дублирующие команды.
- Добавлена диагностика факта захвата заголовков и повторного fallback без вывода значений заголовков и upstream URL.
- Проверен bundle Player 2 / AllPlay из `smersh16/br`: в нём присутствует message-control обработчик с командами управления воспроизведением; существующий формат seek-сообщения MirageTs не менялся.

Изменённые файлы:
- `mods/MirageTs/Controller.cs`
- `mods/MirageTs/ResourceCache.cs`
- `mods/MirageTs/README.md`
- `WORK_LOG.md`
- `PROJECT_STATUS.md`

Команды и проверки:
- GitHub API: проверены HEAD feature branch и последние commits.
- GitHub Actions run `50311678183` для предыдущего кодового commit `4eabde6afb736861bb8352f0dba9380eee2f51ea` завершился `completed / success`.
- Статически проверены точки вызова `LocalResourceUri`, обработчики `page.Request` / `page.Response`, fallback task dictionary и seek loop.
- CI для новых commits на момент этой записи ещё не запускался/не проверен.
- Runtime-тест на Lampac/Tizen не выполнялся.

Фактические результаты:
- Исправлена гонка сохранения заголовков: теперь они могут быть доступны до события `Response`.
- Неудачный fallback больше не закрепляется в словаре как окончательный результат.
- В рамках одного `WaitCacheFile` предусмотрена одна повторная докачка, если заголовки появились после первого fallback.
- Повторная команда seek того же target ограничена cooldown, а не запрещена на всё время сессии.

Обнаруженные проблемы и ограничения:
- Для исследованного CDN требования уже установлены экспериментально: playlist и init .mp4 требуют Origin, media .m4s — совместно Origin + Referer; Bearer и Accepts-Controls не требовались в контролируемых сериях. Эти выводы ограничены проверенными URL/сессиями.
- Если CDN возвращает 403 даже с актуальными заголовками, fallback всё ещё завершится неудачей.
- Seek target по-прежнему оценивается по фиксированным 6 секундам на сегмент; соответствие фактическому `EXTINF` не подтверждено.
- Успешное воспроизведение целевого сегмента на клиенте не подтверждено.

Принятые решения:
- Не менять HLS playlist rewriting, ResourceCache identity/hash, TS/fMP4 pipeline, remux, качество и pause flow.
- Не копировать Cookie/Authorization вручную.
- Не менять формат управляющего сообщения seek, используемый MirageTs с AllPlay.
- Не логировать значения заголовков, cookies, signed URL и query string.

Статус:
- ВЫПОЛНЕНО, НО НЕ ПРОВЕРЕНО — кодовые изменения внесены в feature branch; ожидается CI и runtime-проверка.

Git:
- Ветка: `fix/miragets-diag-lifecycle`.
- Предыдущий подтверждённый HEAD перед изменениями: `c3d157a12ed0406455dae43b7b87cc1d34cbaebe`.
- Кодовые commits: `ce867692634673ae58ab04f52a375db374da3e5d`, `6a3bad99c37adf86876d99c8378eae243bea51da`, `efa5c8ebf85ccea16c621f3bfe4d7533841e4c3a`.
- Push подтверждён ответами GitHub Contents API; основная ветка не менялась, PR не создавался.

Следующий шаг:
Проверить CI для актуального HEAD. Если сборка успешна, развернуть feature branch на Lampac и проверить проблемный segment ID: ранний захват заголовков → fallback 200 либо повтор после появления заголовков → сохранение именно целевого ресурса → local-trans 200. При 403 проверить, были ли заголовки переданы, не раскрывая их значения.


## [2026-12-18] — Исправление ошибки компиляции retrySeek

Цель:
Устранить ошибку CI №203 в MirageTs.

Выполнено:
- По логу GitHub Actions установлена точная причина: CS0165, локальная переменная `retrySeek` могла оставаться неинициализированной из-за short-circuit операторов `&&`.
- Переменная теперь инициализируется значением `false` до вычисления условия, а затем передаётся как `out retrySeek`. Поведение seek не меняется.

Изменённые файлы:
- `mods/MirageTs/Controller.cs`

Проверки:
- CI №203 (run `50325133741`) завершился failure из-за CS0165 в MirageTs, строка 786.
- Исправление опубликовано commit `aba1fc7afbb97fea9788facfd71f4cdc46941560`.
- Повторный CI для исправленного HEAD запущен; результат ожидается.

Статус:
- ВЫПОЛНЕНО, НО НЕ ПРОВЕРЕНО — ошибка компиляции исправлена по диагностике компилятора, новая сборка ещё не завершена.

Следующий шаг:
Проверить новый CI. При успехе перейти к runtime-проверке fallback и целевого сегмента на Lampac/Tizen.


## [2026-12-18] — Передача Origin и восстановление session headers для незапрошенных ресурсов

Цель:
Устранить потерю обязательного Origin при fallback и покрыть случай, когда зарегистрированный HLS-ресурс ещё не запрашивался браузером и поэтому не имеет собственного набора request headers.

Основание:
- В lampac_logs-1.txt fallback для .m4s передавал Accept, Accept-Language, Referer, User-Agent, но не Origin; CDN отвечал HTTP 403.
- В lampac_logs.txt для целевого .m4s fallback стартовал с пустым набором заголовков. После seek браузер начинал запрашивать другие сегменты того же upstream host.
- В коде уже существовал однократный retry после появления заголовков конкретного resource ID, но заголовки соседних ресурсов не использовались.
- В WORK_LOG сохранена экспериментальная матрица: playlist/init .mp4 — Origin; media .m4s — Origin + Referer. Bearer и Accepts-Controls в контролируемых сериях не требовались.

Выполнено:
- Добавлен Origin в allowlist захвата request headers.
- Заголовки конкретного ресурса объединяются без потери ранее захваченных значений.
- Добавлен временный session snapshot только Origin/Referer, индексированный по upstream authority (scheme + host + port). Snapshot формируется только из фактически наблюдавшихся Playwright Request/Response headers.
- При fallback собственные заголовки ресурса имеют приоритет; session snapshot того же upstream authority заполняет только отсутствующие Origin/Referer. Между разными host данные не переносятся.
- Повтор fallback теперь ожидает требуемый контекст: Origin для playlist/init .mp4, Origin + Referer для .m4s. Если первый fallback стартовал раньше появления контекста, он может повториться один раз после его фактического захвата.
- Session snapshot очищается вместе с ресурсным cache state при очистке/создании новой player session.
- Добавлена диагностика network-response-headers; в лог выводятся только имена разрешённых заголовков. Fallback сообщает источник набора (resource, session, resource+session) и имена пересылаемых заголовков без значений.
- Обновлена документация MirageTs.

Изменённые файлы:
- mods/MirageTs/Controller.cs
- mods/MirageTs/README.md
- WORK_LOG.md
- PROJECT_STATUS.md (будет актуализирован после проверки текущего CI)

Проверки:
- Статически проверены точки захвата Playwright Request/Response, объединение per-resource и per-authority session headers, retry condition и обе точки очистки session state.
- GitHub Actions для нового HEAD ещё требуется проверить.
- Локальная сборка в этой среде не запускалась.
- Runtime-тест на Lampac/Tizen не выполнялся.

Фактические результаты:
- В коде теперь предусмотрена передача Origin из фактического browser request.
- Для зарегистрированного, но ещё не запрошенного ресурса fallback может получить Origin/Referer из ранее наблюдавшихся запросов к тому же upstream authority.
- Успешная CDN-докачка и воспроизведение целевого сегмента пока не подтверждены.

Обнаруженные проблемы и ограничения:
- Если до fallback не было ни одного запроса к тому же upstream authority с нужными заголовками, значения неоткуда получить; код не подставляет Origin/Referer константами.
- Экспериментальные требования CDN относятся к проверенным URL/сессиям; поведение другого host должно оцениваться по runtime-логу.
- Session headers хранятся только в памяти текущей player session и очищаются при её сбросе.

Принятые решения:
- Не копировать Cookie/Authorization вручную; APIRequestContext остаётся связанным с BrowserContext.
- Не добавлять Bearer и Accepts-Controls без нового подтверждения.
- Не менять HLS rewrite, ResourceCache identity/hash, seek formula/cooldown, remux, TS/fMP4 pipeline и pause flow.
- Не логировать значения заголовков, cookies, signed URL и query string.

Статус:
- ВЫПОЛНЕНО, НО НЕ ПРОВЕРЕНО — код и документация опубликованы; CI и runtime ожидают проверки.

Git:
- Ветка: fix/miragets-diag-lifecycle.
- Кодовые commits: d92ce036e31045d678e2a8027a6013f31303deb8, e1e9c957b74d9db0b62d7d01261be1b10fcc67e3, 13a7b479e5c251e5d4a1a6333b83e84940a8fe1c.
- Документационные commits: 8bdea769e68379f47286607d72e7d095fe653ef9, 45e1f0b58317de185fdd69a9d0c14ad9f4725231.
- Push подтверждён ответами GitHub Contents API; основная ветка не менялась, PR не создавался.

Следующий шаг:
Проверить CI на итоговом HEAD. После успешной сборки выполнить runtime-тест на том же сценарии: fallback для отсутствующего .m4s, появление sibling request headers, повтор fallback с Origin + Referer, сохранение целевого resource ID, cache-wait=available, local-trans=200.


## [2026-12-18] — Инвалидация устаревшей player session при неудачной замене

Цель:
Устранить повторное использование HLS URL старой player session после того, как запуск другого фильма очистил общий ResourceCache, но не смог получить новый HLS.

Основание:
- В `lampac_logs-2.txt` player session для id_file=890571 успешно захватила HLS и сегменты.
- Затем запросы для id_file=890537 трижды запускали новый Playwright player и завершались timeout без master playlist; каждый раз было `master_present=False`, `captured_resources=0`.
- При старте новой player session `goMovie()` очищал `MirageResourceCache`, но прежний `curenthsl` не инвалидировался до успешного возврата нового HLS.
- Следующий запрос для id_file=890571 проходил по ветке `reusing cached player session`, хотя его resource ID уже отсутствовал в очищенном ResourceCache; лог зафиксировал `local-trans result=404 reason=unknown_resource_id`.

Выполнено:
- При начале замены player session прежний `curenthsl` и `curentUhd` сразу сбрасываются до очистки/создания новой сессии.
- При timeout первичного захвата HLS страница закрывается, ссылка `page` обнуляется при совпадении с закрываемой страницей, кэш ресурсов и fallback state очищаются.
- При исключении инициализации применяется такое же освобождение страницы и очистка состояния.
- Добавлена диагностика `player-session invalidated` с причиной сброса.
- HLS rewrite, ResourceCache identity/hash, seek, remux и обработка сегментов не менялись.

Изменённые файлы:
- `mods/MirageTs/Controller.cs` (кодовый commit ниже).
- Документация актуализирована отдельными commits.

Проверки:
- Проверен runtime-лог `smersh16/br:main/mirage/lampac_logs-2.txt` целиком (927 строк).
- Проверен diff кодового commit.
- GitHub Actions для нового кодового commit ожидает проверки; локальная сборка не запускалась.
- Runtime-проверка исправления ещё не выполнялась.

Фактические результаты исходного runtime-теста:
- Начальные playlist/init/segments захвачены и отданы локально с HTTP 200.
- Fallback для segment_index 17–21 с `header_source=session` и `forwarded_headers=origin,referer` получил CDN HTTP 200; локальные ответы — 200.
- Для segment_index 22 тот же набор заголовков получил HTTP 403; три seek-попытки не привели к появлению целевого resource ID, локальный endpoint завершился 404.
- Для отдельного media response зафиксированы `No data found for resource with given identifier` / `Response body is not available for a response that was navigated away from`; fallback GET превысил 10 секунд, при этом браузерный response позднее пришёл с HTTP 200 и был сохранён. Это отдельный lifecycle/timing симптом, не доказательство универсальной ошибки заголовков.
- Для id_file=890537 последующие запуски не получили master playlist: несколько upstream playlist/media запросов вернули 403. Причина этих 403 пока не установлена.

Обнаруженные проблемы и ограничения:
- Подтверждена рассинхронизация cached HLS и ResourceCache при неудачной замене player session; исправление направлено на этот сценарий.
- CDN 403 для segment_index 22 и последующих host/playlist запросов остаётся отдельной задачей; нельзя приписывать его отсутствию Origin/Referer, поскольку они были переданы.
- В текущем изменении не вводилась сериализация конкурентных запросов на создание разных player session; concurrency остаётся отдельным предметом аудита, если runtime покажет пересечение таких запросов.

Статус:
- ВЫПОЛНЕНО, НО НЕ ПРОВЕРЕНО — код опубликован; CI и runtime-проверка нового изменения ожидаются.

Git:
- Ветка: `fix/miragets-diag-lifecycle`.
- Кодовый commit: `6dc5a9c683f31729aac784b9b321f86de2485210`.
- Push подтверждён ответом GitHub Contents API.
- Основная ветка не изменялась; PR не создавался.

Следующий шаг:
1. Проверить GitHub Actions для commit `6dc5a9c683f31729aac784b9b321f86de2485210`.
2. После успешной сборки повторить сценарий: запустить фильм A, затем фильм B с ошибкой получения HLS, затем снова фильм A. Последний запрос не должен возвращать старый HLS из уже очищенного ResourceCache; ожидается новая player session либо явная ошибка, но не `reusing cached player session` с `unknown_resource_id`.
3. Отдельно продолжить анализ CDN 403 и response-body lifecycle, не смешивая их с исправлением stale session.


## [2026-12-18] — Анализ выбора HLS-сегмента после seek

Цель:
Установить, почему локальный запрос ресурса `seg-22` не приводит к сохранению целевого resource ID после fallback HTTP 403 и seek.

Выполнено:
- Повторно проверен актуальный HEAD рабочей ветки: `740f8a32736284412dd0c505e1f54d2e026eb128`. GitHub Actions push run #217 (`50344331921`) завершился `completed / success`.
- Проверен актуальный HEAD исследовательского репозитория `smersh16/br:main`: `a6c6eae639de1cc6c0cf2f1ce9be4e03255290bf`. В нём присутствуют `mirage/app.56333d54.js`, логи `lampac_logs-1/2/3.txt` и более новая пара `source/app.9c1d61e2.js` + `source/602.4e0f2f58.js`.
- Точный bundle из Initiator (`602.3b7abfed.js`) в дереве `smersh16/br` не найден. Bundle `602.4e0f2f58.js` имеет другой hash/filename; его нельзя считать тем же runtime-файлом.
- В исследованном более новом HLS bundle подтверждено, что media element получает обработчик события `seeking` (`onMediaSeeking`); дальнейшая загрузка фрагмента выполняется контроллером HLS на основе позиции media element, playlist details и fragment tracking. Это подтверждает общий механизм HLS, но не доказывает идентичное поведение bundle `602.3b7abfed.js`.
- В AllPlay app `mirage/app.56333d54.js` найдены обработчики seek/scrub и вызов установки позиции плеера; присланный Initiator stack отдельно показывает переход от app `seeking` к HLS `tick/doTickIdle/loadFragment` и XHR.
- Проверен `MirageResourceCache`: resource ID — SHA-256 от полного upstream URI (query входит в identity, fragment удаляется); объект ресурса хранит URL, ContentType и Extension, но не media sequence, EXTINF или временной диапазон.
- Проверен `RewritePlaylist()`: media playlist обрабатывается построчно; URI переписываются на локальные resource IDs, директивы playlist, включая `#EXTINF` и `#EXT-X-MEDIA-SEQUENCE`, сохраняются как текст. Временная карта сегмент → start/end time не создаётся.
- Проверен `WaitCacheFile()`: номер берётся из basename по regex `seg-([0-9]+)`; seek рассчитывается как `indexSeg * 6 - 10`. При `segment_index=22` получается 122 секунды. Расчёт не использует playlist timing.
- Повторно сопоставлен `lampac_logs-3.txt`: сегменты 17–21 получили fallback HTTP 200 и локальный HTTP 200; для сегмента 22 fallback с Origin + Referer получил HTTP 403. После seek в браузере появились другие resource IDs; целевой ID `d084...` в cache не появился, локальный endpoint завершился 404.

Изменённые файлы:
- Только документация в рамках этой записи: `WORK_LOG.md`, `PROJECT_STATUS.md` (код не менялся).

Проверки:
- Git refs и текущий HEAD обоих репозиториев прочитаны через GitHub API.
- GitHub Actions #217 для кодового HEAD `740f8a3` — success.
- Исходники `Controller.cs`, `ResourceCache.cs`, AllPlay app и сохранённый HLS bundle просмотрены.
- Runtime-тест после анализа не выполнялся.

Фактические результаты:
- Текущая реализация не располагает временным соответствием resource ID ↔ media sequence/EXTINF.
- По одному только имени `seg-22` нельзя надёжно вычислить позицию seek.
- Initiator подтверждает, что запрос сегмента после seek инициируется цепочкой приложения и HLS-плеера; он не раскрывает фактический target currentTime, выбранный HLS fragment sequence number или URI, соответствующий этому фрагменту.
- Ранее присланный playlist с `EXTINF:4.000` содержит только сегменты 1–16; его принадлежность runtime-сессии из `lampac_logs-3.txt` не подтверждена. Поэтому переносить его длительности на сегмент 22 и объявлять seek 122 ошибочным как установленный runtime-факт нельзя.

Обнаруженные проблемы:
- Жёсткая формула seek не учитывает фактические длительности сегментов, media sequence и discontinuity.
- В `lampac_logs-3.txt` upstream 403 для сегмента 22 остаётся причиной cache miss; неверный seek пока не доказан как первопричина 403.
- Точный runtime bundle `602.3b7abfed.js` отсутствует в исследовательском репозитории.

Принятые решения:
- Не менять формулу на множитель 4 или другое константное значение.
- Не менять HLS playlist rewrite и ResourceCache identity до появления точной временной карты.
- Следующий безопасный технический шаг — диагностически разбирать media playlist и связывать каждый URI/resource ID с media sequence, EXTINF и вычисленным временным интервалом, не меняя выдаваемый playlist. Перед реализацией требуется определить корректную обработку discontinuity, EXT-X-START, byte ranges и нескольких playlist/renditions.
- Для точного анализа runtime версии требуется сохранить bundle `602.3b7abfed.js` из браузерного Network/Cache и приложить его в исследовательский репозиторий либо передать файл.

Статус:
- ВЫПОЛНЕНО И ПРОВЕРЕНО: статический анализ текущей реализации и runtime-лога.
- ВЫПОЛНЕНО И ПРОВЕРЕНО: CI кодового HEAD `740f8a3` — success.
- НЕ ПОДТВЕРЖДЕНО: причина CDN HTTP 403 для сегмента 22; корректный seek target; принадлежность ранее присланного 4-секундного playlist к этой runtime-сессии.
- ЗАПЛАНИРОВАНО: временная карта playlist/resource для диагностики; анализ точного bundle `602.3b7abfed.js`.

Git:
- Рабочая ветка до документационной записи: `fix/miragets-diag-lifecycle`, кодовый HEAD `740f8a32736284412dd0c505e1f54d2e026eb128`.
- Исследовательский HEAD: `smersh16/br:main` — `a6c6eae639de1cc6c0cf2f1ce9be4e03255290bf`.
- Код не изменялся.

Следующий шаг:
Получить точный `602.3b7abfed.js` из того runtime, где был снят Initiator, и/или playlist целевого CDN с сегментами вокруг 17–22 из той же сессии. После этого подтвердить реальную временную позицию сегмента 22 и только затем проектировать диагностический parser/mapping.


## [2026-12-18] — Анализ точного HLS runtime bundle 602.3b7abfed.js

Цель:
Проверить реальную версию HLS bundle, указанную в Initiator проблемного запроса, и установить, как после seeking выбирается media fragment.

Источник:
- Репозиторий: `smersh16/br`, ветка `main`.
- Файл: `mirage/602.3b7abfed.js`.
- Git blob SHA: `6d14d19c8a93940b0aaabbb231bc0ba76e92b20b`.
- Размер: 2,122,301 байт, однострочный minified bundle.
- В bundle присутствует строка версии HLS.js `1.7.4`.

Выполнено:
- Найден и прочитан именно bundle, указанный пользователем в Initiator; ранее записанное отсутствие точного bundle в репозитории теперь неактуально и этим дополнением исправляется.
- В HLS bundle найдена регистрация media event listeners в `onMediaAttached`: media element получает обработчики для seeking/seeked; seek handler принадлежит HLS StreamController.
- В bundle найдена реализация `getNextFragment()`: если не используется отдельная ветка стартового фрагмента, контроллер выбирает фрагмент через `getFragmentAtPosition(position, ...)`; затем использует fragment details и loop-loading checks перед вызовом загрузки.
- Найдена реализация `getFragmentAtPosition()`: она работает с `details.fragments`, `endSN`, `fragmentHint`, `fragPrevious`, `maxFragLookUpTolerance`; для позиционного поиска вызывает внутренний fragment lookup с текущей позицией и tolerance. Это подтверждает, что HLS выбирает фрагмент по временной шкале playlist, а не по имени локального файла `seg-N`.
- В HLS StreamController найдена логика seek/cancel текущего fragment load и сброса/пересчёта состояния загрузки; scheduler после этого заново определяет нужный fragment.
- В app bundle `mirage/app.56333d54.js` найден обработчик `onSeeking`, который при initialized состоянии меняет player state. Он не вычисляет upstream segment index формулой `index * 6 - 10`; это отдельная от MirageTs логика приложения.
- Сопоставление с Initiator stack: цепочка `seeking` → HLS tick/doTickIdle/loadFragment → XHR соответствует механизму в точном runtime bundle.

Фактические выводы:
- После seek HLS выбирает fragment по media timeline, сформированной из playlist details и текущей позиции воспроизведения.
- `frag.sn`/URI выбираемого сегмента определяется HLS fragment lookup; MirageTs не может достоверно восстановить этот выбор по одному имени `seg-N`.
- Формула MirageTs `indexSeg * 6 - 10` не является частью HLS и не соответствует алгоритму выбора HLS fragment. Это независимая эвристика MirageTs для попытки вызвать повторный запрос.
- Для точного восстановления связи нужен mapping playlist URI → resource ID и fragment timing (start/duration/SN/CC), а не только номер сегмента в basename.
- Точный bundle подтверждает общую механику HLS, но сам по себе не раскрывает фактический `media.currentTime`, fragment SN и URI, выбранные в конкретном runtime событии из `lampac_logs-3.txt`; этих значений в имеющемся логе нет.

Не установлено:
- Почему CDN ответил HTTP 403 на первоначальный fallback сегмента 22.
- Какой именно `currentTime`, fragment `sn` и upstream URI HLS выбрал в проблемном запуске после seek.
- Принадлежит ли ранее присланный playlist с `EXTINF:4.000` той же runtime-сессии.

Решения:
- Не менять формулу seek на другой коэффициент.
- Не считать seek причиной первоначального CDN 403: отказ произошёл до вызова seek.
- Следующий обоснованный шаг — добавить только диагностическое сопоставление media playlist URI/resource ID ↔ media sequence/SN ↔ EXTINF duration/start/end ↔ discontinuity sequence/CC. Сначала без изменения HLS ответа и playback behavior.
- Для диагностики seek в runtime также фиксировать фактическую позицию media/currentTime и факт повторного browser request с его upstream URI/resource ID. Не логировать query string, токены, cookie или заголовочные значения.

Статус:
- ВЫПОЛНЕНО И ПРОВЕРЕНО: получен и статически исследован точный HLS bundle из Initiator.
- ВЫПОЛНЕНО И ПРОВЕРЕНО: установлено, что HLS fragment lookup использует playlist timing и position, а не имя `seg-N`.
- НЕ ПОДТВЕРЖДЕНО: фактический HLS target fragment в конкретной runtime-сессии; причина CDN 403.
- ЗАПЛАНИРОВАНО: проектирование безопасной диагностической временной карты в MirageTs.

Git:
- `smersh16/br:main`: файл `mirage/602.3b7abfed.js`, blob SHA `6d14d19c8a93940b0aaabbb231bc0ba76e92b20b`.
- Рабочая ветка: `fix/miragets-diag-lifecycle`, до этой документационной записи HEAD `cad30e60b798e0bdabe40bca072b09fad0749311`.
- Код MirageTs не менялся.

Следующий шаг:
Определить точечный диагностический parser/mapping для media playlist и ресурсных URI. До реализации проверить все влияющие на временную шкалу HLS директивы: `EXTINF`, `MEDIA-SEQUENCE`, `DISCONTINUITY-SEQUENCE`, `DISCONTINUITY`, `BYTERANGE`, `MAP`, `EXT-X-START`, а также master playlist/rendition identity. После этого согласовать минимальный кодовый diff и тесты.


## [2026-12-18] — Повторный разбор поздних событий lampac_logs-3.txt

Цель:
Завершить анализ оставшейся части последнего runtime-лога, особенно двух событий `initial_capture_timeout`, и отделить причины CDN 403 от lifecycle cleanup и служебных сетевых ошибок.

Источники и состояние на момент проверки:
- `smersh16/br:main` HEAD: `42f456830fbca0a7482ccd7e9cfe2c941a8a4b69`.
- `mirage/lampac_logs-3.txt`, blob SHA: `76e1c00ee4d71888542af3546b5510dc366f658f`, 121,258 символов.
- `smersh16/lampac-tizen-mods:fix/miragets-diag-lifecycle` HEAD: `bced52c9365bad1dd455aa897216b73813682705`.
- `mods/MirageTs/Controller.cs`, blob SHA: `47c238494d003ef2b730b3aaca6912ed266d47ab`.
- `mods/MirageTs/ResourceCache.cs`, blob SHA: `36b5b35f0580ced2340bbba938ed2a360bb2b8db`.
- `PROJECT_STATUS.md`, blob SHA до этой записи: `75c0ea501cf200575736840cd71c5f87d21eb344`.
- `WORK_LOG.md`, blob SHA до этой записи: `4898417f915f17954dbb2d94f1b701408faa3fbc`.

Выполнено:
- Повторно прослежена основная сессия `id_file=890571`, trace `0HNQT556ADBP7:00000001`, и локальные запросы trace `0HNQT556ADBOC:00000001`.
- Подтверждено: сегменты 17–21 в локальном cache miss были восстановлены fallback-запросами с Origin + Referer, CDN вернул 200, local-trans вернул 200.
- Для сегмента 22 (`d084...`) fallback с теми же переданными заголовками получил 403 до вызова seek. После seek браузер запросил другие URI/resource IDs: `85ffe...` получил 200 и был сохранён (7,199,741 bytes), следующий `07105...` получил 403. Затем HLS переключался на другие playlist URL: один host `play-revers.live` вернул 403, а `reserve-stream.com` вернул master/media playlist 200; последующие сегменты с этого host сохранялись. Следовательно, отказ сегмента 22 не означает, что весь исходный host или все резервные источники были недоступны.
- В 17:12:47.830 начался новый Video запрос `id_file=890537`; `goMovie()` штатно инвалидировал предыдущую player session (reason=replacement), закрыл старую страницу и очистил ResourceCache. Сразу после закрытия старой страницы callback старой сессии получил `TargetClosedException` / `page_unavailable` при чтении тела ресурса. Это следствие закрытия заменённой страницы, а не `ObjectDisposedException` от HttpContext и не доказательство ошибки нового lifecycle.
- Для `id_file=890537` браузер запросил три HLS manifest URL с разных host-кандидатов: `userplay.live`, `play-revers.live`, `reserve-stream.com`. Все три получили HTTP 403. Успешного playlist response не было, `master_present=false`, `captured_resources=0`; ожидание 15 секунд завершилось `initial_capture_timeout`, session была инвалидирована, endpoint вернул 503.
- Для `id_file=890547` повторился тот же сценарий: три manifest URL (userplay, play-revers, reserve-stream) получили HTTP 403; `master_present=false`, `captured_resources=0`; после 15 секунд — `initial_capture_timeout`, invalidation и HTTP 503.
- Проверен код `goMovie()`: `mediaResponses` увеличивается для media-like GET до проверки HTTP status; поэтому значение 3 в обоих timeout-событиях соответствует трём обработанным manifest responses, в данном случае трём 403. `masterResourceId` присваивается только после успешного response/body processing.
- Проверен счётчик `requestFailures`: он увеличивается в Playwright `RequestFailed` для всех релевантных запросов, включая XHR/fetch. В этих запусках в логах видны намеренно aborted служебные POST-запросы к исключённым endpoint (включая telemetry/stat endpoints); поэтому `request_failures=3` нельзя трактовать как число CDN manifest 403. CDN HTTP 403 фиксируются отдельными `network-response ... status=403`.
- Поиск по актуальному `lampac_logs-3.txt` не выявил `ObjectDisposedException` или ошибки `TraceIdentifier`.

Фактические выводы:
- Два `initial_capture_timeout` — ожидаемый результат защитного таймаута, когда все три доступных в ответе источника не дают успешного HLS manifest. Timeout не является первичной причиной отказа; первичное наблюдаемое событие — HTTP 403 от всех трёх manifest URL в каждой из двух новых player sessions.
- Lifecycle invalidation после timeout работает по назначению: не оставляет предыдущий HLS/resource cache доступным как будто он относится к новому `id_file`.
- `TargetClosedException` старой сессии после replacement — отдельный ожидаемый эффект закрытия страницы; callback перехватывает исключение и фиксирует `page_unavailable`.
- Для сегмента 22 наблюдается выборочный отказ: fallback на целевой URI дал 403, browser retry другого URI на том же host дал 200, следующий URI дал 403, а последующий резервный host смог отдавать playlist и сегменты. Это согласуется с resource/URL-specific отказом, но не устанавливает его внутреннюю причину.
- В логе фиксируются только имена заголовков, не их значения; query/path секретных URL редактируются. Поэтому из этого лога нельзя доказать, какое именно условие CDN вызвало каждый 403. Ранее выполненные A/B тесты Origin/Referer не повторялись.

Не установлено:
- Почему CDN отклоняет три manifest URL в сессиях `890537` и `890547`, хотя browser requests отправляются с обычным набором заголовков; лог не содержит значений заголовков и подписанных URI.
- Почему конкретный URI сегмента 22 получил 403, тогда как другой URI того же host вскоре получил 200.
- Связь между разными `id_file` и пользовательскими действиями вне показанной последовательности запросов; не делать вывод, что это автоматически retries одного и того же эпизода.

Изменённые файлы:
- На этапе анализа код не менялся.
- Документационная запись добавлена в `WORK_LOG.md` и краткий актуальный статус — в `PROJECT_STATUS.md`.

Проверки:
- Повторно прочитаны log3, текущие Git refs, Controller.cs, ResourceCache.cs и существующая документация.
- Сверены обработчики `page.RequestFailed`, `page.Response`, счётчики `mediaResponses/requestFailures/capturedResources` и timeout/invalidation path.
- Новая сборка и runtime-тест не выполнялись; код не изменялся.

Статус:
- ВЫПОЛНЕНО И ПРОВЕРЕНО: разбор причин двух `initial_capture_timeout` по runtime log и коду.
- ВЫПОЛНЕНО И ПРОВЕРЕНО: lifecycle invalidation после replacement/timeout согласуется с наблюдаемыми событиями.
- НЕ ПОДТВЕРЖДЕНО: внутренняя причина CDN 403 для сегмента 22 и manifest URL в сессиях 890537/890547.
- НЕ ПОДТВЕРЖДЕНО: пользовательская причина последовательного появления разных `id_file`.

Git:
- Рабочая ветка: `fix/miragets-diag-lifecycle`.
- HEAD до документационной записи: `bced52c9365bad1dd455aa897216b73813682705`.
- Исследовательский HEAD: `smersh16/br:main` — `42f456830fbca0a7482ccd7e9cfe2c941a8a4b69`.
- Код не изменялся.

Следующий шаг:
Сопоставить 403 manifest/segment ответы с уже имеющимися результатами пользовательских CDN A/B исследований и данными исходных запросов, если они сохранены в репозитории. Не повторять матрицу Origin/Referer и не возвращаться к проектированию parser/mapping без конкретного нового факта. При отсутствии значений подписанных URI/заголовков в артефактах причина 403 остаётся неустановленной.

Документация:
- Эта запись фиксирует фактические события log3; исторические записи о более раннем состоянии оставлены без переписывания.



## [2026-12-18] — Seek position из EXTINF media playlist

Цель:
Убрать эвристику `indexSeg * 6 - 10` и рассчитывать seek для cache miss по фактическим длительностям сегментов из media playlist.

Выполнено:
- В `RewritePlaylist()` добавлен разбор `#EXTINF:<duration>,` с `InvariantCulture`.
- Для каждого segment URI строится позиция по накопленной сумме длительностей предыдущих сегментов.
- Сохранён прежний смысл 4-секундного упреждения: seek = начало текущего сегмента минус `min(4 секунды, длительность текущего сегмента)`. Для постоянных 6-секундных сегментов это алгебраически эквивалентно прежнему `indexSeg * 6 - 10`.
- Для примера пользователя с `EXTINF:4.000`: начало seg-22 = 84s, seek = 80s.
- Связь `resourceId → seekSeconds` сохраняется при переписывании playlist и используется в `WaitCacheFile()`; вычисление по имени `seg-N` и константе 6 удалено.
- Условие `seek > 90` заменено на `seek > 0`: иначе корректный seek 80s для четырёхсекундного плейлиста не выполнялся бы. Существующий cooldown `TryReserveSeek()` сохранён.
- Карта очищается во всех четырёх местах, где очищается ResourceCache/session state: idle cleanup, replacement, initial-capture timeout и initialization exception.
- При неизвестном временном начале (не-VOD playlist с ненулевым MEDIA-SEQUENCE), BYTERANGE, отсутствующем/некорректном EXTINF или URI без EXTINF seek mapping не создаётся/сбрасывается; устаревшая запись для соответствующего resource ID удаляется, старую эвристику fallback не используем.

Ограничения:
- Временная карта рассчитана на VOD либо playlist, для которого начало временной шкалы известно (нет MEDIA-SEQUENCE или sequence=0). Для sliding live playlist с ненулевым MEDIA-SEQUENCE без истории предыдущих сегментов абсолютная позиция не выводится.
- Playlist с BYTERANGE намеренно исключён: текущая идентичность ResourceCache не различает разные byte ranges одного URI.
- Причина первоначального CDN 403 сегмента 22 этим изменением не исправляется и не объясняется; изменение затрагивает только последующий seek/cache-wait путь.

Изменённые файлы:
- `mods/MirageTs/Controller.cs`.

Проверки:
- Повторно прочитан итоговый `Controller.cs`; проверены разбор EXTINF, накопление длительности, привязка resource ID, чтение mapping в WaitCacheFile и все четыре очистки.
- Арифметическая проверка на показанном плейлисте: 21 × 4s = 84s; seek = 84 − 4 = 80s.
- Локальная сборка и runtime-проверка на Lampac/Tizen пока не выполнялись.
- CI для нового commit требуется проверить.

Статус:
- ВЫПОЛНЕНО, НО НЕ ПРОВЕРЕНО: изменение кода опубликовано в рабочей ветке.
- НЕ ПОДТВЕРЖДЕНО: поведение в runtime и отсутствие побочных эффектов на целевом плеере.
- Не менялись CDN header policy, fallback, ResourceCache identity/hash, HLS bundle и причина HTTP 403.

Git:
- Ветка: `fix/miragets-diag-lifecycle`.
- Кодовые commits: `cf6a3d614c69e33809b21da16e86c4a2ab2e0761`, `9101e852327f6a983a7b42936dc67339ea94ddf8`, `a4f362025adfefb2e4ff00fee194a980bd48f97d`, `708b701876c1a92adb740c50baaa59c437949f5e`.
- Документационные commits будут записаны после их публикации.

Следующий шаг:
Проверить GitHub Actions для нового HEAD. После успешной сборки — runtime-проверка на playlist с переменной длительностью и контроль cache miss сегмента 22; убедиться, что лог показывает `timing_source=extinf` и рассчитанное значение, а не старую формулу.


## [2026-12-18] — Устранение CORS preflight для HLS media-сегментов

Цель:
Убрать отдельный OPTIONS preflight перед каждым проверенным `.m4s` сегментом на CDN `*.userplay.live`, не меняя заголовки для manifest, init-сегментов, DRM и других хостов.

Установленная причина:
- В исследовательском bundle `mirage/app.56333d54.js` найден HLS config callback `xhrSetup`: он добавляет нестандартные заголовки к XHR.
- В callback `fetchSetup` также найдено формирование `Accepts-Controls`; фактический Network stack пользователя указывает на XHR loader `openAndSendXhr` из `602.3b7abfed.js`.
- HLS transport bundle только применяет переданные заголовки; место их формирования — app bundle.
- В запросах пользователя OPTIONS содержит `Access-Control-Request-Headers: accepts-controls,authorizations`; GET содержит оба заголовка.
- По ранее выполненным A/B-тестам для проверенных `.m4s` ресурсов на исследованном CDN эти два заголовка не требовались при сохранении Origin и Referer: запросы с Origin+Referer без них проходили. Область вывода ограничена проверенными CDN/ресурсами.

Выполнено:
- В HTML bootstrap, который Mirage добавляет перед кодом iframe, добавлен узкий XHR hook.
- Hook запоминает URL в `XMLHttpRequest.open()` и пропускает вызов `setRequestHeader()` для `Accepts-Controls` и `Authorizations` только если URL — `.m4s` на хосте `*.userplay.live`.
- Для master/media playlist, init `.mp4`, других расширений и других доменов исходное поведение заголовков сохраняется.
- Origin и Referer не изменяются; запрос по-прежнему отправляется браузером напрямую на CDN.
- Внешний bundle и исследовательский репозиторий не изменялись.

Изменённые файлы:
- `mods/MirageTs/Controller.cs`.

Проверки:
- Статически подтверждена точка внедрения bootstrap до HTML iframe и до загрузки его app scripts.
- Node-проверка URL matcher: целевой `.m4s` на `ce-10-3e-r404.userplay.live` совпадает; `.m3u8` и посторонний домен не совпадают.
- CI для новой версии и runtime-проверка на устройстве ещё не подтверждены.
- Ожидаемый runtime-критерий: для сегмента `.m4s` отсутствует OPTIONS, GET остаётся 200; в GET отсутствуют только `accepts-controls` и `authorizations`, Origin/Referer сохраняются.

Ограничения и риски:
- Изменение ограничено `*.userplay.live/*.m4s`; поведение иных CDN не затрагивается.
- До runtime-проверки нельзя утверждать, что preflight устранён в целевом браузере.
- Если CDN для конкретной сессии потребует один из удалённых заголовков, сегментный GET может получить отказ; тогда нужно проверить конкретный ответ, а не расширять исключение автоматически.

Статус:
- ВЫПОЛНЕНО, НО НЕ ПРОВЕРЕНО: hook внесён и опубликован.
- ВЫПОЛНЕНО И ПРОВЕРЕНО: статическая проверка matcher.
- НЕ ПРОВЕРЕНО: сборка CI после этих commits и runtime на Lampac/Tizen.

Git:
- Ветка: `fix/miragets-diag-lifecycle`.
- Commits: `5dc534732e3e8b68c0cf0d5aaa3b54de615cd06f` (внедрение hook), `6259468d9ef0ac988a1879216755a695bd8a0cb4` (исправление экранирования regex).

Следующий шаг:
Проверить CI для актуального HEAD, затем выполнить runtime-проверку одного `.m4s` сегмента: OPTIONS отсутствует, GET=200, Origin/Referer присутствуют, нестандартные заголовки отсутствуют.


## [2026-12-19] — Анализ lampac_logs_6.txt: manifest 403 после старта сервера

Цель:
Проверить, меняется ли результат после перезапуска, уточнить источник HTTP 403 и сопоставить новый runtime-лог с предыдущими попытками для `id_file=890537`.

Выполнено:
- Прочитан `smersh16/br:main/mirage/lampac_logs_6.txt`, blob SHA `9fbb28f2b4b1c4c2ab6f3b0f8a649d80d040b31e`.
- Проверен startup sequence: Chromium запускается; ветка `fix/miragets-diag-lifecycle` загружает commit `68e776fc3bc0b3dddb40d3be37a9c7e6d2d0bb19); MirageTs компилируется и загружается.
- Проверен commit `68e776f`: он только переименовывает локальные переменные в диагностическом блоке 403 для устранения CS0136; сетевую логику не меняет.
- Прослежена последовательность `id_file=890537`: новая Playwright page; ответ endpoint `/movies/` HTTP 200 и JSON с HLS-полями; три manifest GET на разных хостах; все три HTTP 403; HLS исчерпывает URL; timeout и HTTP 503.
- Из диагностических строк 403 установлено: `server=nginx`, `content-length=548`, тело — стандартная HTML-страница nginx 403. Поля `cf-ray`, `cf-mitigated`, `via`, `x-cache` отсутствуют в сохранённом наборе response headers; `X-VD` не показан.
- Сверен User-Agent: входящий запрос Lampac имеет Chrome 159; Playwright BrowserContext использует фиксированный `Http.UserAgent` Chrome 131 и соответствующие client hints Chrome 131. Это подтверждено исходником Lampac Chromium.cs / Http.cs. Само по себе не доказывает причину отказа.
- Проверен lifecycle: MirageTs создаёт `PlaywrightBrowser`, получает page через `NewPageAsync(... keepopen:false)`; в `goMovie()` виден вызов `page.CloseAsync()`, но явного Dispose локального PlaywrightBrowser / закрытия BrowserContext в этом пути нет. Зафиксировано как отдельный потенциальный lifecycle/resource leak, не как установленная причина 403.

Изменённые файлы:
- `PROJECT_STATUS.md`
- `WORK_LOG.md`

Команды и проверки:
- GitHub fetch: `mirage/lampac_logs_6.txt`, `mods/MirageTs/Controller.cs`, `PROJECT_STATUS.md`, `WORK_LOG.md`.
- GitHub commit diff: `68e776fc3bc0b3dddb40d3be37a9c7e6d2d0bb19`.
- Проверен upstream Lampac `Shared/PlaywrightCore/Chromium.cs` и `Shared/Services/HTTP/Http.cs` для контракта User-Agent и BrowserContext.
- Код MirageTs не изменялся; сборка CI отдельно не запускалась. В runtime log видно, что модуль MirageTs скомпилирован и загружен.

Фактические результаты:
- Перезапуск сервера не гарантировал успех: первая показанная после старта попытка для `id_file=890537` снова завершилась тремя manifest 403.
- Ошибка извлечения видео — downstream-результат отказа на manifest: `all manifest URLs exhausted` → `master_present=false` → `initial_capture_timeout` → HTTP 503.
- 403 в log6 имеет nginx signature и не содержит `X-VD: origin_mismatch`; нельзя приравнивать его к ранее A/B-исследованному типу 403.
- Получение JSON с HLS-полями проходит; отказ происходит позже, на CDN manifest GET.

Обнаруженные проблемы / неизвестное:
- В log6 не записаны значения Origin/Referer для manifest GET, фактический egress/proxy и полные response headers; поэтому точное правило nginx, вызвавшее 403, не установлено.
- Разница UA Chrome159 (клиент Lampac) и Chrome131 (Playwright) подтверждена, но не доказана как причина.
- Возможный незакрытый BrowserContext в lifecycle goMovie требует отдельной проверки; причинная связь с 403 не доказана.
- В этом log6 нет успешного воспроизведения после перезапуска для сравнения.

Принятые решения:
- Не менять CDN header policy и не расширять исключения по текущему логу.
- Разделять nginx 403 из log6 и ранее исследованные 403 с `X-VD: origin_mismatch`.
- Следующий диагностический шаг — собрать для manifest GET безопасные значения/признаки Origin, Referer, Sec-Fetch-Site/Mode, proxy/egress и полный набор response headers; отдельно проверить закрытие BrowserContext.

Статус:
- ВЫПОЛНЕНО И ПРОВЕРЕНО: разбор последовательности log6 и источника nginx 403 по сохранённой диагностике.
- НЕ ПОДТВЕРЖДЕНО: конкретное условие отказа nginx.
- НЕ ПОДТВЕРЖДЕНО: причинная связь UA Chrome131 с отказом.
- НЕ ПОДТВЕРЖДЕНО: влияние возможного BrowserContext leak на воспроизведение.

Git:
- Ветка: `fix/miragets-diag-lifecycle`.
- Кодовый commit, загруженный сервером: `68e776fc3bc0b3dddb40d3be37a9c7e6d2d0bb19`.
- Изменения кода MirageTs в этом этапе не вносились.
- Документационные commits: PROJECT_STATUS и WORK_LOG обновлены последовательно; push выполнен через GitHub Contents API.

Следующий шаг:
Сопоставить 403 manifest GET с фактическими Origin/Referer и proxy/egress, не раскрывая подписанные URL; отдельно проверить lifecycle закрытия BrowserContext. Не возвращаться к seek/cache fallback, пока manifest не загружается.



## [2026-12-19] — Синхронизация Playwright User-Agent с Chromium 159

Цель:
Устранить подтверждённое расхождение между входящим браузером Chrome 159 и фиксированным User-Agent/Client Hints Chrome 131, которые выставлялись Playwright BrowserContext.

Выполнено:
- Проверен источник настроек в `smersh16/lampac`: `Shared/Services/HTTP/Http.cs`.
- Проверено, что `Shared/PlaywrightCore/Chromium.cs` передаёт `Http.UserAgent` и `Http.defaultUaHeaders` в `BrowserNewContextOptions`.
- Проверена версия зависимости: `Directory.Packages.props` закрепляет `Microsoft.Playwright 1.65.2`.
- Проверен официальный `browsers.json` для Playwright v1.65.2: Playwright-managed Chromium имеет версию `159.0.8154.6`.
- Обновлены `Http.UserAgent` до Chrome/159.0.0.0 и `Http.SecChUa` до набора Client Hints Chrome 159, совпадающего с предоставленным пользователем сетевым запросом.
- Изменение опубликовано непосредственно в upstream `smersh16/lampac:main`; MirageTs `Controller.cs`, правила CDN-заголовков и HLS pipeline не менялись.

Изменённые файлы:
- В upstream `smersh16/lampac`: `Shared/Services/HTTP/Http.cs`.
- В текущем репозитории: только документация `PROJECT_STATUS.md` и `WORK_LOG.md`.

Команды и проверки:
- GitHub fetch: `Shared/Services/HTTP/Http.cs`, `Shared/PlaywrightCore/Chromium.cs`, `Directory.Packages.props`.
- Проверен официальный Playwright v1.65.2 `browsers.json`: Chromium `159.0.8154.6`.
- Проверен diff commit `d492d5adfc14773466333ac08c445b81341c1279`: изменены только две константы.
- Файл повторно прочитан после commit; обе строки содержат версию 159.
- Для upstream commit не обнаружены GitHub Actions workflow runs и status checks; сборка не подтверждена.

Фактические результаты:
- Новые BrowserContext, использующие Playwright-managed Chromium 159, будут получать UA и Client Hints Chrome 159 вместо Chrome 131.
- Chromium.cs допускает пользовательский `chromium.executablePath`, а на Linux при отсутствии bundled binary использует `/usr/bin/chromium`. Поэтому соответствие фактического исполняемого бинарника версии 159 в конкретной установке ещё нужно подтвердить runtime-логом.
- Устранение 403 не доказано: предыдущий log6 не устанавливал причинную связь между Chrome 131 и nginx 403.

Обнаруженные проблемы:
- Фактический browser.version / версия бинарника и реально отправленные заголовки после обновления пока не проверены.
- Сборка и runtime на целевой установке не выполнялись.

Принятые решения:
- Согласованно обновить User-Agent и Sec-CH-UA, не менять только один заголовок.
- Не менять MirageTs и CDN header policy.
- Проверять эффект на следующем runtime-воспроизведении, не приписывая заранее Chrome 131 причину nginx 403.

Статус:
- ВЫПОЛНЕНО И ПРОВЕРЕНО: изменение опубликовано в upstream `smersh16/lampac:main`.
- ВЫПОЛНЕНО И ПРОВЕРЕНО: соответствие версии Playwright 1.65.2 и bundled Chromium 159 подтверждено upstream metadata.
- ВЫПОЛНЕНО, НО НЕ ПРОВЕРЕНО: runtime UA после обновления.
- НЕ ПРОВЕРЕНО: CI/build и целевое воспроизведение.

Git:
- Upstream repo: `smersh16/lampac`, branch `main`.
- Commit: `d492d5adfc14773466333ac08c445b81341c1279`.
- Текущий репозиторий: `smersh16/lampac-tizen-mods`, branch `fix/miragets-diag-lifecycle`; документационные commits: PROJECT_STATUS `ff93fd1edacf550ebc4f3c7b721829eabcc99690`, WORK_LOG будет добавлен следующим commit.
- Push через GitHub Contents API выполнен; повторное чтение upstream файла подтверждает изменения.

Следующий шаг:
После обновления Lampac снять фактические `User-Agent`, `sec-ch-ua` и `browser.Version` для manifest GET, затем проверить, изменился ли ответ CDN.


## [2026-12-19] — Отмена изменения в smersh16/lampac по указанию пользователя

Цель:
Полностью отменить внесённое ассистентом изменение User-Agent/Client Hints в upstream `smersh16/lampac`; пользователь уточнил, что этот репозиторий не трогаем.

Выполнено:
- Перед отменой проверены HEAD `main`, diff коммита `d492d5adfc14773466333ac08c445b81341c1279` и текущее содержимое `Shared/Services/HTTP/Http.cs`.
- HEAD совпадал с нашим коммитом; diff затрагивал только две константы в одном файле.
- Создан обратный commit `248284e25b26d1094d1a4939f723e44004ab31c9`, восстановивший исходные Chrome 131 значения. История не переписывалась.
- После commit файл повторно прочитан: обе строки совпадают с исходными значениями из родительского коммита исходного изменения; branch HEAD проверен.
- Документация текущего репозитория обновлена, чтобы предыдущая запись о Chrome 159 не воспринималась как текущее состояние upstream.

Изменённые файлы:
- В `smersh16/lampac`: только `Shared/Services/HTTP/Http.cs` (revert восстановил исходное содержимое).
- В `smersh16/lampac-tizen-mods`: `PROJECT_STATUS.md`, `WORK_LOG.md`.

Проверки:
- Подтверждён upstream HEAD: `248284e25b26d1094d1a4939f723e44004ab31c9`.
- Подтверждены исходные строки User-Agent Chrome 131 и Sec-CH-UA Chrome 131.
- Revert commit diff — только восстановление двух констант.

Статус:
- ВЫПОЛНЕНО И ПРОВЕРЕНО: изменение в `smersh16/lampac` отменено; исходные значения восстановлены.
- Документация текущего репозитория обновлена; её commit будет подтверждён повторным чтением.

Git:
- `smersh16/lampac:main`: revert commit `248284e25b26d1094d1a4939f723e44004ab31c9`.
- `smersh16/lampac-tizen-mods:fix/miragets-diag-lifecycle`: PROJECT_STATUS commit `8124bd919360708fc505007f95de99b5b8560d57`; WORK_LOG commit будет указан после публикации.

Следующий шаг:
Не вносить изменения в `smersh16/lampac`. Дальнейшую работу вести только в согласованном репозитории Mirage.


## [2026-12-19] — Playwright lifecycle, Datavex ping и диагностика CDN 403

Цель:
Устранить подтверждённые проблемы владения Playwright BrowserContext и гонки player session; добавить безопасную телеметрию Datavex ping и собрать недостающий контекст для расследования CDN 403. Синхронизировать документацию с фактической EXTINF seek-логикой.

Выполнено:
- В MirageController сохранён PlaywrightBrowser, владеющий активной player page. При замене сессии, неудачном создании page, initial capture timeout, исключении и отсутствии master playlist выполняются закрытие page и PlaywrightBrowser.Dispose() для BrowserContext.
- Создание/замена player session и idle cleanup используют общий SemaphoreSlim; таймер больше не закрывает страницу параллельно с заменой player session.
- Обработчики goMovie() и fallback привязаны к локальной sessionPage, а не к изменяемому глобальному page. Это предотвращает обращение callback старой страницы к новой странице; fallback принимает page конкретной сессии.
- DatavexProbe также сохраняет и освобождает PlaywrightBrowser. В основном плеере и probe добавлена диагностика https://api.datavex.ws/ping/: запрос, UTC/относительное время, method, status, duration, Content-Type или ошибка транспорта. Probe возвращает ping_events; URL, query, cookie, токены и тело ping не записываются.
- Для диагностики fingerprint добавлен browser-fingerprint: JS navigator.userAgent, navigator.platform, UA Client Hints, язык, размеры экрана/окна и DPR.
- В диагностике HTTP 403 добавлены безопасные атрибуты Origin/Referer только в форме scheme + authority, а Authorization/Cookie/Accepts-Controls/Authorizations — только признаки наличия. Значения этих заголовков не выводятся.
- README исправлен: seek использует накопленные EXTINF с preroll до 4 секунд; старая формула segment_index * 6 - 10 больше не описывается как действующая. Добавлены lifecycle, ping, fingerprint и безопасная 403 диагностика.

Изменённые файлы:
- mods/MirageTs/Controller.cs
- mods/MirageTs/README.md

Коммиты кода:
- 305786edfe5e8da42b61422d1b2843948aa1e41a — владение BrowserContext, lifecycle gate, первичная ping-диагностика.
- 635a3d9609a68f8cdf159db519a1bf5ed49743fb — привязка callback/fallback к странице конкретной сессии.
- 1a818accab733912dd7237e63f6c233cc571d60c — browser fingerprint и безопасный контекст 403.
- ff012e6b60c4406bbccd359eac575e11efb947fc — полный безопасный fingerprint в диагностике.
- c50ec2e77a9518ea924368d32517a537740db5c3 — исправление типизации out-параметров в ping callback.
- 9ac3cb559d9ad105300cae8efb911c132c38bc7a — защита probe callbacks и синхронизация сброса session tuple.
- Документация: 53046f511f13fe0889028d37429e71d5067f7d4e, 8e17cee9a4baf1a72995aa39224080e38b9250de.

Команды и проверки:
- GitHub fetch исходников и документации рабочей ветки; повторное чтение изменённого Controller.cs и README.
- GitHub Actions #245 на commit 305786e завершился failure: две ошибки CS1503 — out _ связывался с параметром события типа object, а не с discard/out long.
- GitHub Actions #246 на commit 635a3d9 также завершился failure с теми же двумя ошибками, поскольку исправление ещё не вошло в этот commit.
- В commit c50ec2e обе операции заменены на типизированный out long; для более поздних commits #250/#251 и последующих запусков CI на момент записи ещё выполняется. Итоговый успешный build пока НЕ подтверждён.
- CI workflow собирает модуль против checkout lampac-nextgen/lampac; это компиляционная проверка, не runtime-тест воспроизведения.
- Проверка исходного контракта upstream Playwright: PlaywrightBrowser.Dispose() вызывает закрытие BrowserContext при keepopen:false; upstream репозиторий не изменялся в этом этапе.

Фактические результаты:
- Ошибка компиляции первого патча обнаружена по CI, локализована и исправлена в отдельном commit.
- В коде теперь предусмотрены безопасные события ping и диагностические поля, но фактические HTTP-статусы/интервалы ping можно получить только после запуска обновлённого модуля на целевой установке.
- browser-fingerprint и расширенная 403 диагностика ещё не имеют runtime-лога для анализа.
- Никакой причинной связи ping с сохранением CDN-сессии или устранением 403 пока не установлено.
- CDN header policy, CORS suppression и Mirage.headers не менялись; для этого всё ещё требуется runtime-сопоставление.

Обнаруженные проблемы / ограничения:
- GitHub Actions на исправленном HEAD ещё не завершился успешно на момент этой записи.
- Runtime-проверка BrowserContext cleanup, последовательности player A → player B и поведения idle timer не выполнялась.
- Не проверено, как часто Datavex действительно отправляет ping, какие статусы возвращаются и сохраняется ли ping во время длительной паузы.
- Не установлено, является ли ping условием поддержания CDN playback session.
- 403 fingerprint/origin diagnostics должны быть сняты после развёртывания; причина nginx 403 остаётся неизвестной.

Принятые решения:
- Не менять smersh16/lampac и не менять CDN header policy на основании неполных логов.
- Не считать ping обязательным heartbeat до подтверждения по фактическим запросам/ответам.
- Сохранить только безопасные метаданные; не логировать URL, query, Authorization/Cookie values или тела ping.
- После CI перейти к runtime-проверке; затем решать, нужны ли дополнительные изменения.

Статус:
- ВЫПОЛНЕНО, НО НЕ ПРОВЕРЕНО: изменения Controller.cs и README опубликованы.
- В ПРОЦЕССЕ: CI для последнего исправленного кода.
- НЕ ПРОВЕРЕНО: runtime cleanup, ping, fingerprint, CDN 403.
- НЕ ПОДТВЕРЖДЕНО: связь ping с 403/долгой паузой.

Git:
- Репозиторий: smersh16/lampac-tizen-mods.
- Ветка: fix/miragets-diag-lifecycle.
- HEAD на момент начала обновления документации: 8e17cee9a4baf1a72995aa39224080e38b9250de; дальнейший commit документации WORK_LOG будет указан после публикации.
- Upstream smersh16/lampac не изменялся.

Следующий шаг:
1. Дождаться CI на исправленном коде и устранить оставшиеся ошибки, если появятся.
2. Развернуть собранный модуль и получить browser-fingerprint, datavex-ping, network-response-403.
3. Сопоставить интервалы ping с pause/resume и ответами CDN.
4. Только после этого принимать решение по заголовкам, fingerprint и дальнейшим сетевым изменениям.


## Дополнение к этапу 2026-12-19 — результаты последующих CI

- GitHub Actions #250 для commit c50ec2e завершился failure. Две ошибки CS1503 с out _ были устранены, но сборка выявила новую синтаксическую ошибку в fingerprint JavaScript: неэкранированные двойные кавычки внутри C# verbatim string (CS1010 и последующие каскадные ошибки парсера).
- Исправлено: выражение формирования UA brands использует JavaScript одинарные кавычки внутри C# verbatim string.
- Исправляющий commit: 5a7e3292c1fe0e85bd6a2371ddebd1d2657b7626.
- GitHub Actions #254 для этого SHA на момент записи находится в queued; успешная сборка ещё НЕ подтверждена.
- Ранее запущенные #251 (commit 9ac3cb5), #252 (commit 8e17cee) и #253 (commit 31d427c) относятся к состояниям до исправления fingerprint-литерала и не могут подтверждать актуальный код.
- Статус кода остаётся ВЫПОЛНЕНО, НО НЕ ПРОВЕРЕНО до успешного CI. Runtime-проверок не было.


## Дополнение — подтверждение сборки и синхронизация seek state

- GitHub Actions #255 завершился success на commit 2b9453b2d520388489436d65708bdb33b6d8ef3e. Этот commit содержит кодовую версию 5a7e3292c1fe0e85bd6a2371ddebd1d2657b7626 плюс документационные изменения; сборка MirageTs прошла.
- После этого статический аудит выявил несогласованную синхронизацию tuple curenthsl: lastseek менялся под seekLocker, а idle cleanup сбрасывал tuple под locker. Изменён порядок: TryReserveSeek берёт locker, затем seekLocker; сброс tuple выполняется под locker. Это устраняет гонку между обновлением lastseek и очисткой сессии, не меняя формулу seek.
- Новый commit: fcef8f886c326ea1f6a10ccb6321f0a4ddb47690.
- CI для fcef8f8 на момент записи ещё не подтверждён.
- Успешный #255 не распространяется автоматически на последующий commit fcef8f8. Runtime проверки по-прежнему не было.


## Дополнение — защита от запоздавших callbacks заменённой сессии

- После привязки обработчиков к локальной sessionPage добавлена дополнительная проверка владения: Request/RequestFailed/Response callbacks и route handler игнорируют события, если их page уже не является активной глобальной player page.
- Запоздавший route старой страницы abort-ится; fallback старой сессии прекращается с reason=stale_player_session до обращения к BrowserContext.
- Это предотвращает регистрацию ресурсов старой сессии в уже очищенном/новом ResourceCache и исключает случайное использование нового page для fallback старого ресурса.
- Commit: 4c810834db3f769225ad9d57171ca94540d21de2.
- CI для fcef8f8 (синхронизация tuple/seek locks) и 4c81083 (stale callback guards) на момент записи ещё не завершён; успешная сборка именно этих двух изменений не подтверждена.
- Runtime-тест последовательности player A → замена на B → поздний callback A ещё не выполнен.


## Дополнение — привязка cache wait к player session

- GitHub Actions #257 завершился success на commit fcef8f886c326ea1f6a10ccb6321f0a4ddb47690. Это подтверждает компиляцию синхронизации curenthsl/seek locks.
- В следующем этапе обнаружен остаточный риск: cache wait мог получить ресурс старой сессии, а при смене глобального page продолжить fallback/seek через новую страницу.
- TryDownloadResource/DownloadResourceFallback теперь требуют IPage владельца; fallback прекращается, если эта страница больше не активна.
- WaitCacheFile захватывает page до поиска ресурса, проверяет смену сессии, передаёт тот же page в fallback и отправляет seek только через эту страницу. При смене сессии ожидание завершается с result=stale_player_session.
- Commit кода: 97d1ebb475674c8852e6d916c0a2bd490809bff5; затем уточнено, что page фиксируется до TryGet resource: 9276ccbc15baa851235ba3f3b8da84db9c724f1d.
- README дополнен этим контрактом: 898d57f5604ee6004351984d19c23ad62b9f3076.
- Actions #260 (4c81083), #262 (d6b66bd) и #263 (97d1ebb) на момент записи ещё не завершились; изменения 9276cc и README также ожидают собственного CI. Успешный #257 не подтверждает эти последующие изменения.
- Runtime-тест cache wait при одновременной замене player session пока не выполнялся.


## Дополнение — AllPlay control WebSocket frames и разделение каналов

Исследование:
- Повторно проверен существующий mods/MirageTs/DATAVEX_SPIKE.md. В сохранённом AllPlay bundle подтверждено: WebSocket /ws/ с параметрами sid/v=2.1/t — control-plane канал; входящий config_update с edge_hash обновляет edge_hash, опционально playlist_hash и TTL. Клиент использует эти значения для авторизации HLS-запросов. Это не media-byte transport.
- В том же bundle POST /events — очередь аналитических player events, отправляемая sendBeacon/fetch keepalive; payload содержит buffered events, loadId, client IDs и env. Переданный пользователем POST /events с event_type play/pause согласуется с этим назначением. /events не является подтверждённым источником обновления HLS token.
- GET api.datavex.ws/ping/ — другой endpoint и другой hostname, чем AllPlay aport-as.allarknow.online/ws/ и /events. Эти каналы не объединяются в один heartbeat без дополнительного доказательства. Точная принадлежность ping к активному player flow остаётся предметом runtime capture.
- В Playwright .NET v1.65.2 проверен контракт IWebSocket: доступны FrameSent, FrameReceived, SocketError и Close; IWebSocketFrame предоставляет Text/Binary.

Изменения:
- Добавлены обработчики AllPlay control WebSocket frames для URL с path /ws/ и query-ключами sid, v=2.1, t.
- Логируются направление, JSON type, имена полей, edge_hash_present, playlist_hash_present и числовой ttl; значения hash/token и raw frame не выводятся.
- Логируются socket error и close; endpoint в логах содержит scheme/authority/path, но не query.
- README документирует player-websocket-frame.
- Code commit: 6ca9eee321fdc8cd69b453756a94bcac83d4cc69.
- README commit: a0e9527ae9a714dbf40cb7d8f60fdc1f24531143.

Проверки:
- GitHub Actions #263 success для 97d1ebb4 и #264 success для 9276ccbc: подтверждена компиляция strict cache wait/fallback ownership.
- CI для 6ca9eee3 и последующего README commit ещё не завершён на момент записи.
- Статический анализ DATAVEX_SPIKE.md и официальный API source Playwright .NET v1.65.2; runtime WS frames пока не получены.

Выводы и ограничения:
- /events — аналитическая телеметрия в исследованном AllPlay bundle; предоставленный payload с play/pause это подтверждает для наблюдавшегося запроса.
- /ws/ — control channel для обновления auxiliary edge/playlist auth state в исследованном AllPlay bundle. Реальные config_update frames в текущей Mirage player session ещё не наблюдались.
- api.datavex.ws/ping/ нельзя отождествлять с AllPlay control WebSocket; его необходимость и роль не установлены.
- Связь конкретного Kinogo-fun iframe с сохранённым AllPlay bundle должна быть подтверждена фактическим runtime WS URL/script Initiator.


## Дополнение — удержание player session по control-channel активности и /events

- Предыдущий idle timer обновлял lastreq только в WaitCacheFile. При длительной паузе локальных сегментных запросов он мог закрыть BrowserContext даже при продолжающейся активности upstream ping/AllPlay WebSocket.
- Добавлен TouchPlayerSession: время последней активности обновляется при запросах активной page и при отправке/получении AllPlay control WebSocket frames. Пятиминутный idle cleanup теперь срабатывает после отсутствия сетевой/control-channel активности, а не только после отсутствия локальных сегментов.
- Добавлена безопасная диагностика POST /events для host family allarknow.online: извлекаются только event_type, since, currentTime, paused, pauseDurationMs; ответ логирует status и Content-Type. POST body целиком, token, manifest URL и прочие поля не выводятся.
- Это позволяет сопоставить длительные pause/resume события с control-channel frames и ping, а также не закрывать страницу, пока канал реально активен. Если ping/WS frames не продолжаются, таймер всё равно закроет неактивную сессию через 5 минут.
- Code commit с AllPlay WS frame diagnostics: 6ca9eee321fdc8cd69b453756a94bcac83d4cc69.
- Code commit с TouchPlayerSession и безопасной /events сводкой: b0f9a8178b2df5c8febd42add0e8982697c9c6bb.
- README commit: a34836a9d05530db4ee7ca8f36c4f51f6938b494.
- CI для 6ca9eee3 и последующих изменений b0f9a817 на момент записи ещё не завершён; runtime idle/ping/WS проверка не выполнялась.
- Граница: обновление lastreq доказывает только наличие сетевой/WS активности, но не валидность HLS token и не успешную авторизацию CDN. Это подтверждается только config_update frame и последующим успешным media GET.


## Дополнение — подтверждение сборки activity keepalive и AllPlay events

- GitHub Actions #271 завершился success на commit b0f9a8178b2df5c8febd42add0e8982697c9c6bb. Build every module завершился Build succeeded / 0 Error(s).
- Это подтверждает компиляцию TouchPlayerSession, обновления idle timestamp по Request/WS frames и безопасной сводки POST /events.
- Следующий code commit fca43fc377c299519e63c4d526e40f2809176f6d добавил отдельную диагностику OPTIONS preflight для userplay.live .m4s и X-VD в allowlist 403 response headers. CI #275 для него ещё выполняется.
- Последний README commit 47157224b0f139a8e39ce1786eb0f5295c530d65 документирует network-preflight; его CI #276 ожидает выполнения.


## Дополнение — подтверждение сборки preflight / X-VD diagnostics

- GitHub Actions #275 завершился success на последнем кодовом commit fca43fc377c299519e63c4d526e40f2809176f6d.
- Build every module: Build succeeded, 0 Error(s); workflow завершился success.
- Подтверждена компиляция безопасного OPTIONS preflight логирования для userplay.live .m4s и включения X-VD в allowlist 403 response headers.
- Последующие изменения были только документационными; код после fca43fc не менялся.
- Runtime CORS/preflight и повторный 403 на CDN ещё не проверены — нужен запуск обновлённого модуля и новый лог.


## 2026-12-19 — Повторный сквозной аудит причины CDN 403 (AllPlay ↔ MirageTs ↔ Lampac)

### Подтверждённые наблюдения

- lampac_logs-4.txt: успешная сессия id_file=890571 получала /movies JSON с корневыми полями pnr/pnk/pnw/pnc и открывала WebSocket на aport-as.allarknow.online. Master/media playlist, init и сегменты первоначально загружались успешно. Позднее конкретный .m4s для segment_index=29 получил 403 и в прямом browser GET, и в fallback. Команда seek была отправлена уже после первого fallback 403; следовательно, seek не вызвал исходный отказ.
- В той же серии id_file=890537: ответ /movies содержал hlsSource, но не содержал pnr/pnk/pnw/pnc. Вместо control WebSocket наблюдалось соединение с echo.websocket.org, строка которого присутствует в AllPlay bundle как отдельный hardcoded endpoint. Все три manifest URL (userplay, play-revers, reserve-stream) получили 403.
- lampac_logs_6.txt повторяет для id_file=890537 тот же профиль: /movies HTTP 200 и hlsSource, затем три manifest GET с nginx 403, без X-VD: origin_mismatch; это не downstream cache-wait/fallback ошибка.
- log_site.txt содержит реальные исходные GET .m3u8 и .m4s с Origin, Referer, Accepts-Controls, Authorizations, UA и Client Hints. Следовательно, нестандартные заголовки присутствуют не только на .m4s, но и на .m3u8 в этом пользовательском capture.
- Ранее проведённые A/B тесты изолировали Origin/Referer и дополнительные заголовки для конкретных media/init ресурсов. Их результат нельзя автоматически распространять на master/media playlist: отдельной матрицы Accepts-Controls/Authorizations для .m3u8 не было.
- AllPlay bundle использует getStreamToken/waitStreamToken; config_update с edge_hash обновляет edge/playlist token state и TTL. /events — отдельная очередь playback telemetry, не источник hlsSource или WS token refresh.
- events.txt показывает playback telemetry после длительной паузы; она не содержит HTTP status CDN GET и сама по себе не доказывает, что конкретный manifest/segment был принят.
- Datavex api.datavex.ws/ping/ относится к отдельному embed/probe path. Его нельзя объединять с AllPlay aport-as.../ws или /events как одну цепочку авторизации userplay CDN.

### Сквозной анализ Lampac

- BaseOnlineController.proxy использует ProxyManager.Get(), а ProxyManager.Get() возвращает BaseGet().proxy; proxy_data также получает BaseGet().data. При обычной конфигурации это один и тот же выбранный proxy. Само разделение httpHydra/Playwright не доказывает разные egress IP. Если включён RCH, httpHydra получает rch, тогда как Playwright NewPageAsync использует proxy tuple; фактическое состояние RCH в пользовательском конфиге неизвестно.
- /movies/{id} вызывается внутри Playwright route и сохраняет исходные POST body/headers; Mirage заменяет numeric ID на выбранный id_file. Ответ JSON передаётся странице без изменения содержимого. В логах не сохранены исходный numeric path ID и значения POST body, поэтому нельзя доказать, что backend получил ожидаемый file ID/body только по строке route-movie.
- Playwright BrowserContext в upstream smersh16/lampac по-прежнему использует Chrome 131 Windows UA/Client Hints. Это подтверждено Http.cs и Chromium.cs; входящий Lampa UA Chrome 159 Android — отдельный контекст. Успешная сессия 890571 в том же процессе показывает, что UA mismatch не является достаточным объяснением всех 403.
- goMovie() не передаёт init.headersList в NewPageAsync; конфигурационный Mirage.headers не становится автоматически заголовками Playwright page. Даже передача через NewPageAsync(headers) использовала бы SetExtraHTTPHeadersAsync и не меняла бы BrowserContext UA/JS fingerprint. Не менять это без доказательства конкретного отсутствующего заголовка.
- Origin/Referer в успешной сессии log4 были среди пяти сохранённых имён заголовков. В старом log6 значения/признаки Origin, Referer, Accepts-Controls, Authorizations для неуспешных manifest GET не сохранены; поэтому нельзя объявить ни origin mismatch, ни отсутствие custom auth доказанной причиной.
- Generic nginx 403 (548-byte HTML, без X-VD) отличается от A/B отказов X-VD: origin_mismatch. Их нельзя считать одной причиной.

### Наиболее сильная гипотеза, но ещё не доказанная

Для немедленных manifest 403 сессии 890537 наиболее сильная связь — ответ /movies без pnr/pnk/pnw/pnc, отсутствие ожидаемого AllPlay control channel и вероятное отсутствие/невалидность динамических Accepts-Controls/Authorizations значений. Это согласуется с фактическим source-site capture, где эти заголовки присутствуют и на .m3u8. Но в старом log6 нет значений authorizations_present/accepts_controls_present для отказавшего GET, поэтому статус причины — вероятная, требуется подтверждение, не доказанная.
Для segment_index=29 в сессии 890571 возможна проблема конкретного URL/edge token после некоторого времени; WS frames в старом логе отсутствуют. Значение pnw=90 из отдельного sample response не трактуется как TTL: срок актуальности в inspected client обновляется по полю ttl входящего config_update.

### Исправление кода

- RememberResourceRequestHeaders раньше сохранял только пять стандартных заголовков. Это теряло реально используемые AllPlay Accepts-Controls и Authorizations, а также Client Hints/Sec-Fetch при прямом fallback.
- Allowlist расширен: Authorization, Authorizations, Accepts-Controls, Cache-Control, Pragma, Priority, Sec-CH-UA, Sec-Fetch и ранее поддерживаемые заголовки.
- Диагностика network-request-headers / network-response-headers теперь показывает имена этих заголовков, но не значения.
- Fallback передаёт custom authorization headers только если они действительно были в browser request/session snapshot; Cookie вручную не копируется, BrowserContext APIRequestContext использует свой cookie storage.
- Это исправляет подтверждённую неполноту fallback-заголовков, но не доказывает и само по себе не устраняет прямой browser manifest 403.
- Code commit: a8bcbd3251358914ce78655172c0a878b5a992d3.
- README commit: b214a88bde3a1fa281aef96f3cdb89f12f37ee19.
- CI #281 для code commit на момент записи выполняется; runtime не проводился.
- Upstream smersh16/lampac не изменялся; его HEAD проверен как 248284e25b26d1094d1a4939f723e44004ab31c9.

### Что требуется для окончательного установления причины

Нужны именно факты уже добавленной диагностики для неуспешного manifest GET: origin, referer, authorization_present, authorizations_present, accepts_controls_present, UA/CH, response X-VD и server headers; одновременно — /movies root keys и входящие AllPlay WS config_update frames (edge_hash_present, playlist_hash_present, ttl_seconds). Если эти headers отсутствуют при наличии правильного Origin, это подтвердит гипотезу о неполной auth config. Если они присутствуют, надо исследовать URL-specific/edge/IP validation, не приписывая отказ заголовкам.


## 2026-12-19 — Отмена подавления AllPlay headers для .m4s

- Повторная сверка log_site.txt показала, что исходный клиент отправляет Accepts-Controls и Authorizations также на .m4s и выполняет перед GET OPTIONS preflight. В захвате OPTIONS ответил 204.
- Предыдущий Mirage XHR hook удалял эти заголовки для *.userplay.live/*.m4s, чтобы избежать preflight. Это меняло поведение относительно исходного AllPlay клиента. Ранее выполненные A/B тесты показали, что заголовки не требовались на отдельных проверенных .m4s URL, но не доказывали необязательность для всех сегментов/сессий.
- Подавление заголовков удалено. Теперь browser GET сохраняет исходные Accepts-Controls/Authorizations, а OPTIONS preflight разрешён и диагностируется как штатный этап. Fallback allowlist, добавленный в commit a8bcbd32, сохраняет эти заголовки, если они присутствуют в browser request.
- Это устраняет подтверждённое расхождение с исходным клиентом и является обоснованным исправлением. Не утверждать, что это уже доказанно устраняет segment 29 403 до runtime.
- Code commit: 0317da606d2f66aa08e9d54977ee3a7ac70516e6.
- README commit: 4fff3dd49d8e184ae866ffcf1588fae72efc60b3.
- GitHub Actions #285 для code commit на момент записи выполняется.
- Ранее CI #281 (a8bcbd32), #282 (b214a88b), #283 (608ad006) и #284 (8682b99e) завершились success.


## 2026-12-19 — Уточнение manifest 403 по отсутствию preflight и усиление диагностики /movies

### Новое сопоставление логов

- Полный поиск по lampac_logs_6.txt дал ноль OPTIONS-запросов; при этом три GET .m3u8 к userplay.live, play-revers.live и reserve-stream.com реально отправлены и все получили 403.
- log_site.txt содержит OPTIONS перед GET .m3u8; Access-Control-Request-Headers включает accepts-controls,authorizations, а последующий GET содержит оба заголовка.
- Для свежей Playwright BrowserContext из log6 объяснение через ранее заполненный preflight cache маловероятно. В совокупности с отсутствием pnr/pnk/pnw/pnc в /movies response и отсутствием AllPlay control WS это сильное косвенное подтверждение, что failed manifest GET не отправлял AllPlay Accepts-Controls/Authorizations.
- Наиболее вероятная причина немедленных manifest 403 для id_file=890537: неполная AllPlay auth config из /movies response приводит к отсутствию control/token state и нестандартных auth headers; CDN отклоняет manifest GET. Это ещё не абсолютное доказательство серверной причины, поскольку старый log6 не сохранял headers failed GET и body nginx не содержит код причины.
- A/B тесты Origin/Referer не закрывали необходимость Accepts-Controls/Authorizations для .m3u8. Их нельзя использовать для исключения этих заголовков на manifest.
- Для segment_index=29 в log4 исходная причина отдельно не установлена. Mirage ранее имел XHR hook, удалявший AllPlay custom headers на .m4s; он удалён в commit 0317da60. Fallback allowlist расширен в a8bcbd32. Эти изменения восстанавливают fidelity исходного клиента, но не доказывают, что именно suppression вызвал исторический 403 segment 29.

### Дополнительные изменения диагностики

- network-preflight расширен с только .m4s на userplay.live .m3u8/.m4s/.mp4, чтобы видеть OPTIONS перед manifest и init GET.
- JsonShape теперь отдельно фиксирует pnr_present, pnk_present, pnw_present и pnc_count без значений.
- route-movie теперь логирует numeric source_path_id, target_path_id и rewrite_applied; полный URL/токены не выводятся.
- Code commit: 079f34cb9c62ffab42bd43d5e64ce5b7b720e4a1 — CI #289 success.
- Code commit: da085b9269463ee6a1f272569f2c22fc86942027 — CI ожидает запуска/завершения на момент записи.
- README commit: f772f4d6fdfde32a1e6055e4fbee5708fd67ac79.
- Предыдущий code commit 0317da606d2f66aa08e9d54977ee3a7ac70516e6 прошёл CI #285 success.


## CI update — 2026-12-19

- GitHub Actions #291 завершился success на code commit da085b9269463ee6a1f272569f2c22fc86942027; Build every module = success.
- GitHub Actions #289 завершился success на code commit 079f34cb9c62ffab42bd43d5e64ce5b7b720e4a1; Build every module = success.
- GitHub Actions #285 завершился success на code commit 0317da606d2f66aa08e9d54977ee3a7ac70516e6; Build every module = success.
- После da085b92 кодовые изменения не вносились; последующие изменения только документационные.
- Runtime не выполнялся. CI подтверждает компиляцию, но не подтверждает, что CDN 403 устранён.


## 2026-12-19 — Контролируемый A/B/C-тест маршрута /movies

Цель:
- Разделить влияние переписывания numeric ID и способа отправки POST /movies на получение AllPlay-конфигурации.

Основание:
- Успешный HAR содержит POST /movies/890602 с Borth и ответом с pnr/pnk/pnw/pnc.
- Неуспешный runtime log7 показывает исходный source_path_id=890602, target_path_id=890537, rewrite_applied=true; /movies response не содержит pnr/pnk/pnw/pnc.
- В текущей реализации MirageTs этот POST проходит через Route.FetchAsync с переписанным URL. Поэтому предыдущие данные не позволяли отдельно проверить ID rewrite и transport.

Выполнено:
- Добавлен временный query-параметр movie_route_test для GET /lite/mirage/video; режимы требуют debug=true и проверяемое значение A/B/C.
- A: исходный path ID без переписывания, браузерный Route.ContinueAsync().
- B: целевой id_file через Route.ContinueAsync(new RouteContinueOptions { Url = newUrl }).
- C: целевой id_file через прежний Route.FetchAsync.
- При активном тестовом режиме принудительно создаётся новая player session, чтобы не получить ранее закешированный HLS.
- Добавлена безопасная диагностика имён корневых полей JSON POST body, наличия/длины Borth, HTTP status, корневых JSON keys и имён response headers Borth/pn. Значения body, Borth, token и response headers не логируются.
- Обычный режим без movie_route_test оставлен на прежнем Route.FetchAsync пути.
- Обновлена документация MirageTs с описанием режимов и порядка запуска.

Изменённые файлы:
- mods/MirageTs/Controller.cs
- mods/MirageTs/README.md

Коммиты:
- 3c68d597349b07e8c4bf8c1b9233e9b7fa8d4c36 — первичная реализация A/B/C.
- 12a8aee2d878a25a676e19ecd673560920578ae7 — исключён небезопасный fallback-разбор POST body; диагностируются только JSON property names.
- 0b3356488aa26536d98e5e3181714bc44dfdc947 — документация режимов.

Проверки:
- GitHub Actions #297 для первичной реализации и #298 для актуального кода запущены; на момент записи выполняются.
- Шаги checkout, setup .NET и Check JSON в #298 завершились success; Build every module ещё выполняется.
- Runtime-тесты A/B/C не запускались.
- Изменения в upstream smersh16/lampac не вносились.

Фактические результаты:
- Пока подтверждено только наличие трёх раздельных ветвей выполнения в коде; результат компиляции ожидается от CI.
- Причина CDN 403 остаётся неустановленной до получения runtime-логов A/B/C.

Статус:
- ВЫПОЛНЕНО, НО НЕ ПРОВЕРЕНО: диагностический код и документация опубликованы.
- В ПРОЦЕССЕ: CI актуального кода.
- ЗАПЛАНИРОВАНО: выполнить A, B и C с одинаковыми id_file/token_movie и сопоставить /movies config, control WS и manifest status.

Следующий шаг:
- Дождаться GitHub Actions #298.
- При успешной сборке развернуть этот диагностический модуль и выполнить три отдельные попытки A/B/C с одним token_movie и id_file.
- Передавать только очищенный фрагмент [Mirage], не URL и не секретные значения.


## CI correction — 2026-12-19

- GitHub Actions #298 для commit 12a8aee2 завершился failure на сборке MirageTs.
- Фактическая ошибка компилятора: CS8076 / CS8361 — условное выражение в двух interpolated strings требовало явных скобок.
- Ошибка была в диагностических строках Video() и goMovie(); логика A/B/C не менялась.
- Исправление опубликовано в commit 48759e7923f89acbfcd0f70bc449b19f742d5266: условные выражения заключены в скобки.
- GitHub Actions #302 завершился success на commit 48759e7923f89acbfcd0f70bc449b19f742d5266; шаг Build every module — success. Компиляция всех модулей подтверждена.
- CI #300/#301 относится к документационным commits, содержащим предыдущую некомпилируемую версию кода; их результаты не могут подтверждать исправленный commit.
- Runtime не запускался. До успешного #302 сервер не обновлять.


## 2026-12-19 — Анализ runtime log8 (попытки без A/B/C)

Цель:
- Проверить, был ли запущен контролируемый тест после установки диагностической версии, и сопоставить новые runtime-данные с HAR и log7.

Источник:
- smersh16/br, mirage/lampac_logs-8.txt, ref main.
- GitHub blob SHA: 5b67c4baa0e754f2f8f05c2439fac75676003ddd.

Подтверждено:
- Сервер загрузил MirageTs из ветки fix/miragets-diag-lifecycle, commit beb659e19f1ea5f19f6966eaee42e0c00044e011; в логе есть строки обновления модуля и loaded module: MirageTs.
- Во всех четырёх сессиях video-request query_keys не содержат movie_route_test; значение movie_route_test=disabled. Следовательно, A/B/C не запускались, все запросы прошли по штатному Route.FetchAsync.
- В трёх сессиях target id_file=890537, в одной — 890547. Во всех четырёх source_path_id=890602.
- Для всех /movies запросов: Borth присутствует, длина 153; response status 200; response headers Borth и pn присутствуют; JSON root содержит skipTime, removeTime, hlsSource, tracks, hasEmbeddedAds, type, autoplay, time, но не содержит pnr/pnk/pnw/pnc.
- Во всех четырёх сессиях AllPlay control WebSocket отсутствует; открывается только echo.websocket.org с allplay_control_candidate=False.
- Manifest-запросы на зеркала получают HTTP 403; AllPlay переключает зеркала и исчерпывает manifest URLs.
- POST fetch к aport-as получает HTTP 403 с X-VD=token_decrypt. В этих запросах Origin и Referer соответствуют aport-as; Accepts-Controls и Authorizations присутствуют; Authorization и Cookie отсутствуют.
- После неудач player завершается initial_capture_timeout, endpoint возвращает 503.

Интерпретация:
- Отсутствие Borth на запросе /movies исключено как причина именно этих сессий: диагностически Borth присутствует и при отправке запроса.
- Отсутствие Origin/Referer/Accepts-Controls/Authorizations также не объясняет наблюдаемый token_decrypt: все эти заголовки присутствуют.
- Наличие response headers Borth/pn само по себе не подтверждает выдачу AllPlay control-конфигурации: JSON pnr/pnk/pnw/pnc по-прежнему отсутствуют.
- Так как movie_route_test отключён, log8 не позволяет различить влияние подмены ID и Route.FetchAsync. Причина token_decrypt и CDN 403 остаётся неустановленной.
- Поля POST body обозначены диагностикой как non_json_body; схема тела в log8 не раскрыта. Не делать выводов о корректности или содержимом body.

Изменённые файлы:
- Только документация будет обновлена после анализа; код не менялся в этом этапе.

Статус:
- ВЫПОЛНЕНО И ПРОВЕРЕНО: диагностическая версия действительно развернута; обычный режим воспроизводит отсутствие AllPlay config и 403.
- НЕ ВЫПОЛНЕНО: runtime A/B/C.
- НЕ УСТАНОВЛЕНО: точная причина X-VD=token_decrypt.

Следующий шаг:
- При debug=true выполнить три отдельных запроса к /lite/mirage/video с одинаковыми id_file=890537 и token_movie, добавив movie_route_test=A, затем B, затем C.
- Проверить в video-request, что query_keys включает movie_route_test, а в route-movie test_mode равен A/B/C соответственно.
- Сопоставить /movies response shape, control WebSocket и manifest status. Не передавать секретные значения.


## 2026-12-19 — Сохранение анализа HAR `3kinogo-fun_clean.har` и текущей точки расследования

Цель:
- Зафиксировать результаты нового HAR и сопоставление с текущей диагностикой MirageTs, чтобы продолжить расследование в следующем сеансе без повторного анализа.

Источник HAR:
- Репозиторий: `smersh16/br`, ветка `main`.
- Файл: `mirage/3kinogo-fun_clean.har`.
- Git blob SHA: `25ade23cb728860255e53a31bb595753b277d598`.
- 178 entries.
- `fileList` найден в HTML response entry index 90 (host `aport-as.allarknow.online`, path `/`, HTTP 200), а не в ожидаемом embed HTML.
- Секретные значения из HAR не сохраняются в этой записи.

### Подтверждённое содержимое fileList и пять POST /bnsi/movies

`fileList.active`:
- ID 890602 — S1E8, LostFilm, WEB-DL.

Пять POST-запросов в порядке HAR:

| № | ID | Эпизод | Озвучка | Качество | HTTP |
|---:|---:|---:|---|---|---:|
| 1 | 890602 | S1E8 | LostFilm | WEB-DL | 200 |
| 2 | 890537 | S1E1 | LostFilm | WEB-DL | 200 |
| 3 | 890547 | S1E2 | LostFilm | WEB-DL | 200 |
| 4 | 890164 | S1E2 | HDrezka Studio | WEB-DL | 200 |
| 5 | 890316 | S1E8 | HDrezka Studio | WEB-DL | 200 |

Времена запросов:
- 890602 — 2026-12-19T14:13:46.288Z
- 890537 — 2026-12-19T14:13:50.109Z
- 890547 — 2026-12-19T14:14:09.119Z
- 890164 — 2026-12-19T14:14:23.542Z
- 890316 — 2026-12-19T14:14:42.813Z

Для всех пяти POST:
- Response HTTP 200.
- Одинаковый набор корневых JSON keys: `autoplay, hasEmbeddedAds, hlsSource, pnc, pnk, pnr, pnw, removeTime, skipTime, time, tracks, type`.
- `hlsSource`, `pnr`, `pnk`, `pnw`, `pnc` присутствуют во всех пяти ответах.
- Request form fields первого POST включали `_ref, audio, autoplay, av1, lid, subtitle, token`; у последующих в HAR присутствовали `_ref, autoplay, av1, lid, token`, а `audio` и `subtitle` отсутствовали. Значения полей не сохранять/не выводить.
- Нельзя утверждать, что request body у всех пяти запросов одинаковый.

### Playlist результаты

- В HAR обнаружено 18 playlist requests.
- Для всех пяти POST сопоставлен master playlist HTTP 200.
- Master после 890602: host `ce-10-3e-r404.userplay.live`.
- После 890537: `91-3f-55-r406.userplay.live`.
- После 890547, 890164, 890316: `ce-10-3e-r404.userplay.live`.
- Media playlist HTTP 200 явно обнаружены после 890537 (27030 bytes), 890547 (26778 bytes), 890164 (26778 bytes), 890316 (41358 bytes).
- Для 890602 отдельный media playlist в текущем разборе не установлен.
- В HAR не обнаружены подтверждённые загрузки media segments `.m4s`/`.mp4`; HAR доказывает ответы API и playlist, но не полноценное декодирование/воспроизведение видео.
- Служебные 204 рядом с playlist — не считать ошибкой воспроизведения.

### Выводы из HAR

- ID в `/bnsi/movies/{id}` соответствует конкретной комбинации эпизода и озвучки; это не только ID фильма/сериала.
- Kinogo успешно обслужил переключение пяти вариантов в одной сессии: все POST и сопоставленные master playlists вернули 200.
- Данные поддерживают корректность fileList ID mapping и показывают успешный baseline поведения самого Kinogo.
- Это не доказывает эквивалентность browser request и MirageTs `Route.FetchAsync`, не объясняет `token_decrypt` и не доказывает загрузку всех media segments.

### Сопоставление с неуспешным Lampac runtime log8

Источник:
- `smersh16/br/main/mirage/lampac_logs-8.txt`.
- Git blob SHA: `5b67c4baa0e754f2f8f05c2439fac75676003ddd`.

Подтверждено в log8:
- Четыре сессии, `movie_route_test=disabled`; A/B/C не запускался.
- Во всех сессиях source_path_id=890602; три target id_file=890537, один 890547.
- Borth присутствовал, длина 153.
- POST /movies отвечал HTTP 200, но JSON не содержал `pnr/pnk/pnw/pnc`; response headers Borth/pn присутствовали.
- AllPlay control WebSocket отсутствовал; наблюдался только echo.websocket.org.
- Manifest requests к зеркалам завершались HTTP 403.
- POST fetch к `aport-as` завершался HTTP 403 с `X-VD: token_decrypt`; Origin, Referer, Accepts-Controls и Authorizations присутствовали, Authorization и Cookie отсутствовали.
- Затем `initial_capture_timeout`, endpoint 503.

Интерпретация:
- Для этих сессий отсутствие Borth исключено.
- Отсутствие Origin/Referer/Accepts-Controls/Authorizations не объясняет зарегистрированный `token_decrypt`, поскольку эти заголовки были.
- Наличие response headers Borth/pn не эквивалентно наличию AllPlay JSON config.
- Body в log8 обозначен как `non_json_body`; его точная схема неизвестна.
- Поскольку A/B/C отключён, log8 не разделяет влияние ID rewrite и способа отправки POST.
- Точная причина `X-VD: token_decrypt` и отдельного CDN manifest 403 не установлена.

### Предшествующие факты, необходимые для дальнейшего расследования

- В main `Controller.cs` и в diagnostics branch обычный маршрут POST /movies переписывает завершающий numeric ID на `id_file`, оставляя исходный POST body; штатный путь использует `Route.FetchAsync`, затем `FulfillAsync`.
- A/B/C режимы в рабочей ветке:
  - A — исходный source ID, `Route.ContinueAsync()`.
  - B — target `id_file`, `Route.ContinueAsync(new RouteContinueOptions { Url = newUrl })`.
  - C — target `id_file`, `Route.FetchAsync`.
  - Тест требует `debug=true`; обычный путь без параметра не меняется.
- Сравнение B/C предпочтительно для оценки различия способов отправки при одном target ID. A/B менее строго, если source и target ID относятся к разным эпизодам/озвучкам.
- В HAR первый POST имеет audio/subtitle, последующие не имеют; при runtime-сравнении учитывать фактические form field names, не раскрывая значения.
- Не менять headers, UA, Borth, CDN policy или playback logic до A/B/C и сравнения формы запроса/ответа.

### Текущая проверка репозитория в этом сеансе

- Рабочий репозиторий: `smersh16/lampac-tizen-mods`.
- Рабочая ветка: `fix/miragets-diag-lifecycle`.
- `PROJECT_STATUS.md` blob SHA на момент чтения: `ae2457bb929827e3d17e92fbcb303aaad3b2e090`.
- `WORK_LOG.md` blob SHA на момент чтения: `45f731afc8451333336b0e0d41843e1a475bf3ed`.
- `mods/MirageTs/Controller.cs` blob SHA на момент чтения: `a57568e4202584428c793ea342c16442ffefdb00`.
- В более позднем относительно прежнего контекста code commit `bb68a7edf7309c653b548220c8853b69c897479e` обнаружена смена Kinogo host с `kinogo-go.tv` на `kinogo-fun.tv` в referer, route condition и стартовом URL. Это подтверждено diff; не следует путать с причиной 403.
- Ветка содержит также более поздний workflow commit `9bedc20e0b35f0dbd97dc6c3b135368827bde6c2`, добавляющий build на push в любую ветку.
- Точный текущий branch HEAD в рамках этого чтения отдельно не установлен; не фиксировать SHA HEAD как подтверждённый без дополнительной проверки.
- `PROJECT_CONTEXT.md` и `DECISIONS.md` в этой ветке не найдены (404); новые документы формально не создавались.
- Upstream `smersh16/lampac` не изменялся в этом этапе.

Статус:
- ВЫПОЛНЕНО И ПРОВЕРЕНО: разбор HAR и сопоставление с log8 сохранены как результаты анализа.
- НЕ ВЫПОЛНЕНО: runtime A/B/C.
- НЕ УСТАНОВЛЕНО: точная причина `token_decrypt` и manifest 403.
- Код MirageTs в рамках этого этапа не менялся.

Следующий шаг:
1. Проверить актуальный HEAD/ветку и CI после последних изменений.
2. Выполнить A, B и C с контролируемым одинаковым `token_movie` и target `id_file`; убедиться, что test_mode действительно включён.
3. Для каждого варианта безопасно сопоставить form field names, Borth presence/length, response JSON keys и presence flags `pnr/pnk/pnw/pnc`, control WS и manifest status.
4. Отдельно отметить, что audio/subtitle отсутствуют в последующих POST HAR запросах, и проверить, соответствует ли это выбранному варианту в runtime.
5. Не делать вывод о причине 403 до результата контролируемого сравнения.

## 2026-12-19 — Переключение штатного POST /movies на вариант B

Цель:
- Сделать браузерный URL rewrite (вариант B) штатным способом отправки запроса Kinogo `/movies/{id}` вместо `Route.FetchAsync`, чтобы проверить его на сервере без диагностического query.

Выполнено:
- В `mods/MirageTs/Controller.cs` изменена маршрутизация POST `/movies/`:
  - `movie_route_test` не задан (`routeMode=normal`) — `ContinueAsync(new RouteContinueOptions { Url = newUrl })`;
  - `movie_route_test=B` — тот же browser Continue URL rewrite;
  - `movie_route_test=A` — исходный URL через `ContinueAsync()`;
  - `movie_route_test=C` — прежний `FetchAsync` + `FulfillAsync`.
- Лог transport теперь отражает `browser_continue` для normal/A/B и `fetch` только для C.
- Не менялись POST body, заголовки, UA, Borth, CDN handling, seek или playback lifecycle.

Изменённые файлы:
- `mods/MirageTs/Controller.cs`.
- `PROJECT_STATUS.md`.
- `WORK_LOG.md`.

Команды и проверки:
- Повторно прочитан актуальный branch ref до изменения: HEAD `9e98e9464f987ba8c77d4b91ae5ad4c8813dd423`.
- Controller до изменения blob SHA `a57568e4202584428c793ea342c16442ffefdb00`.
- После изменения GitHub commit `b9af94f79ed54cd17ddac013ba59a4ff3498b991`, blob SHA `6704b48dd20798fb41422bdee5379546ffdb65c6`.
- Файл повторно прочитан из GitHub; ветвление normal/B/A/C подтверждено по исходному тексту.
- CI и серверный runtime для нового commit пока не проверены.

Фактические результаты:
- Обычный режим теперь использует вариант B, а не C.
- Диагностические A и C сохранены для контролируемого сравнения.

Обнаруженные проблемы:
- Прежние 403 и `X-VD: token_decrypt` не объяснены окончательно.
- Успешная компиляция нового commit и runtime ещё не подтверждены.

Принятые решения:
- Не менять сопутствующие заголовки/транспортные параметры и не смешивать несколько экспериментов.
- Первый серверный тест выполнять штатным запросом без `movie_route_test`; по логу удостовериться, что `routeMode=normal` использовал `browser_continue`.

Статус:
- ВЫПОЛНЕНО И ПРОВЕРЕНО: изменение отправлено в указанную ветку и проверено повторным чтением.
- ВЫПОЛНЕНО, НО НЕ ПРОВЕРЕНО: сборка (ожидает CI).
- ЗАПЛАНИРОВАНО: серверный runtime.

Коммит:
- `b9af94f79ed54cd17ddac013ba59a4ff3498b991`.

Следующий шаг:
- Проверить CI для commit, затем развернуть ветку и снять безопасный runtime log штатного B.

## 2026-12-19 — Анализ runtime lampac_logs-9 после включения B

Источник и версии: `smersh16/br/mirage/lampac_logs-9.txt`, blob SHA `271e9614afc4d1c2433a7364c5e1bf0f9e85e63d`.
Runtime загрузил `fix/miragets-diag-lifecycle` HEAD `99e501414564af521a43532051a29dabc1a4d10d`; Controller blob SHA `6704b48dd20798fb41422bdee5379546ffdb65c6`. CI code commit `b9af94f79ed54cd17ddac013ba59a4ff3498b991` и branch HEAD завершился success.

Подтверждено:
- Четыре сессии работали с `movie_route_test=disabled`; во всех `transport=browser_continue`.
- Две сессии переписывали source ID `890602` на target `890537` и `890593`; две сессии шли с `890602 -> 890602` без фактической замены ID.
- Во всех четырёх случаях `/movies` вернул HTTP 200 и JSON с `hlsSource`, но без `pnr`, `pnk`, `pnw`; `pnc_count=0`.
- Во всех четырёх сессиях AllPlay control WebSocket не обнаружен; зарегистрирован только `wss://echo.websocket.org/` с `allplay_control_candidate=False`.
- В каждой сессии manifest endpoints на userplay.live, play-revers.live и reserve-stream.com отвечали HTTP 403. Плеер завершался `manifestLoadError`, исчерпанием mirror URL и timeout около 15 секунд; `/lite/mirage/video` возвращал 503.
- После manifest 403 регистрировались отдельные POST fetch к API с nginx 403 и `X-VD: token_decrypt`. Это отдельный запрос, не HTTP-ответ manifest.

Интерпретация:
- B реально исполняется; сам `/movies` получил HTTP 200. Соседний `network-failed` нельзя считать доказательством отказа `/movies`: в логе есть отдельный POST, явно прерванный с `reason=excluded_endpoint`, а `/movies` отдельно подтверждён `network-movie-response; status=200`.
- Одинаково неполная форма JSON наблюдается и при фактической замене ID, и при совпадающем source/target ID. Сам факт переписывания ID не объясняет отсутствие PNR-полей.
- C в этом runtime не запускался; эквивалентность B и C не доказана.
- `post_fields=non_json_body` вызван тем, что `SafePostFieldNames` разбирает только JSON. Form-urlencoded имена полей runtime пока неизвестны; значения полей логировать нельзя.
- `X-VD: token_decrypt` относится к отдельному POST fetch после manifest 403. Конкретная первопричина пока не определена.

Следующий шаг:
- Добавить безопасное извлечение только имён полей form-urlencoded в `SafePostFieldNames`, затем сравнить с HAR.
- После этого выполнить C на том же target ID для контролируемого B/C comparison.
- Не менять параллельно UA, Borth, заголовки, CDN handling или playback logic.

Статус:
- ВЫПОЛНЕНО И ПРОВЕРЕНО: штатный B реально загружен и выполнен; `/movies` ответил 200, но playback не заработал.
- ВЫПОЛНЕНО И ПРОВЕРЕНО: четыре сессии имеют одинаково неполный JSON; manifest 403 и последующий `token_decrypt` 403 воспроизводятся.
- ЗАПЛАНИРОВАНО: безопасный parser form-urlencoded field names и контролируемый runtime C.
- Причина отсутствующих PNR/PNK/PNW/PNC и 403 НЕ УСТАНОВЛЕНА.

Изменённые файлы: только `PROJECT_STATUS.md` и `WORK_LOG.md`; код не менялся.

## 2026-12-19 — Runtime-анализ lampac_logs-10: проверка form-urlencoded parser и штатного B

Источник: smersh16/br/mirage/lampac_logs-10.txt, blob SHA 43e3e9cfd905fecd82ea7f84355891124f445758.

Git и CI:
- Рабочая ветка: fix/miragets-diag-lifecycle.
- Runtime и GitHub branch ref подтверждают HEAD 627adeabe74fe80b96f57292e061f0741d89f014.
- mods/MirageTs/Controller.cs содержит SafePostFieldNames с HttpUtility.ParseQueryString; диагностируются только очищенные имена, значения не выводятся.
- GitHub Actions для push commit 627adeabe74fe80b96f57292e061f0741d89f014: build success.

Подтверждено в log10:
- Три player-сессии; все работали в штатном режиме movie_route_test=disabled, test_mode=normal, transport=browser_continue. C не запускался.
- Во всех трёх route-movie событиях безопасно выведены имена form-urlencoded полей: token,av1,autoplay,_ref,lid,audio,subtitle. Значения не логировались.
- Имена совпадают с первым POST в успешном Kinogo HAR. В HAR для последующих POST отсутствовали audio/subtitle, но log10 показывает только начальный POST каждой сессии; оснований объявлять это несовпадением нет.
- Все три /movies ответа: HTTP 200, JSON, hlsSource присутствует; pnr/pnk/pnw отсутствуют, pnc_count=0. Корневые JSON keys одинаковы: skipTime,removeTime,hlsSource,tracks,hasEmbeddedAds,type,autoplay,time.
- Во всех трёх сессиях AllPlay control WebSocket не обнаружен; единственный зарегистрированный WS — echo.websocket.org, не AllPlay.
- Все три manifest mirror попытки в каждой сессии вернули HTTP 403; плеер зафиксировал manifestLoadError и исчерпание manifest URLs.
- Последующие отдельные POST fetch получили nginx 403 с X-VD: token_decrypt. Не смешивать их с /movies POST и manifest GET.
- Отдельные network-failed POST не доказывают отказ /movies: последний имеет отдельное network-movie-response; status=200.

Выводы:
- ВЫПОЛНЕНО И ПРОВЕРЕНО: безопасный form-urlencoded parser работает на реальном запросе; выводит только имена.
- ВЫПОЛНЕНО И ПРОВЕРЕНО: runtime B воспроизводит HTTP 200 с неполным JSON и manifest 403.
- Набор form field names соответствует первому успешному HAR POST; это не подтверждает совпадение значений, подписей или всех заголовков, которые не сравнивались.
- Отсутствие PNR-полей не объясняется несовпадением имён полей по доступным данным.
- Точная причина token_decrypt, CDN manifest 403 и отсутствия AllPlay control WS не установлена.

Изменённые файлы:
- Только PROJECT_STATUS.md и WORK_LOG.md в этом документальном этапе.

Следующий шаг:
- Запустить вариант C на том же id_file=890537 и том же token_movie, что использовались в B-сравнении; debug должен быть включён.
- Проверить активацию по query_keys и test_mode=C; transport=fetch, затем сопоставить field names, /movies JSON flags, AllPlay WS и manifest status.
- Не менять одновременно другие параметры.

Статус:
- ВЫПОЛНЕНО И ПРОВЕРЕНО: разбор log10, parser runtime и CI build.
- ЗАПЛАНИРОВАНО: контролируемый runtime C.
- НЕ УСТАНОВЛЕНО: первопричины 403 и отсутствующих PNR/AllPlay данных.

## 2026-12-19 — Исключение init.token из URL плеера и iframe

- Кодовый commit: ef36e12877e50cd710e25b388107bc6c2e2dc634.
- В mods/MirageTs/Controller.cs удалён query-параметр token={init.token} из URL, передаваемого в goMovie, и из URL загрузки iframe.
- token_movie сохранён в обоих URL.
- init.token намеренно сохранён в трёх API-запросах поиска: по названию (RouteSpiderSearch), по названию/типу в search и по IMDb/Kinopoisk в search.
- Другие заголовки, POST body, Authorizations, Accepts-Controls, _ref и transport logic не менялись.
- После push branch HEAD подтверждён как ef36e12877e50cd710e25b388107bc6c2e2dc634; Controller blob SHA 89433f83babd40cd1b0f7aafbb083111875e2148.
- Повторное чтение файла подтвердило два URL linkhost без init.token и три API URL apihost с init.token.
- GitHub Actions build run 50503605639 для кодового commit обнаружен в состоянии in_progress; итог сборки на момент записи не подтверждён.
- Runtime-проверка на сервере не выполнялась. Влияние удаления init.token на выдачу iframe, получение /movies и CDN 403 не установлено.

Статус:
- ВЫПОЛНЕНО И ПРОВЕРЕНО: изменение отправлено в рабочую ветку и проверено повторным чтением исходника.
- В ПРОЦЕССЕ: CI build для кодового commit.
- ЗАПЛАНИРОВАНО: после успешного CI выполнить runtime-проверку iframe, POST /movies, PNR-полей и manifest.
- НЕ УСТАНОВЛЕНО: устранит ли это изменение token_decrypt/manifest 403.

Следующий шаг: дождаться результата run 50503605639; при success развернуть commit ef36e12877e50cd710e25b388107bc6c2e2dc634 и снять runtime log без раскрытия токенов.


## 2026-12-19 — Диагностика metadata API для поиска исходной страницы Kinogo

Цель:
Установить, передаёт ли Mirage search API исходный URL/slug страницы Kinogo, необходимый для извлечения исходного iframe Aport и его токена.

Выполнено:
- Повторно проверена ветка `fix/miragets-diag-lifecycle`: исходный HEAD `d8188463778dac395a19e24378bad006268adc29`; CI для него завершился success (run `50503648893`).
- Проверен актуальный `Controller.cs`: `search()` получает API `data`, `Index()` извлекает только `token_movie` и вызывает `iframe(token_movie)`; исходная HTML-страница Kinogo не загружается.
- Проверен HAR `3kinogo-fun_clean.har`, 178 entries. Есть успешный HTML Kinogo и iframe Aport с обоими query-параметрами; обращений к Mirage `init.apihost` в HAR нет, поэтому API search response в нём отсутствует.
- Добавлен безопасный `SafeDataFieldSummary(JToken)`; логируются только имена полей/типы и классификация непустых URL-похожих полей. Значения metadata и секреты не логируются.

Изменённые файлы:
- `mods/MirageTs/Controller.cs`.

Команды и проверки:
- GitHub branch ref, fetch исходника и повторное чтение HAR.
- Проверено, что кодовый commit `e48d698adc6fe49f3a85c273a33c52735b4a4fcc` содержит helper; blob SHA `00dbba6273f5c8eee4066490767db4cbf2d47edb`.
- GitHub Actions run `50504637240` для кодового commit на момент записи: queued; compile job queued.

Фактические результаты:
- HAR доказывает, что браузер Kinogo получил iframe URL с `token` и `token_movie`.
- HAR не содержит ответ API, который наполняет `result.data` в Lampac; наличие URL/slug в этом объекте остаётся неизвестным.
- Новый лог позволит проверить поля реального API response без раскрытия их значений.

Обнаруженные проблемы:
- Пока нет фактического runtime результата новой диагностики.
- Не установлено, есть ли в API metadata URL страницы Kinogo.

Принятые решения:
- Не строить slug из `orid`, ID фильма или названия без подтверждения.
- Не менять player/iframe transport и не добавлять поиск Kinogo, пока не выяснена структура API metadata.
- Не логировать значения полей, query, token или signed URL.

Статус:
- ВЫПОЛНЕНО И ПРОВЕРЕНО: статический анализ исходника и HAR.
- ВЫПОЛНЕНО, НО НЕ ПРОВЕРЕНО: изменение диагностики опубликовано, CI ожидается.

Коммит: `e48d698adc6fe49f3a85c273a33c52735b4a4fcc`.
Следующий шаг: дождаться успешной сборки; затем runtime log с Mirage debug и проверить `data_fields` / `url_field_candidates`.


## 2026-12-19 — Возврат реальной страницы Kinogo в player flow Mirage

Цель:
Убрать искусственную подмену страницы Kinogo и запускать Aport через реальный iframe, который Kinogo публикует в HTML страницы фильма.

Выполнено:
- В `Controller.cs` добавлен поиск абсолютного или относительного URL страницы Kinogo в metadata `data`; принимается только HTTP(S) URL на `kinogo-fun.tv`/поддомене с путём `.html`, нормализуется на HTTPS.
- Найденный URL сохраняется в hybrid cache по `token_movie`.
- `Video()` получает сохранённый source page URL и передаёт его в Playwright.
- Удалена подмена любого запроса к `kinogo-fun.tv` синтетическим `IframeHtml`; браузер открывает реальную страницу фильма.
- Aport iframe GET продолжает проходить через существующий route handler, который добавляет bootstrap localStorage к полученному HTML.

Изменённые файлы:
- `mods/MirageTs/Controller.cs`.

Команды и проверки:
- GitHub branch ref перед изменением: `e1c60d8b002e5504278c88d7b6a0d4a6f523fdb9`.
- Controller исходный blob: `1c8771ab62bc9f2e74fa63289746d6c919a23abb`.
- Коммиты: `aa5550b4e36728899ed40c7db21e414969e2039a` (основное изменение), `fee7f383d0ccae404285dd5b2189309993ea5014` (защита обхода JToken и ошибок URI).
- GitHub Actions run `50510756894` для конечного code commit: compile job `in_progress` на момент записи.
- Сверен diff commit; изменения ограничены `Controller.cs`.

Фактические результаты:
- Код теперь не подставляет `init.linkhost/?token_movie=...` вместо реального iframe URL Kinogo.
- Статический путь требует наличия URL Kinogo в metadata cache.
- HAR подтверждает, что реальная страница Kinogo — источник Aport iframe URL с двумя токенами.
- Runtime наличие URL в metadata API и end-to-end playback ещё не подтверждены.

Обнаруженные проблемы:
- В HAR отсутствует ответ API Lampac metadata, поэтому пока неизвестно, содержит ли `result.data` URL/slug Kinogo.
- Если metadata не содержит подходящий URL, новый player flow завершится безопасной ошибкой; slug из title/ID автоматически не генерируется.

Принятые решения:
- Не подделывать Kinogo URL из названия, ID или `orid`.
- Не менять upstream `smersh16/lampac`.
- Не развёртывать до успешного CI.

Статус:
- ВЫПОЛНЕНО, НО НЕ ПРОВЕРЕНО: кодовая правка опубликована.
- В ПРОЦЕССЕ: CI.
- ЗАПЛАНИРОВАНО: runtime-проверка metadata source URL и цепочки Kinogo HTML → Aport iframe → /movies → manifest.

Коммит:
- Код: `fee7f383d0ccae404285dd5b2189309993ea5014`.
- Документация: будет зафиксирована следующим commit.

Следующий шаг:
- Дождаться CI; при success выполнить runtime-проверку. Если source_page_present=false, не считать исправление рабочим и установить поддерживаемый источник URL Kinogo.


## 2026-12-19 — Исправление получения списка Aport через реальный iframe Kinogo

Цель:
Устранить прямой запрос Aport только с `token_movie`, который в автономных проверках возвращал HTTP 404, и получать список файлов через URL iframe, реально опубликованный в HTML страницы Kinogo.

Выполнено:
- `Index()` теперь вызывает `iframe(sourcePageUrl)`, а не `iframe(tokenMovie)`.
- Новый helper `TryExtractAportIframeUrl` разбирает iframe-теги, извлекает `data-src`/`src`, разрешает относительный URL относительно страницы Kinogo и принимает только Aport host вида `aport-*.allarknow.online`.
- Для iframe URL обязательны оба непустых query-параметра `token_movie` и `token`.
- `iframe()` выполняет последовательность Kinogo HTML GET → извлечение Aport iframe URL → Aport iframe GET → разбор `fileList`.
- Cache key для списка изменён на URL страницы Kinogo, чтобы список соответствовал конкретной странице, а не одному token_movie.
- Реальные секретные значения и query string в лог не выводятся.

Изменённые файлы:
- `mods/MirageTs/Controller.cs`.

Команды и проверки:
- Перед изменением подтверждён branch HEAD `127c76900122d51f82fdaae3373d482f915c73c8`.
- Кодовые commits: `261dca13911b97845ca0d6eec148cd3d9293c859`, `864bc6b64b705d095b9e272a42c1623f0dd749ca`.
- Повторно прочитан файл из GitHub; regex в C# проверен на предмет корректного escaping.
- GitHub Actions run `50511429647` queued; CI result not yet confirmed.
- Runtime test not performed.

Фактические результаты:
- Старый вызов Aport root с одним `token_movie` удалён из пути получения списка.
- Код теперь извлекает URL iframe из реального HTML Kinogo, включая `token`, если страница действительно отдаёт такой iframe.
- Успешная сборка и runtime-проход цепочки пока не подтверждены.

Обнаруженные проблемы:
- По HAR подтверждено, что одна сохранённая Kinogo HTML response содержала Aport iframe URL с обоими параметрами; для другого сохранённого HTML в исследовательском репозитории используется Datavex iframe. Значит, источник плеера может отличаться между материалами.
- Наличие URL страницы Kinogo в metadata API по-прежнему не установлено. Без него `FindKinogoPageUrl(data)` вернёт null, и Index не сможет вызвать новый flow.
- Проверка host ограничена `aport-*.allarknow.online`; другие Aport host patterns этим helper не принимаются.

Принятые решения:
- Не синтезировать slug Kinogo из названия, ID или `orid`.
- Не делать прямой запрос Aport только с `token_movie`.
- Не менять upstream `smersh16/lampac`.

Статус:
- ВЫПОЛНЕНО, НО НЕ ПРОВЕРЕНО: code change committed and read back.
- В ПРОЦЕССЕ: CI.
- ЗАПЛАНИРОВАНО: runtime проверка metadata URL → Kinogo HTML → Aport iframe → `fileList` → Playwright `/movies` → manifest.

Коммиты:
- `261dca13911b97845ca0d6eec148cd3d9293c859`
- `864bc6b64b705d095b9e272a42c1623f0dd749ca`

Следующий шаг:
- Дождаться CI. После success проверить один runtime запрос. Если metadata URL отсутствует, реализовать подтверждённый resolver Kinogo по входным данным поиска; не маскировать отсутствие URL предположительным slug.


## 2026-12-19 — Исправление ошибки компиляции Aport parser

Цель:
Устранить CI failure, возникший после изменения получения Aport iframe.

Выполнено:
- Из job log run `50511429647` установлено: `Rx.Match` возвращает `ReadOnlySpan<char>`, а переменная `json` имеет тип `string`.
- Вызов исправлен на `Rx.Match(...).ToString()`.

Изменённые файлы:
- `mods/MirageTs/Controller.cs`.

Проверки:
- Ошибки компилятора подтверждены job log: CS0029 и CS1503 на строках 1689–1690.
- Изменённый код повторно прочитан из GitHub; blob `4be332b8a310bd7f51b065990e14151707ad622e`.
- Commit: `7d9fe33d3649215259a643385977f1c9f8fb4e13`.
- Новый CI run `50511894728` queued; результат не подтверждён.

Статус:
- ВЫПОЛНЕНО, НО НЕ ПРОВЕРЕНО: compile fix опубликован.
- В ПРОЦЕССЕ: повторная сборка.
- Runtime flow не проверен.
