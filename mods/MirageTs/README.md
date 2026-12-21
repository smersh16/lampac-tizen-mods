# Mirage

Онлайн-модуль для Lampac: поиск карточки, выдача переводов/серий и получение HLS через встроенный браузер (Playwright). Публичные маршруты: `GET /lite/mirage`, `GET /lite/mirage/video`, сегменты плейлиста — `GET /lite/mirage/trans/{fileName}`, похожие по названию — `GET /lite/mirage-search`.

## Требования к ресурсам

Ориентир по памяти: **~1 ГБ RAM** на стороне хоста (браузерный контекст, кеш сегментов в `cache/mirage/`).

## Браузер: Chrome или Edge

Нужен **Google Chrome** или **Microsoft Edge**. Обычный **Chromium из репозитория дистрибутива** для этого модуля **не подходит** — укажите путь к установленному Chrome или Edge в `init.conf` (ключ `executablePath` в секции `chromium`), чтобы Playwright запускал нужный бинарник.

Примеры путей (проверьте у себя в системе):

- Windows: `C:\Program Files\Google\Chrome\Application\chrome.exe` или `C:\Program Files (x86)\Microsoft\Edge\Application\msedge.exe`
- macOS: `/Applications/Google Chrome.app/Contents/MacOS/Google Chrome` или `/Applications/Microsoft Edge.app/Contents/MacOS/Microsoft Edge`
- Linux: путь к `google-chrome`, `chrome` или `microsoft-edge`, как установлено у вас

## Включение Playwright (`chromium`)

В `init.conf` (поддерживается формат **JSONC** — можно использовать `//` комментарии). Модуль не отдаёт онлайн-источник, если Chromium отключён.

Вариант с долгоживущим контекстом (меньше холодных стартов, выше удержание памяти):

```jsonc
"chromium": {
  "enable": true,
  "executablePath": "/path/to/chrome-or-edge",
  "context": {
    "keepopen": true,
    "keepalive": 600   // минуты
  }
}
```

Вариант без удержания контекста:

```jsonc
"chromium": {
  "enable": true,
  "executablePath": "/path/to/chrome-or-edge",
  "context": {
    "keepopen": false
  }
}
```

Остальные поля секции `chromium` см. в корневом `README.md` и в `config/example.init.conf`.

## Настройка модуля `Mirage`

Ключ в конфиге: **`Mirage`** (как в `init.conf`).

- **`m4s`**: переключение целевого качества в плеере для извлечения потока.
  - `false` — **1080p**
  - `true` — **2160p** (UHD), если у выбранного файла на стороне источника есть UHD

Пример:

```jsonc
"Mirage": {
  "enable": true,
  // false — 1080, true — 2160 (при наличии UHD)
  "m4s": false
}
```

## Прочее

- Кеш сегментов и временные файлы: каталог **`cache/mirage/`** (периодически очищается логикой контроллера).
- Лимит WAF для трансляций: префикс маршрута **`^/lite/mirage/trans/`** (см. `MirageController`).


## Локальный кеш HLS-ресурсов

В ветке fix/miragets-resource-mapping используется отображение полного upstream URI (включая query) на локальный SHA-256 resource ID. Внешние локальные маршруты имеют вид:

- GET /lite/mirage/trans/{resourceId}
- GET /lite/mirage/ts/{resourceId}

URI в HLS playlist, включая URI-атрибуты тегов, разрешаются относительно исходного URL playlist и переписываются на локальные resource IDs. Оригинальные подписанные URI остаются только в памяти процесса; они не выводятся в диагностические сообщения.

Поддержка полного upstream HTTP Range/Content-Range и HLS BYTERANGE пока не подтверждена; end-to-end playback необходимо проверить на целевом Tizen.


## Диагностика воспроизведения

Для временной диагностики включите глобальный параметр `debug: true` в `init.conf` и перезапустите Lampac. Сообщения модуля имеют префикс `[Mirage]`.

Ключевые этапы:
- `network-response` — неуспешный HTTP-ответ upstream для HLS/media-кандидата (без query-параметров).
- `network-cache` — сохранение полученного ресурса в локальный кеш.
- `player-pause` — запрос и результат паузы исходного AllPlay после первого media segment.
- `local-trans` / `local-ts` — входящий локальный запрос, итоговый HTTP-результат и причина 404/502.
- `cache-wait` — cache hit/miss, неизвестный resource ID, время ожидания и timeout.
- `cache-seek` — решение отправить/пропустить seek и результат отправки.

Логи предназначены для временной диагностики. В них не должны выводиться upstream query string, подписанные URL, cookie или токены. После воспроизведения ошибки сохраните относящиеся к одному запуску строки `[Mirage]`; секретные параметры и полные URL не присылайте.


## Расширенная диагностика цепочки воспроизведения

При debug: true журнал фиксирует последовательность от входящего запроса Lampa до локальных HLS endpoints:

- index-request, index, search-api, iframe — параметры безопасного уровня, блокировка, поиск, iframe и структура ответа.
- season-list, episode-list, movie-list, content-tpl — выбранная ветка данных, сезон/перевод, количество найденных и добавленных серий, итоговый тип шаблона, наличие url и stream. Значения токенов не выводятся.
- video-request, video — факт входа в action, параметры маршрута без секретов, блокировка и запуск Playwright.
- browser-fingerprint — фактические JS `navigator.userAgent`, `navigator.platform`, UA Client Hints, язык, размеры экрана/окна и DPR текущего Playwright page.
- network-request, network-request-headers, network-response-headers, network-failed, network-movie-response, route-movie — запросы браузера, имена разрешённых заголовков без значений, ошибки транспорта, числовые ID исходного/целевого /movies path, имена корневых полей POST body и безопасные признаки Borth/pnr/pnk/pnw/pnc без самих значений.
- network-response-403 — метаданные ответа и запроса; в response allowlist включён X-VD, Origin/Referer выводятся только как scheme + authority, Authorization/Cookie/custom-header выводятся только как признаки наличия, значения секретных заголовков не печатаются.
- network-preflight — OPTIONS для userplay.live .m3u8/.m4s/.mp4: status, Access-Control-Request-Method/Headers и Access-Control-Allow-* без полного URL. Mirage не удаляет Accepts-Controls/Authorizations из HLS/media запросов; если они вызывают CORS preflight, OPTIONS считается штатной частью запроса и сохраняется для соответствия исходному AllPlay клиенту.
- route-iframe, network-iframe-response, player-navigation, player-page-error, player-console, player-websocket — загрузка страницы/iframe, ошибки JavaScript и WS.
- player-websocket-frame — для control WebSocket с query-ключами sid/v/t записываются направление frame, JSON message type, имена полей, признаки edge_hash/playlist_hash и числовой ttl; значения токенов/hash и полное содержимое frame не логируются.
- allplay-events — для POST /events записываются только безопасная сводка event_type/since/currentTime/paused/pauseDurationMs и HTTP status/Content-Type; токены, manifest URL и тело запроса не выводятся.
- network-response, network-candidate, network-cache, player-pause — статусы HLS/media ответов, классификация и сохранение ресурсов.
- player — таймаут с агрегатными счётчиками запросов, ошибок, media responses и сохранённых ресурсов.
- local-trans, local-ts, cache-wait, cache-seek — выдача локальных ресурсов и cache wait.

Диагностика не выводит значения query string, токены, cookie, POST body, подписанные URL или полный upstream path. Для одного теста сохраните весь блок [Mirage] от index-request до ошибки, не только последние строки.

### Контролируемый тест маршрута /movies

Для проверки влияния подмены ID и транспорта временно доступны режимы `movie_route_test` у `/lite/mirage/video`:
- `A` — исходный ID из запроса страницы, без переписывания URL, отправка через браузерный `route.ContinueAsync()`.
- `B` — целевой `id_file`, URL переписывается, отправка через браузерный `route.ContinueAsync()`.
- `C` — целевой `id_file`, текущая реализация через `route.FetchAsync()`.

Режимы доступны только при `debug: true`, принудительно создают новую player session и не используют кешированную сессию. Выполняйте A, B и C отдельными запросами с одинаковыми `id_file` и `token_movie`; меняется только указанный фактор. Пример:

```text
/lite/mirage/video?id_file=TARGET_ID&token_movie=TOKEN_MOVIE&play=false&movie_route_test=A
/lite/mirage/video?id_file=TARGET_ID&token_movie=TOKEN_MOVIE&play=false&movie_route_test=B
/lite/mirage/video?id_file=TARGET_ID&token_movie=TOKEN_MOVIE&play=false&movie_route_test=C
```

Не публикуйте URL целиком: `token_movie` является секретным параметром. В журнале для /movies записываются только имена полей POST body, наличие/длина Borth, статус, корневые JSON-ключи и имена заголовков `Borth`/`pn` без значений. Обычный режим без `movie_route_test` не меняет поведение модуля.


## Диагностика входящего запроса Video

При `debug: true` модуль пишет `[pipeline]` для `/lite/mirage/video*` на двух проходах Lampac `EventListener.Middleware`: `first-module` (до WAF) и `second-module` (после WAF, Authorization и Accsdb). Дополнительно `Response.OnCompleted` пишет итоговые HTTP status, Content-Type и Content-Length. В журнал попадают только имена query-параметров, endpoint и булевы признаки RequestInfo; значения query, token, cookie и URL не выводятся.

Интерпретация:
- Нет `first-module`: запрос не дошёл до первого module hook; проверить отправку запроса и Staticache, который расположен раньше.
- Есть `first-module`, но нет `second-module`: обработка остановлена между hooks (ранний OverrideResponse, WAF, Authorization или Accsdb). Итоговый status помогает различить причины.
- Есть оба hook, но нет `video-request`: проверить поздний OverrideResponse, RateLimiter и endpoint routing.


## Безопасность диагностических callbacks

При входе в `Video()` и `DatavexProbe()` идентификатор HTTP-запроса захватывается до запуска Playwright. Асинхронные обработчики используют сохранённую строку, а `Diag()` и `DiagException()` не позволяют ошибке логирования выйти в вызывающий код. Обработчики событий Playwright дополнительно защищены от исключений при чтении свойств событий. Runtime-проверка исправления на Lampac ещё требуется.

## Восстановление отсутствующих HLS-ресурсов

Если локальный HLS endpoint не находит файл ресурса, MirageTs после короткой задержки пробует получить его напрямую через `page.Context.APIRequest`. Тот же fallback запускается, если Playwright не смог прочитать тело media-response через `BodyAsync()`.

- Для каждого resource ID в рамках текущей сессии конкурентные запросы используют одну общую задачу fallback.
- Заголовки `Accept`, `Accept-Language`, `Origin`, `Referer` и `User-Agent` сохраняются из фактических заголовков Playwright `Request` и `Response`; значения не подставляются из констант. Для конкретного resource ID сохраняется его собственный набор.
- Разрешённые request headers запоминаются в оперативном контексте текущей сессии по upstream authority (scheme + host + port): Accept, Accept-Language, Authorization, Authorizations, Accepts-Controls, Cache-Control, Pragma, Priority, Origin, Referer, Sec-CH-UA и Sec-Fetch family, User-Agent. Это включает нестандартные AllPlay headers, которые фактический сайт передаёт и на manifest GET.
- При сборке fallback-заголовков приоритет имеют значения конкретного ресурса; session snapshot заполняет только отсутствующие значения с того же CDN authority. Заголовки с другого хоста не переносятся. Значения заголовков в логах не выводятся.
- Если первая попытка началась до появления требуемого контекста (`Origin` для playlist/init `.mp4`, `Origin` + `Referer` для `.m4s`), локальный запрос повторяет fallback один раз после появления этих заголовков в текущей CDN-сессии. Если контекст так и не появился, автоматическая подстановка не выполняется.
- Неудачная общая задача удаляется из словаря, поэтому последующий запрос может повторить GET с актуальными заголовками.
- Используется APIRequestContext текущего BrowserContext. Он разделяет cookie storage этого контекста; в fallback дополнительно передаются только разрешённые заголовки из исходного browser request/session snapshot. Cookie вручную не копируются; Authorization/Authorizations/Accepts-Controls передаются только если они действительно присутствовали в наблюдавшемся запросе.
- Сохранение разрешено только для HTTP 200 и непустого тела; плейлист проверяется по `#EXTM3U`, TS/fMP4-сегменты — по сигнатурам контейнера. HTTP 206 не принимается как полный ресурс. После чтения тела APIResponse освобождается через `DisposeAsync()`, чтобы не удерживать большие сегменты в памяти APIRequestContext.
- Fallback GET ограничен 10 секундами; локальное ожидание остаётся 20 секунд, поэтому при неудаче остаётся время для прежней попытки seek. После этого endpoint сохраняет прежнее поведение ожидания/ошибки.
- Для seek действует повторная попытка того же target не чаще одного раза за 8 секунд; это ограничивает повторные команды, но позволяет восстановиться, если первая перемотка не привела к загрузке нужного сегмента.
- Для seek используется карта длительностей `EXTINF`: позиция вычисляется по накопленной длительности предыдущих сегментов минус preroll до 4 секунд (не более длительности целевого сегмента). Если playlist не позволяет безопасно построить карту (например, некорректный/отсутствующий `EXTINF`, ненулевой `MEDIA-SEQUENCE` или `BYTERANGE`), seek для таких ресурсов не рассчитывается; старая формула `segment_index * 6 - 10` не применяется.
- Диагностические события: `cache-fallback start/success/failed/retry`; пишутся resource ID, причина запуска, HTTP status, content type, размер и длительность. Полный URL, query, cookies и токены не выводятся.

Fallback использует APIRequestContext, связанный с BrowserContext, в котором создаётся браузерная страница. В исходниках используемой интеграции Playwright APIRequestContext берёт proxy из настроек BrowserContext либо глобальных настроек браузера; BrowserContext MirageTs создаётся с `proxy_data`. Cookie storage также общий. Это подтверждает конфигурационную связку, но доступность конкретного CDN через прокси и допустимость повторного GET всё равно должны быть подтверждены runtime-тестом; CI этого не доказывает.


## Жизненный цикл player session

При запуске нового фильма предыдущая cached player session немедленно инвалидируется: её HLS URL больше не может использоваться после очистки общего ResourceCache. MirageTs сохраняет владельца `PlaywrightBrowser` вместе с активной `IPage`; при замене, timeout, исключении, отсутствии master playlist и idle cleanup закрываются страница и BrowserContext через `PlaywrightBrowser.Dispose()`. Создание/замена player session и idle cleanup сериализованы одним lifecycle gate. Idle timeout обновляется не только локальными запросами сегментов, но и активностью сетевых запросов/AllPlay WebSocket frames; контекст закрывается после пяти минут без сетевой/control-channel активности. Обработчики сетевых событий, cache wait и fallback привязаны к странице конкретной сессии. Запоздавшие callbacks старой страницы игнорируются, её незавершённые routes abort-ятся, а cache wait прекращается при замене сессии; старый ресурс не может запустить fallback или seek через новую глобальную страницу. Это предотвращает возврат старого HLS URL, resource ID которого уже удалён из кеша.

Диагностика: `player-session invalidated` с причиной `replacement`, `initial_capture_timeout` или `initialization_exception`. Исправление требует runtime-проверки последовательности: успешная сессия A → неуспешная замена на B → повторный запрос A.


## Диагностика Datavex ping

В основном player session события запроса к `https://api.datavex.ws/ping/` записываются как `datavex-ping`: метод и UTC-время запроса, HTTP status, длительность ответа, Content-Type либо ошибка транспорта. В `GET /lite/mirage/datavex/probe?id=...` поле `ping_events` возвращает безопасную последовательность request/response/failed с относительным временем и метаданными ответа. Полные URL, query string, токены, cookie и тело ping не сохраняются. Probe предназначен для диагностики и сам по себе не доказывает, что ping является обязательным условием доступа к CDN.
