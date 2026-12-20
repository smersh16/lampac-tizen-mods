# Актуальное состояние — анализ последних изменений Mirage (2026-12-20)

Этот раздел актуальнее исторических записей ниже. Исторические записи не удалялись.

## Git и исходники
- Репозиторий: `smersh16/lampac-tizen-mods`.
- Рабочая ветка: `fix/mirage-kinogo-title-search`.
- Проверенный файл: `mods/MirageTs/Controller.cs`, blob SHA `cfb5565140396466dc3d8c13fd9bfbb046cb6cb0`.
- Точный commit SHA текущего branch ref в этом сеансе независимо не установлен; не подменять его SHA blob-файла.
- Последний известный отдельный кодовый commit `bb68a7edf7309c653b548220c8853b69c897479e` исправляет Referer, условие перехвата Kinogo host и стартовый URL с `kinogo-go.tv` на `kinogo-fun.tv`. Он не описывает все более поздние изменения в текущем Controller.
- CI для текущего состояния Controller и runtime-проверка именно новых изменений не подтверждены.
- Код не изменялся в ходе данного анализа.

## Что проверено в текущем Controller
- Обновлена последовательность взаимодействия с вкладкой/iframe Aport и повторными попытками.
- Добавлена проверка состояния HTML video перед повторным кликом.
- Добавлен общий механизм отправки команд в окно Aport для pause/seek.
- HLS URL для выдачи в Lampa формируется с суффиксом `.m3u8`; добавлены варианты локальных маршрутов с этим суффиксом для `trans` и `ts`.
- В коде присутствуют классификация HLS playlist по расширению/Content-Type, назначение Content-Type для локальных ресурсов и переписывание URI в HLS playlist.
- Анализ выявил потенциальные проблемы, требующие исправления/проверки:
  1. `tabRetries` не сбрасывается в показанном блоке сброса состояния при новой навигации страницы.
  2. `PostToAportPlayerAsync` сначала ищет общий `#player`, а уже затем iframe Aport; в родительском DOM это может выбрать не тот элемент.
  3. Повторный клик по вкладке не должен выполняться без проверки, активна ли вкладка уже.
  4. Булев результат операции клика недостаточно различает «уже играет», «клик отправлен», «iframe не виден» и «ошибка».
- Это результаты статического анализа исходника, а не доказанные runtime-сбои.

## HAR и поведение Aport
- Повторно использован `smersh16/br/main/mirage/1.clean.har`, blob SHA `ff5a5bcbc9044c65007c9e0c74bf6929996f0db1`, 280 entries.
- HAR подтверждает возможности Aport: разные файлы/переводы через POST `/bnsi/movies/{id}`, наборы качества в ответе API, отдельные subtitle tracks и события playback/seek.
- Наличие master playlist 1080p само по себе не подтверждает завершённое переключение качества и последующее воспроизведение этого варианта.
- HAR описывает браузерный сайт Aport, но не подтверждает работу новых маршрутов Mirage/Lampa.

## Статусы
- ВЫПОЛНЕНО И ПРОВЕРЕНО: текущий Controller прочитан с GitHub; blob SHA зафиксирован.
- ВЫПОЛНЕНО И ПРОВЕРЕНО: HAR `1.clean.har` прочитан; его возможности и ограничения сопоставлены с кодом.
- ВЫПОЛНЕНО, НО НЕ ПРОВЕРЕНО: новые изменения в запуске Aport, отправке pause/seek и URL/маршрутах `.m3u8` присутствуют в исходнике.
- НЕ ПОДТВЕРЖДЕНО: CI/сборка текущего состояния Controller.
- НЕ ПОДТВЕРЖДЕНО: runtime работа новых изменений на Lampa/Tizen.
- НЕ ИЗМЕНЯЛОСЬ: исходный код, конфигурация и runtime.
- Upstream `smersh16/lampac` не изменялся.

## Следующий обоснованный шаг
1. Исправить/уточнить выбор iframe Aport и модель результатов клика.
2. Сбрасывать все счётчики попыток при новой навигации и проверять активность вкладки перед повторным кликом.
3. После согласования изменений собрать именно текущую ветку и проверить оба варианта URL `.m3u8`, pause и seek в целевой среде.
4. Отдельно спроектировать передачу выбора перевода, качества и субтитров из Lampa в Aport; текущие изменения этого управления не реализуют.

---

# Актуальное состояние — расширенная проверка playback (2026-12-19)

- Рабочая ветка: `fix/miragets-diag-lifecycle`.
- Кодовый commit: `794319d55f4af8a06f456d4b394fca27e263f1ac`; CI run `50512399749` — `completed/success`.
- По результатам пользовательских runtime-тестов подтверждено: видео запускается, перемотка работает, воспроизведение продолжалось не менее 5 минут, запуск другого фильма также успешен.
- Это подтверждение пользовательского тестирования; свежие runtime-логи в рамках этого этапа не анализировались.
- Базовый сценарий и повторный запуск другого фильма работают. Переключение аудио/субтитров/качества, выход и повторный вход, длительный soak-test сверх 5 минут отдельно не проверены.
- Код после commit `794319d...` не менялся. Изменения этого этапа — только документация.

Статусы:
- ВЫПОЛНЕНО И ПРОВЕРЕНО: компиляция commit `794319d55f4af8a06f456d4b394fca27e263f1ac`.
- ВЫПОЛНЕНО И ПРОВЕРЕНО (по сообщению пользователя): запуск видео, seek, воспроизведение не менее 5 минут и запуск другого фильма.
- ЗАПЛАНИРОВАНО: проверить переключение дорожек/качества и восстановление после выхода из плеера.
- НЕ ПОДТВЕРЖДЕНО отдельно: детальная трассировка внутренних переходов Kinogo/Aport по свежим runtime-логам.
- Upstream `smersh16/lampac` не изменялся.

Следующий шаг: проверить переключение аудио/субтитров (если доступны), выход из плеера и повторный вход.

---

# Актуальное состояние — первые runtime-тесты Kinogo → Aport (2026-12-19)

- Рабочая ветка: `fix/miragets-diag-lifecycle`.
- Кодовый commit: `794319d55f4af8a06f456d4b394fca27e263f1ac`; GitHub Actions run `50512399749` завершился `completed/success`.
- По сообщению пользователя, первые тесты на сборке с этим исправлением показали: **видео запускается, перемотка работает**.
- Это пользовательский runtime-результат; независимый анализ свежих runtime-логов в этом этапе не выполнялся.
- Подтверждены запуск и seek. Длительное воспроизведение, переключение дорожек/качества, повторный запуск и устойчивость после нескольких сессий отдельно не проверены.
- Исправленный путь кода: metadata source URL → реальная страница Kinogo → Aport iframe URL → Aport HTML/fileList → player.
- Не следует считать все внутренние этапы отдельно подтверждёнными логами только на основании успешного запуска и перемотки.

Статусы:
- ВЫПОЛНЕНО И ПРОВЕРЕНО: компиляция code commit `794319d55f4af8a06f456d4b394fca27e263f1ac`.
- ВЫПОЛНЕНО И ПРОВЕРЕНО (по сообщению пользователя): запуск видео и перемотка в первых runtime-тестах.
- В ПРОЦЕССЕ: дальнейшая проверка устойчивости playback и остальных функций плеера.
- НЕ ПОДТВЕРЖДЕНО отдельно: содержимое metadata URL, детали Kinogo/Aport переходов по свежим runtime-логам.
- Upstream `smersh16/lampac` не изменялся.

Следующий шаг: продолжить практические тесты — длительное воспроизведение, несколько перемоток в разные позиции, повторный запуск другого фильма и проверка поведения после возврата из плеера.

---

# Актуальное состояние — исправление компиляции Aport iframe parser (2026-12-19)

- Рабочая ветка: `fix/miragets-diag-lifecycle`.
- Предыдущий CI run `50511429647` завершился failure при сборке Mirage: `Rx.Match` возвращает `ReadOnlySpan<char>`, а код присваивал результат в `string` и передавал его в string API.
- Исправлено: результат `Rx.Match(...)` явно преобразуется через `.ToString()`.
- Исправление: commit `7d9fe33d3649215259a643385977f1c9f8fb4e13`.
- Последний branch HEAD на момент записи: `7d9fe33d3649215259a643385977f1c9f8fb4e13`.
- Новый CI run `50511894728` запущен, пока queued; компиляция после исправления не подтверждена.
- Runtime Kinogo → Aport не проверен. Наличие URL Kinogo в metadata API также не подтверждено.

Статусы:
- ВЫПОЛНЕНО И ПРОВЕРЕНО: причина предыдущего CI failure установлена по job log; исправление внесено и прочитано обратно из GitHub.
- В ПРОЦЕССЕ: новый CI.
- ЗАПЛАНИРОВАНО: после успешного CI runtime проверить metadata URL → Kinogo HTML → Aport iframe → `fileList` → playback.
- Upstream `smersh16/lampac` не изменялся.

---

# Актуальное состояние — fingerprint-диагностика Mirage (2026-12-19)

- Рабочая ветка: `fix/miragets-diag-lifecycle`.
- Кодовые commits этапа: `6a23a12ff1a5153928f7a7cd3f3a4fcf322e7fde`, `e9013b53576fa87690d7111c0362f81e8e5fa8b`, `30b517f8f0d34ee542c85f44347c899ed4afd14f`, `9c1d92258b3d2896d7760e883e31dcf8823e5024`.
- Последний Controller blob SHA: `1c8771ab62bc9f2e74fa63289746d6c919a23abb`.
- Добавлены HMAC-SHA256 fingerprints для API `init.token`, `token_movie`, секретных полей metadata/POST/JSON payload, query параметров, Borth и auth/cookie headers.
- Отпечатки используют случайный ключ процесса: сравнимы только в рамках одного непрерывного процесса Lampac; после рестарта отпечатки закономерно меняются.
- Реальные значения токенов, cookies и заголовков не выводятся.
- GitHub Actions API для последнего кодового commit вернул `total_count=0`; успешная сборка не подтверждена. Развёртывание запрещено до проверки CI.

Статус:
- ВЫПОЛНЕНО, НО НЕ ПРОВЕРЕНО: fingerprint-диагностика внесена в рабочую ветку.
- ЗАБЛОКИРОВАНО: подтверждение CI — GitHub Actions run для последнего commit не найден.
- ЗАПЛАНИРОВАНО: выяснить причину отсутствия workflow run, затем проверить сборку и только после success получить runtime log.
- НЕ УСТАНОВЛЕНО: источник расхождения токенов и причина `token_decrypt`.

---

# Актуальное состояние — безопасная диагностика токенов (2026-12-19)

- Рабочая ветка: `fix/miragets-diag-lifecycle`.
- Кодовые commits: `6a23a12ff1a5153928f7a7cd3f3a4fcf322e7fde` и `e9013b53576fa87690d7111c036c2f81e8e5fa8b`.
- `mods/MirageTs/Controller.cs` blob SHA: `efeadf2e84690be6285d7c725f0383d3194b7d9d`.
- Добавлены HMAC-SHA256 отпечатки секретных значений с временным случайным ключом процесса. В логи попадают только наличие, длина и усечённый отпечаток; сами значения не выводятся.
- Диагностика охватывает `init.token`, входной и полученный `token_movie`, query-параметры Aport/плеера, секретные поля POST (включая JSON внутри `payload` событий), Borth и auth/cookie headers.
- Отпечатки сопоставимы только в пределах одного процесса Lampac; после перезапуска ключ меняется. Между разными процессами/серверами fingerprints намеренно не сравнимы.
- Существующие redaction и field-name diagnostics сохранены.
- Runtime и CI для новых commits ещё не подтверждены. До успешного CI не развёртывать.

Статус:
- ВЫПОЛНЕНО, НО НЕ ПРОВЕРЕНО: код безопасной fingerprint-диагностики отправлен в GitHub.
- ЗАПЛАНИРОВАНО: проверить Actions; после успеха снять один runtime log с тем же фильмом и сопоставить fingerprints по этапам.
- НЕ УСТАНОВЛЕНО: какой токен/заголовок вызывает `token_decrypt` и на каком переходе появляется расхождение.

---

# Актуальное состояние — lampac_logs-10 (2026-12-19)

Источник runtime: `smersh16/br/mirage/lampac_logs-10.txt`, blob SHA `43e3e9cfd905fecd82ea7f84355891124f445758`.

Проверка Git:
- Ветка: `fix/miragets-diag-lifecycle`.
- Runtime сообщил загруженный HEAD `627adeabe74fe80b96f57292e061f0741d89f014`.
- Текущий GitHub branch ref подтверждает тот же HEAD.
- `mods/MirageTs/Controller.cs` содержит parser form-urlencoded: `HttpUtility.ParseQueryString` извлекает только имена полей, значения не выводятся.
- GitHub Actions для commit `627adeabe74fe80b96f57292e061f0741d89f014`, event push: build завершился success.

Подтверждённые результаты log10:
- Три сессии, все `movie_route_test=disabled`, `test_mode=normal`, `transport=browser_continue`; контролируемый C не запускался.
- Во всех трёх `route-movie` диагностике parser успешно вывел только имена: `token,av1,autoplay,_ref,lid,audio,subtitle`. Значения полей не логировались.
- Набор имён совпадает с первым успешным POST из Kinogo HAR (включая audio и subtitle). В HAR у последующих POST эти два поля отсутствовали, но log10 содержит по одному начальному POST на каждую сессию; поэтому это не является доказанным расхождением.
- Во всех трёх `/movies` ответ HTTP 200, JSON содержит `hlsSource`, но не содержит `pnr/pnk/pnw`; `pnc_count=0`. Корневые ключи: `skipTime,removeTime,hlsSource,tracks,hasEmbeddedAds,type,autoplay,time`.
- Во всех трёх сессиях AllPlay control WebSocket не установлен; зафиксирован только `wss://echo.websocket.org/`, помеченный `allplay_control_candidate=False`.
- В каждой сессии три попытки загрузки manifest завершились HTTP 403 и `manifestLoadError`; плеер исчерпал manifest URLs.
- Отдельные POST fetch после ошибок manifest получили nginx 403 с `X-VD: token_decrypt`. Эти ответы не относятся к POST `/movies` и не являются ответами manifest GET.
- В логе остаются отдельные `network-failed` для POST; не приписывать их запросу `/movies`, который отдельно подтверждён событием `network-movie-response; status=200`.

Вывод:
- Безопасный parser form-urlencoded проверен на реальном runtime: имена полей извлекаются, значения не попадают в диагностическую строку.
- Структура form-urlencoded POST в log10 совпадает с первым успешным HAR POST. Данных недостаточно, чтобы обвинять имена полей или наличие audio/subtitle.
- Штатный B по-прежнему не восстанавливает PNR-конфигурацию и не устраняет manifest 403.
- Причина отсутствующих PNR/PNK/PNW/PNC, отсутствия AllPlay control WS и обоих классов 403 не установлена.
- Вариант C не проверялся; сравнение B/C остаётся следующим изолированным экспериментом.

Следующий шаг:
1. При включённом Mirage debug выполнить отдельный запрос с `movie_route_test=C`, сохранив тот же `id_file=890537` и тот же `token_movie`, что использовались для B в рамках одного контролируемого сравнения.
2. Убедиться в логе, что `video-request` содержит `movie_route_test` в `query_keys`, а `route-movie` показывает `test_mode=C; transport=fetch`.
3. Сравнить безопасные POST field names, HTTP status и JSON shape / PNR flags, затем AllPlay WS и manifest status.
4. Не менять параллельно headers, UA, Borth, CDN policy или player lifecycle.

Статусы:
- ВЫПОЛНЕНО И ПРОВЕРЕНО: parser form-urlencoded работает в runtime; CI build commit `627adea` — success.
- ВЫПОЛНЕНО И ПРОВЕРЕНО: штатный B в трёх сессиях возвращает HTTP 200, но неполный JSON; manifest 403 повторяется.
- ЗАПЛАНИРОВАНО: контролируемый runtime C на том же ID и токене.
- НЕ УСТАНОВЛЕНО: точная причина 403 и отсутствующих PNR/AllPlay данных.

---

# PROJECT_STATUS

## 2026-12-19 — Безопасное извлечение form-urlencoded POST field names

- Кодовый commit: `af62c0fb35ecd808ef9ad6b0761fd4f49af79b82`.
- `mods/MirageTs/Controller.cs`: `SafePostFieldNames` сохраняет прежний JSON parsing и дополнительно разбирает form-urlencoded через `HttpUtility.ParseQueryString`.
- В диагностический результат включаются только декодированные и очищенные имена полей; значения не читаются для вывода. Дубликаты исключаются, вывод ограничен 32 именами.
- Пустое/неподходящее тело остаётся `empty` или `non_json_body`; тело form-urlencoded без извлечённых имён обозначается `form_urlencoded_empty`.
- Повторное чтение файла подтвердило blob SHA `6dd1f522dd06bcf0cc923c8f447726cebf9a52fd`.
- GitHub Actions run `50500037934` для кодового commit был в состоянии `in_progress` на момент записи; шаг проверки JSON завершился success, сборка модулей ещё выполнялась.
- Отдельный unit-test harness для этого метода в репозитории не обнаружен; ожидаемый пример `_ref=secret&audio=value&token=secret` должен дать только имена `_ref,audio,token`, но это не следует считать выполненным runtime-тестом.
- B/C transport, request headers, UA, Borth, CDN policy и playback lifecycle не менялись.
- Причина отсутствующих PNR/PNK/PNW/PNC и 403 остаётся не установленной.

Статус:
- ВЫПОЛНЕНО, НО НЕ ПРОВЕРЕНО: изменение parser отправлено в рабочую ветку; CI ожидал завершения.
- ЗАПЛАНИРОВАНО: после успешной сборки снять runtime log штатного B с безопасными form field names, сопоставить с HAR, затем провести C на том же target ID.


Дата обновления: 2026-12-19

## Текущий этап — контролируемый тест /movies A/B/C

Этот раздел актуальнее предыдущих исторических записей ниже.

### Текущие Git-состояния
- Рабочий репозиторий: smersh16/lampac-tizen-mods.
- Ветка: fix/miragets-diag-lifecycle.
- Исходный подтверждённый HEAD перед этапом: e2a9914be95ec07102e05cb5d12eb9487ef72c33.
- Кодовые commits этапа: 3c68d597349b07e8c4bf8c1b9233e9b7fa8d4c36, 12a8aee2d878a25a676e19ecd673560920578ae7 и исправление компиляции 48759e7923f89acbfcd0f70bc449b19f742d5266.
- README модуля: 0b3356488aa26536d98e5e3181714bc44dfdc947.
- Последний WORK_LOG commit: 8feadfa23fbe79b4625b10c3451e41d57241f61b.
- Upstream smersh16/lampac не изменялся.

### Выполнено
- В Video добавлен необязательный movie_route_test=A|B|C; режим доступен только при debug=true.
- A: оригинальный /movies path ID, browser route.ContinueAsync без переписывания.
- B: целевой id_file, browser route.ContinueAsync с Url=newUrl.
- C: целевой id_file, существующий Route.FetchAsync.
- Тестовый режим обходит кешированную player session и создаёт новую сессию для каждого отдельного запроса.
- Обычный вызов без movie_route_test сохраняет прежний Route.FetchAsync путь.
- Диагностика фиксирует только JSON field names POST body, наличие/длину Borth, HTTP status, JSON shape и имена Borth/pn response headers; значения секретов не выводятся.
- README MirageTs и WORK_LOG дополнены инструкцией и описанием эксперимента.

### Проверки и фактический статус
- GitHub Actions #298 для commit 12a8aee2 завершился failure: CS8076/CS8361 в двух interpolated strings; ошибка исправлена в commit 48759e79.
- GitHub Actions #302 завершился success на commit 48759e7923f89acbfcd0f70bc449b19f742d5266; Build every module — success. Компиляция всех модулей подтверждена.
- По lampac_logs-8.txt подтверждено развёртывание commit beb659e19f1ea5f19f6966eaee42e0c00044e011. Однако во всех четырёх video-request movie_route_test=disabled; контролируемые режимы A/B/C фактически НЕ запускались.
- Точная причина CDN 403 не установлена.

### Следующий шаг
1. При debug=true выполнить три отдельных запроса /lite/mirage/video с одинаковыми id_file=890537 и token_movie, добавив movie_route_test=A, затем B, затем C.
2. Проверить, что query_keys включает movie_route_test и route-movie пишет test_mode=A/B/C соответственно; иначе режим не включился.
3. Сопоставить /movies response shape, AllPlay control WebSocket и manifest status.
4. Не присылать полные URL, token_movie, Borth или другие секретные значения.

## Runtime update — lampac_logs-8.txt

- Сервер загрузил MirageTs из fix/miragets-diag-lifecycle, commit beb659e19f1ea5f19f6966eaee42e0c00044e011.
- Во всех четырёх попытках movie_route_test=disabled; тест A/B/C не выполнен.
- Все четыре /movies вызова переписали source_path_id=890602 на target_path_id=890537 (три раза) или 890547 (один раз).
- Borth присутствует на исходящем /movies request, длина 153; ответ HTTP 200, response headers Borth и pn присутствуют.
- JSON /movies по-прежнему не содержит pnr/pnk/pnw/pnc; AllPlay control WebSocket отсутствует.
- Manifest-запросы получают 403; POST fetch к aport-as получает X-VD=token_decrypt при наличии Origin, Referer, Accepts-Controls и Authorizations.
- Вывод: Borth отсутствует — гипотеза исключена для этих запросов. Причина token_decrypt не установлена. Поскольку тестовые режимы отключены, влияние ID rewrite и Route.FetchAsync не разделено.
- Следующий шаг: выполнить реальные A/B/C с одинаковыми id_file=890537 и token_movie; проверить активацию по movie_route_test в query_keys и test_mode в route-movie.
- WORK_LOG запись: commit 8feadfa23fbe79b4625b10c3451e41d57241f61b.

## Актуальное обновление — сквозной аудит CDN 403 и AllPlay/Lampac

### Текущие Git-состояния
- Рабочий репозиторий: smersh16/lampac-tizen-mods.
- Ветка: fix/miragets-diag-lifecycle.
- Последний кодовый commit: da085b9269463ee6a1f272569f2c22fc86942027.
- Последний README commit: f772f4d6fdfde32a1e6055e4fbee5708fd67ac79.
- Последний WORK_LOG commit: 603a2401049ff60b13750a6b4da34d0d28a250ba.
- PROJECT_STATUS обновляется этой записью.
- Upstream smersh16/lampac не изменялся; main HEAD = 248284e25b26d1094d1a4939f723e44004ab31c9.
- GitHub Actions #281 (a8bcbd32), #285 (0317da60), #289 (079f34cb) и #291 (da085b92) завершились success; Build every module = success.

### Новые подтверждённые результаты
- В log4 успешная сессия id_file=890571 получила /movies response с pnr/pnk/pnw/pnc и открыла aport-as control WebSocket; первые manifest/init/segments были успешны. Segment 29 позднее получил 403 и в browser GET, и в fallback. Seek отправлен после первого 403, поэтому seek не является причиной исходного отказа.
- В log4 и log6 сессия id_file=890537 получила hlsSource, но корневые pnr/pnk/pnw/pnc отсутствовали; вместо control WS наблюдался echo.websocket.org. Три альтернативных manifest host вернули 403.
- log_site.txt подтверждает, что реальный источник отправлял Accepts-Controls и Authorizations не только на .m4s, но и на .m3u8 GET вместе с Origin/Referer.
- Предыдущие A/B тесты не изолировали Accepts-Controls/Authorizations для .m3u8. Результаты для .m4s/init нельзя распространять на master/media playlist.
- AllPlay client code использует getStreamToken/waitStreamToken и config_update для обновления edge/playlist auth state. /events — telemetry queue, не источник HLS URL или token refresh.
- Datavex api.datavex.ws/ping/ — отдельный embed/probe path; его нельзя считать AllPlay control heartbeat для userplay CDN.

### Изменения кода
- RememberResourceRequestHeaders раньше сохранял только пять стандартных заголовков. Это теряло Accepts-Controls, Authorizations и Client Hints/Sec-Fetch при APIRequest fallback.
- Allowlist расширен для Authorization, Authorizations, Accepts-Controls, Cache-Control, Pragma, Priority, Sec-CH-UA, Sec-Fetch и ранее поддерживаемых заголовков.
- network-request-headers/network-response-headers показывают имена этих заголовков без значений.
- Fallback передаёт custom authorization headers только если они действительно были в browser request/session snapshot; Cookie вручную не копируется.
- Удалён XHR hook, который подавлял Accepts-Controls/Authorizations на .m4s. Исходный log_site.txt показывает эти headers на .m4s и штатный OPTIONS 204; теперь Mirage сохраняет исходное поведение AllPlay, а preflight логируется.
- Для segment_index=29 в старом log4 причинность этого hook не доказана; его удаление устраняет необоснованное отличие от исходного клиента.
- Это подтверждённое исправление неполноты fallback, но оно не доказывает и само по себе не устраняет прямой browser manifest 403.

### Анализ причины 403 — статус
- Для id_file=890537 наиболее сильная гипотеза: неполная /movies auth config без pnr/pnk/pnw/pnc приводит к отсутствию AllPlay control channel и, возможно, недействительным/отсутствующим Accepts-Controls/Authorizations на manifest GET. Это согласуется с исходными запросами, где оба заголовка присутствуют на .m3u8.
- Гипотеза пока НЕ ДОКАЗАНА: в старом log6 нет значений/признаков Accepts-Controls и Authorizations для failed manifest GET. Нет и входящих WS config_update frames.
- Generic nginx 403 (548-byte HTML, без X-VD) отличается от A/B 403 с X-VD: origin_mismatch. Не считать их одной причиной.
- UA Chrome131 Windows в Playwright отличается от входящего Lampa UA Chrome159 Android, но успешная сессия 890571 в том же процессе показывает, что UA mismatch сам по себе не объясняет все отказы.
- BaseOnlineController.proxy и proxy_data получают один выбранный ProxyManager BaseGet; inherent proxy mismatch не подтверждён. RCH может менять маршрут HttpHydra относительно Playwright, но активность RCH в пользовательском конфиге неизвестна.
- Mirage.headers не передаётся в NewPageAsync и не меняет BrowserContext UA/JS fingerprint; не менять этот путь без доказательства конкретного header mismatch.

### Статусы
- ВЫПОЛНЕНО И ПРОВЕРЕНО: статический сквозной анализ log4/log6/log_site/events, AllPlay bundle, MirageTs Controller и upstream Lampac ProxyManager/Chromium/Http.
- ВЫПОЛНЕНО И ПРОВЕРЕНО: code commit a8bcbd32 прошёл CI #281 success; 0317da60 — #285 success; 079f34cb — #289 success; latest code commit da085b92 — #291 success.
- ВЫПОЛНЕНО И ПРОВЕРЕНО: README и WORK_LOG обновлены.
- НЕ ПОДТВЕРЖДЕНО: точная причина generic nginx 403; требуется наличие/отсутствие custom headers и WS config_update в failed runtime.
- НЕ ПРОВЕРЕНО: runtime после 0317da60.

### Следующий шаг
1. Дождаться CI #281.
2. Только после успешной сборки снять один свежий runtime log для той же проблемной записи.
3. Сопоставить route-movie root keys, player-websocket-frame config_update, network-response-403 origin/referer/custom-header flags и response X-VD.
4. Если custom headers отсутствуют при корректном Origin, подтвердить неполную AllPlay auth config. Если они присутствуют, перейти к URL-specific/edge/IP validation; не приписывать отказ заголовкам заранее.



Дата обновления: 2026-12-19

## Актуальное обновление — 2026-12-19: Playwright lifecycle и Datavex diagnostics

### Последний код
- Репозиторий: smersh16/lampac-tizen-mods.
- Ветка: fix/miragets-diag-lifecycle.
- Последний кодовый commit: fca43fc377c299519e63c4d526e40f2809176f6d.
- Документация MirageTs синхронизирована с EXTINF seek, lifecycle cleanup, ping и fingerprint diagnostics.
- Последний документальный commit WORK_LOG: a5541e3b2ee13bd0049ed01f232f4c894feedd4b; README commit: 47157224b0f139a8e39ce1786eb0f5295c530d65; PROJECT_STATUS обновляется этой записью.

### Выполненные изменения
- PlaywrightBrowser сохраняется как владелец активной player page; закрытие BrowserContext через Dispose добавлено при замене, ошибках и cleanup.
- Создание/замена player session и idle cleanup сериализованы lifecycle SemaphoreSlim.
- Сетевые callback и fallback привязаны к локальной странице сессии, не к изменяемому глобальному page.
- Datavex ping request/response/failure логируется в основном player session и DatavexProbe; probe возвращает ping_events.
- Добавлен browser-fingerprint: JS UA, navigator.platform, UA Client Hints, язык, screen/window размеры и DPR.
- Диагностика 403 включает Origin/Referer только как scheme + authority; наличие Authorization/Cookie/Accepts-Controls/Authorizations — только boolean flags.
- README больше не описывает старую формулу seek; документирована карта EXTINF и preroll до 4 секунд.

### Проверки и CI
- Ранее подтверждённый базовый HEAD 81ea7e829cc602d7f2b303a5b1bae3f1117fff9e имел успешный Actions #244.
- Новые commits #245–#250 выявили ошибки патча:
  - #245/#246: CS1503 — out discard затенён параметром события; исправлено типизированным out long в commit c50ec2e77a9518ea924368d32517a537740db5c3.
  - #250: CS1010 и каскадные ошибки парсера из-за двойных кавычек внутри C# verbatim JS string; исправлено в commit 5a7e3292c1fe0e85bd6a2371ddebd1d2657b7626.
- GitHub Actions #255 завершился success на commit 2b9453b2; в его дереве находится кодовая версия 5a7e3292 и обновлённая документация. Это подтверждает компиляцию lifecycle/ping/fingerprint изменений до последней синхронизации seek state.
- Commit fcef8f886c326ea1f6a10ccb6321f0a4ddb47690 добавил единый порядок блокировок для curenthsl.lastseek и idle cleanup.
- Commit 4c810834db3f769225ad9d57171ca94540d21de2 добавил guards для callbacks/route старой страницы и запрещает fallback после смены активной player session; Actions #260 завершился success.
- Actions #257 для fcef8f8 завершился success, подтвердив синхронизацию tuple/seek locks.
- Commits 97d1ebb475674c8852e6d916c0a2bd490809bff5 и 9276ccbc15baa851235ba3f3b8da84db9c724f1d привязали cache wait/fallback/seek к странице исходной сессии; Actions #263/#264 завершились success.
- Commit 6ca9eee321fdc8cd69b453756a94bcac83d4cc69 добавил безопасную диагностику sent/received frames AllPlay control WebSocket; Actions #268 завершился success.
- Commit b0f9a8178b2df5c8febd42add0e8982697c9c6bb обновляет idle timestamp при сетевых запросах и WS frames, а также безопасно фиксирует сводку POST /events без секретов; Actions #271 завершился success.
- Последний commit fca43fc377c299519e63c4d526e40f2809176f6d добавил network-preflight диагностику OPTIONS для userplay.live .m4s и X-VD в allowlist 403 response headers; Actions #275 завершился success: Build every module = Build succeeded, 0 Error(s).
- Actions #251–#253 относятся к предыдущим SHA до последнего исправления fingerprint-литерала.
- CI workflow подтверждает компиляцию с checkout lampac-nextgen/lampac, но не runtime playback.

### Неизвестное / ограничения
- Runtime cleanup BrowserContext, timer, player A → player B не проверен.
- Фактические интервалы и статусы Datavex ping не получены; не доказано, что ping является обязательным heartbeat.
- Browser fingerprint и безопасные Origin/Referer поля для nginx 403 ещё не проверены на реальном запуске.
- Причина CDN nginx 403 остаётся неустановленной.
- CORS suppression и CDN header policy не менялись; Mirage.headers не менялся.
- Upstream smersh16/lampac в этом этапе не изменялся.

### Статусы
- ВЫПОЛНЕНО, НО НЕ ПРОВЕРЕНО: изменения Controller.cs и README опубликованы.
- ВЫПОЛНЕНО И ПРОВЕРЕНО: CI #255 success для кода 5a7e3292.
- ВЫПОЛНЕНО И ПРОВЕРЕНО: CI #255/#256 success для кода 5a7e3292; #257 success для fcef8f8; #260 success для 4c81083; #263/#264 success для 97d1ebb/9276ccb; #268 success для 6ca9eee3; #271 success для b0f9a817.
- ВЫПОЛНЕНО И ПРОВЕРЕНО: CI #275 success для последнего кода fca43fc; последующие изменения только документационные.
- В ПРОЦЕССЕ: CI для последних документационных commits.
- НЕ ПРОВЕРЕНО: runtime cleanup, ping, fingerprint, CDN 403.
- НЕ ПОДТВЕРЖДЕНО: связь ping с длительной паузой или CDN 403.

### Следующий шаг
1. Дождаться успешного Actions run на SHA 5a7e3292 или более позднем кодовом SHA; исправить любые оставшиеся ошибки.
2. Развернуть сборку на Lampac и снять browser-fingerprint, datavex-ping и network-response-403.
3. Сопоставить ping во время паузы/возобновления с ответами CDN.
4. Только после runtime-данных решать, нужны ли изменения UA, заголовков или CORS policy.


## Актуальное обновление — 2026-12-19: анализ lampac_logs_6.txt

- Последний подтверждённый commit рабочей ветки по стартовому логу ModuleRepository: `68e776fc3bc0b3dddb40d3be37a9c7e6d2d0bb19`. Этот commit только переименовывает локальные переменные в диагностике HTTP 403 (исправление CS0136); он не меняет сетевое поведение. В log6 модуль MirageTs успешно скомпилирован и загружен.
- Исследовательский файл `mirage/lampac_logs_6.txt`, blob SHA `9fbb28f2b4b1c4c2ab6f3b0f8a649d80d040b31e`.
- После запуска сервера запрос `id_file=890537` снова создаёт новую Playwright page, получает свежий JSON с `hls_fields_present=True`, но все три manifest GET (userplay.live, play-revers.live, reserve-stream.com) получают 403. Далее `all manifest URLs exhausted`, `master_present=false`, `captured_resources=0`, `initial_capture_timeout`, HTTP 503.
- Для всех трёх manifest 403 диагностика показывает `server=nginx`, `content-length=548` и стандартную HTML-страницу nginx 403. В показанных заголовках нет `cf-ray`, `cf-mitigated`, `via`, `x-cache`; `X-VD: origin_mismatch` не зафиксирован. Это отличается от ранее исследованных A/B 403 с `X-VD: origin_mismatch`; считать причины одинаковыми нельзя.
- Запросы manifest отправляет Playwright-контекст с UA Chrome 131. Входящий HTTP-запрос к Lampac имеет UA Chrome 159. Это не один и тот же User-Agent: исходный код Lampac Chromium задаёт `BrowserNewContextOptions.UserAgent = Http.UserAgent`, где `Http.UserAgent` и client hints зафиксированы на Chrome 131. Само различие не доказывает причину 403.
- Для этого запуска подтверждено: получение JSON от endpoint `/movies/` успешно (HTTP 200), а отказы происходят на последующих CDN manifest GET. Полные подписанные URL, значения Origin/Referer и причина nginx 403 в log6 не раскрыты.
- Следовательно, перезапуск не устранил отказ в данном запуске. Ошибка извлечения видео причинно следует за тремя manifest 403; внутренняя причина отказа nginx пока не установлена.
- Отдельный кодовый риск для последующего аудита: MirageTs создаёт PlaywrightBrowser локально и вызывает `NewPageAsync(... keepopen:false)`, но в исследованном `goMovie()` закрывает только `IPage`; явного `PlaywrightBrowser.Dispose()` / закрытия созданного BrowserContext в этом пути не видно. Это возможный lifecycle/resource leak, но log6 не доказывает его связь с manifest 403.
- Следующий шаг: получить/зафиксировать безопасные атрибуты именно трёх manifest запросов — наличие и значения Origin, Referer (без query/path-секретов), Sec-Fetch-Site/Mode, фактический proxy/egress и полный набор response headers; затем сопоставить с A/B матрицей. Не менять header policy по одному этому логу.


Дата обновления: 2026-12-18

## Проект

- Основной репозиторий: https://github.com/smersh16/lampac-tizen-mods
- Рабочая ветка: `fix/miragets-diag-lifecycle` (от `fix/miragets-resource-mapping`).
- Последний кодовый commit на момент предыдущего обновления: `4eabde6afb736861bb8352f0dba9380eee2f51ea` (fallback APIRequest timeout 10 секунд, с резервом времени для seek). Актуальные последующие кодовые commits зафиксированы ниже в обновлении от 18.12.2026; более ранние: `88123361beb82cdc159212d4a14f87f55ca38054`, `13ec84d046e965c4ece7386112efd94604dbb2d8`, `f92e967c6508070a368bf574b47d46628f540fe5`, `7b5e75fba018390249e80b03e6334554f7f5ffb1`. База feature branch: `f973c0433e5d031f0ac0c7b8cf2161a4413c8138`.
- Исследовательский репозиторий: https://github.com/smersh16/br
- Исследовательская ветка: `main`
- Подтверждённый HEAD исследовательского репозитория на 18.12.2026: `cbc4aba63c9344b5483cba7602dbfcc1d897ea5c`

## Подтверждённое состояние

- Исправлено подключение `ResourceCache.cs` в `manifest.json`; пользователь подтвердил исчезновение ошибки компиляции.
- Сквозная диагностическая трассировка добавлена в `mods/MirageTs/Controller.cs`; документация диагностики находится в `mods/MirageTs/README.md`.
- Commit `bfa4afcc91da0eb8a0b6d3c7099225262bf3473c` содержит финальную на данный момент версию диагностики и сохранение исходной семантики обработки ошибок в `Index`.
- GitHub Actions #150 для кодового commit `bfa4afc` завершился `success`. Push-run #152 для документационного commit `5e751cc` проверен: `completed / success`. Для более поздних документационных коммитов c193633 и daa2f93 отдельный CI run в ответе GitHub API не найден.
- В workflow модуль собирается вместе с checkout `lampac-nextgen/lampac`; успешная сборка подтверждает компиляционную совместимость с выбранной workflow версией Lampac, но не runtime playback.
- Пользователь подтвердил, что после получения списка серий нажимал на конкретную серию и запускал воспроизведение. В присланном блоке логов при этом отсутствуют `video-request` и `video`.
- Проверен контракт Lampac `EpisodeTpl` и клиентский обработчик Lampac Online plugin (исходник `lampame/LampaC`, commit `34aaa374323abfdd0e30bc6e4fad6df9a1ce799c`, версия плагина 1.9.2): выбранный элемент с `method=call` запрашивает `file.url` через `network.native(account(file.url))`; для MirageTs это `/lite/mirage/video`. `streamlink` используется для остальных элементов playlist в зависимости от выбранного player mode; он не заменяет запрос `url` для первично выбранной серии в обычном сценарии.
- `account()` добавляет account/uid/token/nws_id query-параметры, не меняя route path.
- Логи `episode-list` подтверждают шесть сформированных EpisodeDto и `method=call`; `rjson_arg=False` означает, что Lampac штатно отдаёт HTML. Наличие ключа `rjson` в query не означает JSON-режим. `EmptyResult` после записи тела через `ContentTpl` штатен.
- Следовательно, текущая точка локализации — между клиентским нажатием и входом HTTP GET `/lite/mirage/video` в action. Причина пока не установлена; HLS/Playwright ещё не достигнуты по имеющимся логам.


- Дополнительно прослежена клиентская цепочка Lampac 1.9.2: HTML .videos__item[data-json] разбирается через parseJsonDate; onEnter вызывает getFileUrl(item); для Tizen (не Apple) и method=call выполняется network.native(account(file.url)); ответ должен содержать url, после чего Lampa запускает плеер. MirageTs Video() формирует именно такой JSON через VideoTpl.ToJson("play", hls, ...). Контракт DTO и обработчика согласован.
- Гипотеза несовпадения advertised host исключена уточнением пользователя: Lampa изначально обращается к Lampac по `192.168.10.40`.

- Проверен фактический порядок middleware Lampac Startup.Configure: Staticache → первый UseModule → ранний OverrideResponse → static/proxy ветки → WAF → Authorization → Accsdb → второй UseModule → поздний OverrideResponse → RateLimiter → endpoints. WAF находится до MVC, но после первого module hook.
- WAF в базовых defaults включён, bypassLocalIP=false, общий лимит .* — 50 запросов/сек на IP. MirageTs повышает лимит только для /lite/mirage/trans/ и /lite/mirage/ts/, не для /lite/mirage/video. RequestInfo определяет IsLocalIp, но WAF всё равно применяет rate limit к локальным IP, если bypassLocalIP не включён. MirageController/BaseController не имеют [AllowAnonymous], поэтому AnonymousRequest не должен выставлять bypass для этого endpoint. Это возможная, но не подтверждённая причина HTTP 429.
- Staticache может обслужить GET до первого module hook только при совпавшем custom route/cache hit либо конфигурации always; при manually:true, always=false и отсутствии custom route запрос проходит дальше. Пользовательская конфигурация Staticache не доступна, поэтому эта ветка не доказана.

## Текущая реализация и границы

- MirageTs регистрирует HTTP routes через ASP.NET Core controller и наследует `BaseOnlineController<ModuleConf>`.
- `ModInit.Invoke` возвращает `ModuleOnlineItem` только если Chromium не отключён; конфигурация загружается через `ModuleInvoke.Init("Mirage", ...)`.
- `Index` строит `MovieTpl` / `SeasonTpl` / `VoiceTpl` / `EpisodeTpl` и отдаёт их через Lampac `ContentTpl`.
- Ссылки эпизодов направляют клиент на `/lite/mirage/video` и `/lite/mirage/video.m3u8`; локальные HLS ресурсы обслуживаются через `/lite/mirage/trans/{resourceId}` и `/lite/mirage/ts/{resourceId}`.
- В README указано, что включение подробной диагностики требует `debug: true` в `init.conf` и перезапуска Lampac.
- Статический аудит ранее выявил риск: MirageTs захватывает ресурсы активного AllPlay, но cache miss локального resource endpoint не гарантирует upstream загрузку запрошенного ресурса. Это кандидат на причину, а не подтверждённый runtime диагноз.
- Полноценная обработка HTTP Range / HLS BYTERANGE не подтверждена; общие static state для HLS/remux требуют отдельной оценки при конкурентных запросах.

## Статусы

- ВЫПОЛНЕНО И ПРОВЕРЕНО: commit `77c5870` с middleware-диагностикой; GitHub Actions #162 — success (Check JSON и Build every module).

- ВЫПОЛНЕНО И ПРОВЕРЕНО: исправление динамической компиляции ResourceCache.
- ВЫПОЛНЕНО И ПРОВЕРЕНО: сквозная диагностика; CI #150 success на HEAD `bfa4afc`.
- ВЫПОЛНЕНО И ПРОВЕРЕНО: статическая сверка базового контракта Lampac `BaseOnlineController` / `ContentTpl`, `EpisodeTpl` и клиентского обработчика `method=call`.
- ВЫПОЛНЕНО И ПРОВЕРЕНО: диагностический hook в ModInit.cs собран CI #162 success; ожидается runtime проверка на Lampac.
- В ПРОЦЕССЕ: end-to-end проверка контракта Lampac → MirageTs → AllPlay → локальные HLS routes → Lampa/Tizen.
- НЕ ВЫПОЛНЕНО: успешное воспроизведение на целевом Tizen.
- НЕ ПОДТВЕРЖДЕНО: точная причина сообщения «Видео не найдено или повреждено».

## Следующий шаг

1. Развернуть сборку с commit 77c5870 на Lampac.
2. При debug: true воспроизвести один выбор серии и сопоставить [pipeline] stage=first-module, stage=second-module, response и video-request. Логирование выводит только query key names, признаки состояния RequestInfo и итоговый статус/Content-Type; значения токенов не выводятся.
3. Интерпретация: нет first-module — запрос не дошёл до первого module hook (возможен Staticache cache hit либо запрос не отправлен/перехвачен раньше); есть только first-module — остановка между первым и вторым hook (WAF/Authorization/Accsdb/ранний OverrideResponse); есть оба hook, но нет video-request — поздний OverrideResponse/RateLimiter/маршрутизация. HTTP 429 после первого, но до второго укажет на WAF, после второго — на более поздний RateLimiter.
4. Не менять HLS/Playwright/cache logic до установления, что Video() реально вызывается.


## Обновление — 2026-12-18: защита диагностических callbacks

- Подтверждённая причина падения: отложенный Playwright callback обращался к HttpContext.TraceIdentifier после освобождения IFeatureCollection.
- В отдельной ветке fix/miragets-diag-lifecycle подготовлено исправление: захват TraceIdentifier в начале HTTP action, передача строки в Playwright callbacks, no-throw Diag/DiagException, защита event callbacks и Response.OnCompleted.
- Изменения не затрагивают HLS, ResourceCache, remux, качество или управление плеером.
- Текущий статус: В ПРОЦЕССЕ; код и документация отправлены в отдельную ветку. CI run `50292914928` ещё выполняется; runtime-тест на Lampac не проводился.

## Обновление — 2026-12-18: fallback отсутствующих HLS-ресурсов

- В `mods/MirageTs/Controller.cs` добавлена прямая докачка через `page.Context.APIRequest` при локальном cache miss (после короткой задержки) и при исключении `response.BodyAsync()` для распознанных media/playlist response.
- Параллельные обращения к одному resource ID используют одну общую задачу fallback в пределах текущей сессии.
- В fallback передаются только Accept, Accept-Language, Referer и User-Agent. Cookie вручную не копируются; APIRequestContext связан с BrowserContext и использует его cookie storage.
- В кеш сохраняются только HTTP 200 и прошедшие базовую проверку тела данные. HTTP 206 не принимается как полный ресурс.
- При неудаче fallback прежний seek остаётся запасным механизмом. Формула seek, HLS rewriting, ResourceCache identity, remux и pause flow не менялись.
- Добавлена диагностика `cache-fallback` без полного upstream URL, query, cookie и токенов.
- Документация обновлена в `mods/MirageTs/README.md` и `WORK_LOG.md`.

Статусы:
- ВЫПОЛНЕНО, НО НЕ ПРОВЕРЕНО: fallback-логика внесена и опубликована в feature branch.
- НЕ ПОДТВЕРЖДЕНО: CI для новых commits, успешный запрос CDN через APIRequestContext, фактическое использование proxy и устранение cache miss на Lampac.
- Runtime-тест на реальном крупном 2160p сегменте ещё не выполнен.

Следующий шаг:
1. Проверить GitHub Actions для актуального HEAD feature branch.
2. Если сборка успешна — развернуть эту сборку на Lampac.
3. Проверить fallback для ранее проблемного сегмента: cache-fallback start → success → local-trans result=200.
4. Отдельно проверить поведение при upstream 403/206 и отсутствие повторных запросов для одного resource ID.

Дополнительная проверка:
- В исходниках Playwright подтверждено, что APIRequestContext, связанный с BrowserContext, использует cookie storage этого контекста и proxy из BrowserContext либо глобальных настроек браузера. Lampac создаёт BrowserContext с `proxy_data`.
- Opaque media response после fallback дополнительно классифицируется по сигнатуре TS/fMP4; для fMP4 media fragment восстанавливается тип `video/iso.segment` и признак сегмента.
- CI run `50311100397` завершился failure: MirageTs CS0246 — неверное имя Playwright options type. Исправлено в commit `298ffea96c7f19e0c07b8a13165702fec0c6af93`; CI run `50311488331` для этого commit завершился success. Для последнего code commit `4eabde6afb736861bb8352f0dba9380eee2f51ea` выполняется CI run `50311678183`.
- Документационные commits: `925875d5d8a1f6b328e4303e01ae11d0bcfd96de`, `167e923a4e1120a68da9def02ebbc0aa604c6c5c`, `af7ef5e24b2e0b978e96f889484eaa1cd8737375`, `43b203312b5ff5b2af715359999d857f9e93c05b`.
- После чтения тела fallback APIResponse освобождается через `DisposeAsync()`, чтобы не удерживать большие сегменты в памяти APIRequestContext.
- Документация дополнена: commits `164f88a97d2ead19717a2827e1077eefaf264c46` и `af04f97e4fedf2945a3e4eee0381032c6e3e7ce8`.
- В generated API Microsoft.Playwright подтверждена сигнатура `GetAsync(string, APIRequestContextOptions?)`; ошибка имени типа исправлена.
- `IAPIResponse.DisposeAsync()` подтверждён исходниками Playwright и используется для освобождения тела ответа.
- Статус: В ПРОЦЕССЕ; ожидается CI run `50311488331`, runtime-докачка CDN не проверена.
- Fallback GET ограничен 10 секундами при локальном ожидании 20 секунд, чтобы после ошибки оставалось время для seek.
- Runtime CDN-тест и проверка воспроизведения на Tizen не выполнены.


## Обновление — 2026-12-18: ранний capture заголовков и повтор fallback/seek

Последнее состояние feature branch:
- Ветка: `fix/miragets-diag-lifecycle`.
- Предыдущий подтверждённый HEAD: `c3d157a12ed0406455dae43b7b87cc1d34cbaebe`.
- Предыдущий кодовый commit `4eabde6afb736861bb8352f0dba9380eee2f51ea`: GitHub Actions run `50311678183` завершился `completed / success`.
- Новые commits в этой сессии: `ce867692634673ae58ab04f52a375db374da3e5d` (ResourceCache URL lookup), `6a3bad99c37adf86876d99c8378eae243bea51da` (request header capture, fallback task eviction, seek cooldown), `efa5c8ebf85ccea16c621f3bfe4d7533841e4c3a` (retry fallback after headers arrive).

Изменения:
- `MirageResourceCache.TryGetByUrl` находит уже зарегистрированный URL без регистрации посторонних ресурсов.
- Playwright `Request` сохраняет разрешённые заголовки до получения upstream response.
- Если fallback начался без заголовков, а они появились позже, текущий `WaitCacheFile` повторяет fallback один раз.
- Неудачная Lazy-задача удаляется условно по совпадению ключа и объекта задачи; успешная остаётся для совместного использования.
- Seek того же target можно повторить после 8 секунд; параллельные запросы в cooldown не дублируют команду.

Границы:
- Не менялись HLS rewrite, ResourceCache identity, remux, TS/fMP4 обработка и pause flow.
- Формула seek остаётся `index * 6 - 10`; расчёт по `EXTINF` не реализован.
- Наличие корректных заголовков не гарантирует, что CDN примет fallback GET.
- Взаимодействие с Player 2 / AllPlay не менялось: формат seek postMessage сохранён.

Статусы:
- ВЫПОЛНЕНО, НО НЕ ПРОВЕРЕНО: изменения опубликованы в feature branch.
- ВЫПОЛНЕНО И ПРОВЕРЕНО: CI run `50311678183` для предыдущего кодового commit `4eabde6` завершился success.
- ЗАПЛАНИРОВАНО: CI для новых commits и runtime-тест на Lampac/Tizen.
- НЕ ПОДТВЕРЖДЕНО: успешная докачка проблемного сегмента и end-to-end playback.

Следующий шаг:
1. Проверить GitHub Actions для текущего HEAD feature branch.
2. При успешной сборке развернуть сборку на Lampac.
3. Проверить захват request headers до response, fallback retry и local-trans 200 для того же целевого resource ID.
4. Если fallback остаётся 403 с заголовками, исследовать дополнительные требования CDN; не предполагать, что проблема решена одним Referer/User-Agent.
5. Отдельно оценить фактическую длительность сегментов и seek target по `EXTINF`.


## Обновление — 2026-12-18: исправление CI №203

- CI №203 / run `50325133741` завершился failure: MirageTs CS0165 — `retrySeek` мог быть неинициализирован при short-circuit выражении.
- Исправление: `retrySeek` инициализируется до выражения `&&`; поведение seek не меняется.
- Commit: `aba1fc7afbb97fea9788facfd71f4cdc46941560`; повторный CI run `50326943078` завершился `completed / success`.
- Последующий HEAD `5be813526211379b7f762cae18f77dd4b78e7ec8` также собран успешно: run `50326982448`.
- Статус исправления: ВЫПОЛНЕНО И ПРОВЕРЕНО.


## Актуализация — 2026-12-18: Origin и session-level fallback headers

Текущая версия:
- Рабочая ветка: fix/miragets-diag-lifecycle.
- Последний подтверждённый HEAD до этого документационного обновления: 8b7eaa04497b76ccbf194426f0f02052105efd06.
- Последний кодовый commit: 13a7b479e5c251e5d4a1a6333b83e84940a8fe1c.
- Предыдущие кодовые commits этого изменения: d92ce036e31045d678e2a8027a6013f31303deb8, e1e9c957b74d9db0b62d7d01261be1b10fcc67e3.
- Документационные commits: 8bdea769e68379f47286607d72e7d095fe653ef9, 45e1f0b58317de185fdd69a9d0c14ad9f4725231, 8b7eaa04497b76ccbf194426f0f02052105efd06.
- Исследовательский репозиторий smersh16/br, main: HEAD cbc4aba63c9344b5483cba7602dbfcc1d897ea5c. Проверены lampac_logs.txt, lampac_logs-1.txt и содержимое mirage/.

Подтверждённая причина предыдущих 403:
- В fallback allowlist отсутствовал Origin.
- Для исследованных CDN URL матрица WORK_LOG показывает: playlist и init .mp4 требуют Origin; media .m4s требует Origin + Referer. Bearer и Accepts-Controls не требовались в контролируемых сериях.
- В новом runtime-логе один из cache-miss ресурсов начинал fallback до того, как браузер запросил именно этот сегмент; fallback не имел resource-specific headers. После seek браузер начинал загружать другие сегменты того же upstream host.

Изменения в Controller.cs:
- Origin добавлен в allowlist.
- Per-resource headers объединяются, а не теряют ранее сохранённые значения.
- Origin/Referer из фактических Playwright Request/Response сохраняются также в session snapshot по upstream authority (scheme + host + port).
- Для незапрошенного resource fallback объединяет собственные заголовки с ранее наблюдавшимися Origin/Referer только того же upstream authority; per-resource значения имеют приоритет.
- Retry после первой попытки теперь проверяет наличие контекста: Origin для playlist/init .mp4, Origin + Referer для .m4s. Повтор выполняется один раз, когда требуемые заголовки фактически появились.
- Session snapshot очищается при очистке cache и старте новой player session.
- Добавлена диагностика network-response-headers; значения заголовков не выводятся.
- Не менялись HLS rewrite, ResourceCache identity/hash, seek formula/cooldown, remux, TS/fMP4 pipeline и pause flow. Cookie/Authorization вручную не копируются.

Документация:
- Обновлены mods/MirageTs/README.md и WORK_LOG.md.
- WORK_LOG дополнен уточнением экспериментальных требований CDN и ограничений их применимости.

Проверки и статус:
- ВЫПОЛНЕНО, НО НЕ ПРОВЕРЕНО: код опубликован в feature branch.
- Статический просмотр новых точек захвата, объединения, retry и очистки выполнен.
- GitHub Actions run `50341541028` для кодового commit `13a7b479e5c251e5d4a1a6333b83e84940a8fe1c` был `in_progress` при последней проверке.
- GitHub Actions run `50341665836` для документационного commit `8b7eaa04497b76ccbf194426f0f02052105efd06` был `queued` при последней проверке.
- Локальная сборка не запускалась; runtime на Lampac/Tizen не выполнялся.

Следующий шаг:
1. Дождаться CI для текущего HEAD и проверить все jobs.
2. Если сборка успешна, развернуть ветку на Lampac.
3. Проверить целевой сценарий: первоначальный fallback без контекста → seek → захват Origin/Referer соседнего ресурса того же upstream host → один retry → CDN HTTP 200 → сохранение целевого resource ID → cache-wait available → local-trans 200.
4. Если контекст не появляется или CDN продолжает возвращать 403, использовать network-response-headers и header_source/forwarded_headers для локализации; значения заголовков не выводить.


## Актуализация — 2026-12-18: stale player session после неудачной замены

Подтверждённая причина:
- В runtime-логе `lampac_logs-2.txt` запуск другого фильма очищал `MirageResourceCache`, но при неудаче нового Playwright запуска старый `curenthsl` оставался доступен.
- Последующий запрос к предыдущему фильму повторно использовал старый HLS URL (`reusing cached player session`), хотя соответствующий resource ID уже отсутствовал в ResourceCache; результат — `local-trans 404 unknown_resource_id`.

Изменения:
- В `goMovie()` предыдущая cached player session инвалидируется до замены страницы и очистки ресурсов.
- При timeout или исключении закрытая страница обнуляется, cached HLS сбрасывается, частично собранные ресурсы и fallback state очищаются.
- Добавлена диагностика `player-session invalidated`.

Проверка нового кода:
- Кодовый commit: `6dc5a9c683f31729aac784b9b321f86de2485210`.
- Push подтверждён; GitHub Actions для этого commit ещё требуется проверить.
- Runtime-проверка исправления не выполнялась.

Текущая диагностика CDN:
- Первичные playlist/init/segments в `lampac_logs-2.txt` успешно отдавались с HTTP 200.
- Fallback сегментов 17–21 с session Origin/Referer успешно завершался HTTP 200.
- Fallback segment_index 22 с теми же заголовками получил HTTP 403; seek завершился локальным 404. Причина этого конкретного 403 не установлена.
- Для других ресурсов обнаружен response-body lifecycle сбой; отдельный fallback timeout при том, что браузер позже получил 200.
- Отдельные запуски id_file=890537 не получили master playlist из-за upstream 403; причина не установлена.

Следующий шаг:
1. Проверить CI commit `6dc5a9c683f31729aac784b9b321f86de2485210`.
2. Выполнить runtime-сценарий A → неудачный запуск B → повтор A и убедиться, что старый HLS больше не переиспользуется после очистки ResourceCache.
3. После этого отдельно исследовать CDN 403 и чтение response body; не менять уже подтверждённую матрицу Origin/Referer без новых доказательств.


## Актуализация — 2026-12-18: анализ HLS seek и временной карты ресурсов

Подтверждённое состояние:
- Кодовый HEAD рабочей ветки: `740f8a32736284412dd0c505e1f54d2e026eb128`; GitHub Actions push run #217 (`50344331921`) — `completed / success`.
- Исследовательский `smersh16/br:main` обновлён до `a6c6eae639de1cc6c0cf2f1ce9be4e03255290bf`.
- Точный bundle из Initiator `602.3b7abfed.js` в `smersh16/br` отсутствует. Там сохранён другой bundle `source/602.4e0f2f58.js`; его поведение нельзя без проверки приравнивать к runtime-версии.
- В более новом HLS bundle виден media `seeking` callback `onMediaSeeking`; HLS выбирает фрагменты на основе текущей позиции media и playlist details, а не по имени `seg-N`. Это подтверждает общий механизм, но не заменяет анализ точной runtime-версии.
- `MirageResourceCache.Resource` хранит upstream URL, ContentType и Extension; временной информации HLS в объекте нет. Resource ID — SHA-256 от полного нормализованного URI (fragment удаляется, query остаётся).
- `RewritePlaylist()` переписывает URI построчно и сохраняет директивы `EXTINF` / `MEDIA-SEQUENCE` без разбора и построения временной карты.
- `WaitCacheFile()` извлекает номер из `seg-N` и рассчитывает seek как `indexSeg * 6 - 10`; при №22 это 122 секунды. Фактическая длительность сегментов и media sequence в расчёте не участвуют.

Последний runtime-результат:
- В `lampac_logs-3.txt` сегменты 17–21 успешно восстановлены fallback-запросом (CDN 200, local-trans 200).
- Сегмент 22: fallback с Origin + Referer вернул CDN 403; seek 122 был отправлен трижды; после seek появились другие resource IDs, целевой resource ID не появился, local-trans завершился 404.
- Следовательно, cache miss сегмента 22 подтверждён. Неверный seek как причина 403 не доказан: HTTP 403 произошёл до seek. Нельзя смешивать отказ CDN и последующую неудачу поиска целевого ресурса.

Важное ограничение данных:
- Playlist с `EXTINF:4.000`, ранее присланный пользователем, содержит сегменты 1–16. Его принадлежность runtime-сессии из `lampac_logs-3.txt` не установлена. Нельзя считать, что сегмент 22 этой сессии обязательно имеет длительность 4 секунды.
- Initiator stack показывает цепочку AllPlay `seeking` → HLS `tick/doTickIdle/loadFragment` → XHR, но не раскрывает фактический currentTime, выбранный HLS fragment SN и URI этого фрагмента.

Статусы:
- ВЫПОЛНЕНО И ПРОВЕРЕНО: статический анализ `Controller.cs`, `ResourceCache.cs`, HLS/AllPlay файлов из `smersh16/br` и runtime-лога `lampac_logs-3.txt`.
- ВЫПОЛНЕНО И ПРОВЕРЕНО: CI для кодового HEAD `740f8a3` — success.
- НЕ ПОДТВЕРЖДЕНО: точная причина CDN 403 сегмента 22; корректность seek 122; соответствие playlist 4s данной runtime-сессии.
- ЗАПЛАНИРОВАНО: получить точный bundle `602.3b7abfed.js` и playlist с сегментами 17–22 из той же runtime-сессии; затем построить диагностическое сопоставление URI/resource ID ↔ media sequence ↔ EXTINF ↔ временной интервал без изменения отдаваемого playlist.

Следующий шаг:
1. Сохранить из браузерного Network/Cache точный файл `602.3b7abfed.js` и добавить в `smersh16/br` (или передать файл для анализа).
2. Получить исходный media playlist именно из той сессии, где запрашивался resource ID `d084...`, включая строки сегментов 17–22 и все относящиеся к ним EXTINF/MEDIA-SEQUENCE/DISCONTINUITY.
3. Сопоставить seek 122 с фактическим временным интервалом сегмента и с тем URI, который HLS запросил после seeking.
4. Только после подтверждения временной карты решать, нужна ли диагностическая карта в MirageTs и как учитывать discontinuity, EXT-X-START, byte ranges и renditions.

Код не менялся. HLS rewrite, ResourceCache identity и формула seek оставлены без изменений.


## Уточнение по точному HLS runtime bundle — 2026-12-18

Предыдущее ограничение «точный bundle 602.3b7abfed.js отсутствует» снято: пользователь указал файл, он найден в `smersh16/br/main/mirage/602.3b7abfed.js`.

Проверенный артефакт:
- SHA blob: `6d14d19c8a93940b0aaabbb231bc0ba76e92b20b`.
- Размер: 2,122,301 байт.
- Версия HLS.js в bundle: `1.7.4`.

Подтверждённая механика:
- HLS StreamController подписывается на media seeking/seeked events.
- После seek HLS scheduler вызывает `getNextFragment()`; для позиционного выбора используется `getFragmentAtPosition(position, ...)`.
- Fragment lookup работает с playlist `details.fragments`, `endSN`, `fragmentHint`, `fragPrevious` и `maxFragLookUpTolerance`; выбор основан на временной позиции в playlist.
- Это подтверждает, что HLS определяет fragment/SN/URI по временной шкале playlist, а не по basename `seg-N`.
- AllPlay app `mirage/app.56333d54.js` имеет отдельный `onSeeking` handler для состояния плеера; Initiator stack показывает передачу события в HLS tick/fragment-loading pipeline.

Следствия для MirageTs:
- `indexSeg * 6 - 10` — собственная эвристика MirageTs для seek retry, не часть алгоритма HLS.
- Одного имени `seg-N` недостаточно, чтобы вычислить точную позицию сегмента.
- Нужна диагностическая карта playlist URI/resource ID ↔ media sequence/SN ↔ EXTINF duration/start/end ↔ discontinuity sequence/CC.
- Первоначальный CDN 403 сегмента 22 произошёл до seek; анализ HLS bundle не объясняет и не меняет причину этого 403.

Не установлено:
- Конкретные `media.currentTime`, fragment SN и upstream URI, выбранные HLS в runtime-сессии из `lampac_logs-3.txt`.
- Причина HTTP 403 на fallback сегмента 22.
- Принадлежность ранее присланного playlist с 4-секундными сегментами той же runtime-сессии.

Статусы:
- ВЫПОЛНЕНО И ПРОВЕРЕНО: исследован точный HLS bundle из Initiator.
- ВЫПОЛНЕНО И ПРОВЕРЕНО: подтверждён позиционный выбор fragment по playlist timeline.
- НЕ ПОДТВЕРЖДЕНО: фактический fragment target конкретного runtime seek и причина CDN 403.
- ЗАПЛАНИРОВАНО: спроектировать минимальную read-only диагностику временной карты playlist/resource до любых изменений playback logic.

Следующий шаг:
Подготовить минимальный parser/mapping для диагностики `EXTINF`, `MEDIA-SEQUENCE`, `DISCONTINUITY-SEQUENCE`, `DISCONTINUITY`, `BYTERANGE`, `MAP`, `EXT-X-START` и identity rendition. Логировать также фактический seek position и связь последующего browser request с resource ID. Query strings, токены, cookie и значения заголовков в лог не писать.

Код не менялся; текущая формула seek и HLS response rewrite не изменялись.


## Актуальное дополнение — разбор поздней части lampac_logs-3.txt (2026-12-18)

Проверенные источники:
- `smersh16/br:main` HEAD: `42f456830fbca0a7482ccd7e9cfe2c941a8a4b69`.
- `mirage/lampac_logs-3.txt`, blob SHA `76e1c00ee4d71888542af3546b5510dc366f658f`.
- Рабочая ветка `fix/miragets-diag-lifecycle`, HEAD до этой записи: `bced52c9365bad1dd455aa897216b73813682705`.
- Код `Controller.cs` не менялся.

### Новые подтверждённые результаты

1. **Сегмент 22 / исходная сессия 890571**
   - Сегменты 17–21: fallback CDN 200 и local-trans 200.
   - Целевой resource `d084...` (segment_index=22): fallback с Origin + Referer получил 403 до seek.
   - После seek браузер запросил другой resource `85ffe...`, который получил 200 и был сохранён; следующий `07105...` получил 403.
   - Затем HLS переключался на резервные URL: один manifest вернул 403, другой host `reserve-stream.com` вернул 200 и последующие сегменты сохранялись.
   - Следовательно, это выборочный отказ конкретных URI, а не доказанная недоступность всего host. Точная причина 403 неизвестна.

2. **Новые player sessions 890537 и 890547**
   - Для каждого `id_file` проверены три manifest URL на host-кандидатах userplay, play-revers и reserve-stream.
   - Все три manifest response в каждой сессии вернули HTTP 403.
   - В обоих случаях: `master_present=false`, `captured_resources=0`; по истечении 15 секунд `initial_capture_timeout`, session invalidated, HTTP 503.
   - Это ожидаемый защитный путь при отсутствии успешного HLS manifest, а не самостоятельная первичная ошибка lifecycle.

3. **Счётчики и lifecycle**
   - `mediaResponses=3` соответствует трём обработанным media-like manifest responses; в этих двух сессиях все они были HTTP 403.
   - `requestFailures=3` не означает три CDN 403: Playwright RequestFailed считает и намеренно aborted служебные XHR/fetch POST к исключённым endpoint. CDN status фиксируется отдельно в `network-response`.
   - При replacement сессии 890537 предыдущая страница была закрыта; callback старой сессии получил `TargetClosedException` / `page_unavailable`. Это эффект закрытия заменённой страницы, не `ObjectDisposedException`/TraceIdentifier.
   - В log3 не найдено `ObjectDisposedException` или ошибки `TraceIdentifier`.

### Текущий статус

- ВЫПОЛНЕНО И ПРОВЕРЕНО: разбор двух поздних `initial_capture_timeout` по runtime log и исходному коду.
- ВЫПОЛНЕНО И ПРОВЕРЕНО: подтверждено, что timeout следует за тремя HTTP 403 manifest responses и нулём сохранённых ресурсов.
- ВЫПОЛНЕНО И ПРОВЕРЕНО: lifecycle invalidation после replacement/timeout соответствует наблюдаемому поведению.
- НЕ ПОДТВЕРЖДЕНО: точная внутренняя причина выборочных 403 для сегмента 22 и manifest URL в сессиях 890537/890547.
- НЕ ПОДТВЕРЖДЕНО: почему в последовательности появились разные id_file; лог сам по себе не связывает их с конкретными пользовательскими действиями.
- Код, HLS rewrite, ResourceCache identity и seek formula не менялись.
- Новая сборка/runtime проверка не выполнялись, поскольку код не менялся.

### Следующий шаг

Продолжить сопоставление наблюдаемых 403 с уже сохранёнными результатами CDN исследований и исходными данными запросов, если они присутствуют в репозитории. Не повторять A/B матрицу Origin/Referer. Если подписанные URI и значения заголовков отсутствуют в имеющихся артефактах, оставить причину 403 как неустановленную. Не начинать новый parser/mapping этап без конкретного обоснования.


## Актуальное состояние — 2026-12-18: seek по EXTINF

- В `Controller.cs` вместо `indexSeg * 6 - 10` используется временная карта, построенная из `#EXTINF` при переписывании media playlist.
- Для сегмента вычисляется начало как сумма длительностей предыдущих сегментов; seek отступает назад максимум на 4 секунды (не более длительности текущего сегмента).
- Для приведённого 4-секундного примера seg-22: начало 84s, seek 80s.
- `WaitCacheFile()` использует mapping по resource ID. При отсутствии достоверной временной карты seek пропускается; старая формула по имени сегмента не используется.
- Существующий cooldown сохранён; порог `seek > 90` убран, иначе seek 80s не выполнялся бы.
- Mapping очищается при всех текущих путях очистки player session / ResourceCache; если сегмент приходит без валидного EXTINF, прежняя запись для его resource ID удаляется.
- Ненулевой MEDIA-SEQUENCE у не-VOD playlist и BYTERANGE не поддерживаются для абсолютной временной карты; в этих случаях seek mapping не создаётся.
- Первоначальный CDN 403 предшествует seek и остаётся отдельной неустановленной причиной.

Статус:
- ВЫПОЛНЕНО, НО НЕ ПРОВЕРЕНО: код опубликован в `fix/miragets-diag-lifecycle` (последний кодовый commit `708b701876c1a92adb740c50baaa59c437949f5e`).
- ВЫПОЛНЕНО И ПРОВЕРЕНО: статически сверены разбор EXTINF, накопление длительности, mapping resource ID, очистка state и арифметика примера seg-22.
- НЕ ПРОВЕРЕНО: CI после изменения, сборка и runtime на Lampac/Tizen.

Следующий шаг:
Проверить CI нового HEAD; затем выполнить runtime-проверку с media playlist, содержащим EXTINF, включая cache miss сегмента и логирование рассчитанного seek.


## Актуальное состояние — 2026-12-18: CORS preflight для media-сегментов

- Причина OPTIONS перед каждым `.m4s` установлена: app bundle добавляет нестандартные `Accepts-Controls` и `Authorizations` в XHR через HLS `xhrSetup`; HLS transport `602.3b7abfed.js` лишь применяет эти заголовки.
- В `Controller.cs` добавлен ранний XHR hook в HTML bootstrap iframe. Для URL `*.userplay.live/*.m4s` он пропускает только эти два вызова `setRequestHeader`.
- Origin/Referer сохраняются. Заголовки для playlist, init `.mp4`, DRM и других доменов не фильтруются.
- Основание для узкого исключения: ранее выполненные A/B-тесты проверенных `.m4s` на исследованном CDN показали успешный ответ с Origin+Referer без Accepts-Controls/Authorizations.

Статус:
- ВЫПОЛНЕНО, НО НЕ ПРОВЕРЕНО: hook опубликован в рабочей ветке.
- ВЫПОЛНЕНО И ПРОВЕРЕНО: статически проверено условие фильтрации; Node-проверка подтвердила совпадение только с целевым доменом/расширением.
- НЕ ПРОВЕРЕНО: CI после новых commits и фактический runtime на Lampac/Tizen.
- НЕ УТВЕРЖДАТЬ до runtime: что OPTIONS действительно исчез и GET продолжает возвращать 200.

Git:
- Ветка: `fix/miragets-diag-lifecycle`.
- Кодовые commits: `5dc534732e3e8b68c0cf0d5aaa3b54de615cd06f`, `6259468d9ef0ac988a1879216755a695bd8a0cb4`.
- Документационный commit: `e9fe170625bb437a19ff35c26b1889584ab9aced`.

Следующий шаг:
Проверить CI актуального HEAD, затем проверить в Network для `.m4s`: один GET=200 без OPTIONS; Origin/Referer остались, Accepts-Controls/Authorizations отсутствуют.


## Актуальное состояние — 2026-12-19: User-Agent Playwright синхронизирован с Chromium 159

- В upstream-репозитории `smersh16/lampac`, файл `Shared/Services/HTTP/Http.cs`, обновлены общие константы:
  - `Http.UserAgent`: Chrome/159.0.0.0.
  - `Http.SecChUa`: `"Google Chrome";v="159", "Not/A)Brand";v="8", "Chromium";v="159"`.
- Эти значения используются в `Chromium.baseContextOptions` через `UserAgent` и `defaultUaHeaders`; обновлены обе согласованные строки, а не только User-Agent.
- Основание выбора версии: upstream `Directory.Packages.props` закрепляет `Microsoft.Playwright 1.65.2`; официальный `browsers.json` для Playwright v1.65.2 указывает Chromium `159.0.8154.6`. Это подтверждает соответствие версии Playwright-managed Chromium, но не доказывает версию фактически запущенного бинарника при заданном `chromium.executablePath` или системном fallback.
- Код MirageTs и его CDN header policy не менялись.

Статус:
- ВЫПОЛНЕНО И ПРОВЕРЕНО: изменение опубликовано в `smersh16/lampac:main`, commit `d492d5adfc14773466333ac08c445b81341c1279`; файл повторно прочитан, обе константы имеют версию 159.
- ВЫПОЛНЕНО И ПРОВЕРЕНО: diff содержит только две строки `Http.UserAgent` и `Http.SecChUa`.
- НЕ ПРОВЕРЕНО: сборка/CI (для commit не обнаружены workflow runs или status checks), runtime фактический UA и browser.version на сервере.
- НЕ ПОДТВЕРЖДЕНО: что nginx 403 в `lampac_logs_6.txt` был вызван Chrome 131; синхронизация устраняет известное несоответствие UA, но причинность требует повторного runtime-теста.

Следующий шаг:
После обновления Lampac проверить в runtime для того же сценария `890537`: фактические `User-Agent` и `sec-ch-ua` на manifest GET, а также `browser.Version`/версию исполняемого Chromium; затем сравнить результат manifest GET с прежним nginx 403.


## Корректировка — 2026-12-19: изменение в smersh16/lampac отменено

Предыдущая запись о синхронизации UA с Chromium 159 более не описывает текущее состояние upstream. По прямому указанию пользователя репозиторий `smersh16/lampac` не должен изменяться.

- Коммит `d492d5adfc14773466333ac08c445b81341c1279` был отменён отдельным обратным commit `248284e25b26d1094d1a4939f723e44004ab31c9` (история не переписывалась).
- В `smersh16/lampac:main`, `Shared/Services/HTTP/Http.cs`, восстановлены исходные значения Chrome 131 для `Http.UserAgent` и `Http.SecChUa`.
- Повторное чтение файла подтвердило исходные строки; HEAD `main` проверен: `248284e25b26d1094d1a4939f723e44004ab31c9`.
- Никаких других файлов в `smersh16/lampac` этим revert не менялось.

Текущее решение: `smersh16/lampac` не изменять. Любые дальнейшие изменения UA обсуждать только в разрешённом пользователем репозитории/слое Mirage.


## Актуальный статус расследования Mirage — 2026-12-19 (HAR Kinogo)

### Последний подтверждённый baseline Kinogo

Источник: `smersh16/br/main/mirage/3kinogo-fun_clean.har`, blob SHA `25ade23cb728860255e53a31bb595753b277d598`, 178 entries.

Пять успешных POST `/bnsi/movies/{id}`:
- 890602 — S1E8 LostFilm WEB-DL, HTTP 200.
- 890537 — S1E1 LostFilm WEB-DL, HTTP 200.
- 890547 — S1E2 LostFilm WEB-DL, HTTP 200.
- 890164 — S1E2 HDrezka Studio WEB-DL, HTTP 200.
- 890316 — S1E8 HDrezka Studio WEB-DL, HTTP 200.

Во всех пяти ответах присутствуют одинаковые корневые JSON keys, включая `hlsSource`, `pnr`, `pnk`, `pnw`, `pnc`. Все пять сопоставленных master playlists — HTTP 200. Media playlists HTTP 200 явно установлены для четырёх вариантов (890537, 890547, 890164, 890316); для 890602 отдельный media playlist не подтверждён. Media segments `.m4s`/`.mp4` и фактическое декодирование не подтверждены.

Первый POST содержит form field names `audio` и `subtitle`; в следующих четырёх они отсутствуют. Значения полей/токенов в документации не сохранять.

### Вывод

Kinogo baseline подтверждает успешную обработку разных сочетаний эпизода и озвучки и поддерживает корректность ID mapping из `fileList`. Это не доказывает, что запрос MirageTs через `Route.FetchAsync` эквивалентен браузерному запросу и не объясняет 403.

### Последний неуспешный runtime

Источник: `smersh16/br/main/mirage/lampac_logs-8.txt`, blob SHA `5b67c4baa0e754f2f8f05c2439fac75676003ddd`.

- A/B/C не запускался (`movie_route_test=disabled`).
- Borth присутствует; POST /movies HTTP 200, но JSON не содержит `pnr/pnk/pnw/pnc`.
- AllPlay control WebSocket отсутствует.
- Manifest requests получают HTTP 403.
- POST fetch к aport-as получает HTTP 403 с `X-VD: token_decrypt`; Origin, Referer, Accepts-Controls и Authorizations присутствуют.
- После этого: `initial_capture_timeout`, endpoint 503.
- Точная причина `token_decrypt` и manifest 403 не установлена. POST body log8 обозначен `non_json_body`, схема не известна.

### Текущие статусы задач

- ВЫПОЛНЕНО И ПРОВЕРЕНО: HAR Kinogo разобран; fileList найден; пять ID сопоставлены с эпизодом/озвучкой; ответы POST и master playlists проверены.
- ВЫПОЛНЕНО И ПРОВЕРЕНО: log8 разобран; подтверждено, что это обычный FetchAsync путь, а не A/B/C.
- ВЫПОЛНЕНО И ПРОВЕРЕНО: A/B/C код ранее реализован; CI #302 для code commit `48759e7923f89acbfcd0f70bc449b19f742d5266` прошёл Build every module.
- НЕ ВЫПОЛНЕНО: runtime A/B/C.
- НЕ УСТАНОВЛЕНО: точная причина `X-VD: token_decrypt` и CDN manifest 403.
- НЕ ПОДТВЕРЖДЕНО: успешная загрузка media segments/воспроизведение всех пяти вариантов из HAR.
- Код MirageTs в рамках анализа HAR не менялся.

### Следующий обоснованный шаг

Провести A/B/C при `debug=true` на одном и том же target `id_file` и `token_movie`:
- A — source ID + browser Continue.
- B — target ID + browser Continue URL rewrite.
- C — target ID + FetchAsync.
Убедиться по логам, что test_mode действительно A/B/C. Сопоставить безопасно только имена form fields, Borth presence/length, response JSON keys и presence flags `pnr/pnk/pnw/pnc`, control WebSocket и manifest status. Не логировать значения токенов, Borth, cookies, подписанных URL и заголовков.

B/C — наиболее полезное сравнение для оценки различия способов отправки при одном target ID. При интерпретации учитывать, что HAR показал изменение состава POST body: `audio`/`subtitle` были только в первом запросе.

### Дополнительная проверка исходников

В рабочей ветке `fix/miragets-diag-lifecycle` на момент чтения:
- `mods/MirageTs/Controller.cs` blob SHA: `a57568e4202584428c793ea342c16442ffefdb00`.
- В commit `bb68a7edf7309c653b548220c8853b69c897479e` изменены referer, route host condition и стартовый URL с `kinogo-go.tv` на `kinogo-fun.tv`.
- Commit `9bedc20e0b35f0dbd97dc6c3b135368827bde6c2` добавляет CI build на push в любую ветку.
- Точный текущий branch HEAD отдельно не установлен в этом сеансе.
- Upstream `smersh16/lampac` не менялся.

## 2026-12-19 — Вариант B назначен штатным транспортом MirageTs

### Изменение

- В `mods/MirageTs/Controller.cs` обычный режим (`movie_route_test` не задан) теперь переписывает завершающий ID `/movies/{id}` на `id_file` и передаёт запрос через `route.ContinueAsync(new RouteContinueOptions { Url = newUrl })`.
- Диагностический вариант B использует тот же путь.
- Вариант A оставлен без переписывания ID (`ContinueAsync()`).
- Вариант C оставлен как прежний `Route.FetchAsync` с `FulfillAsync`.
- Выбор A/B/C по-прежнему требует `debug=true`; без `movie_route_test` теперь применяется B.
- POST body и исходные browser headers не модифицируются этим новым штатным путём. Другие заголовки, UA, Borth, CDN и playback logic не менялись.

### Проверка

- GitHub branch: `fix/miragets-diag-lifecycle`.
- Commit: `b9af94f79ed54cd17ddac013ba59a4ff3498b991`.
- `mods/MirageTs/Controller.cs` blob SHA: `6704b48dd20798fb41422bdee5379546ffdb65c6`.
- Повторное чтение файла подтвердило, что `normal` и `B` вызывают browser Continue с переписанным URL, `A` — Continue без rewrite, `C` — FetchAsync.
- Runtime на целевом сервере ещё не выполнялся. Причина прежних 403 не установлена.
- CI для нового commit на момент записи не проверен.

### Статус

- ВЫПОЛНЕНО И ПРОВЕРЕНО: изменение опубликовано в целевой ветке и повторно прочитано из GitHub.
- ВЫПОЛНЕНО, НО НЕ ПРОВЕРЕНО: сборка нового commit (ожидается CI).
- ЗАПЛАНИРОВАНО: runtime-проверка нового штатного B на сервере.

### Следующий шаг

Обновить модуль с этой ветки, перезапустить Lampac и выполнить обычный запрос MirageTs (без `movie_route_test`). В логах проверить `test_mode=normal; transport=browser_continue`, `rewrite_applied` и `target_path_id`; затем сопоставить `/movies` response keys, AllPlay control WebSocket и manifest status. Не публиковать секретные значения из логов.

## 2026-12-19 — Runtime-анализ lampac_logs-9: штатный вариант B

Источник: `smersh16/br/mirage/lampac_logs-9.txt`, blob SHA `271e9614afc4d1c2433a7364c5e1bf0f9e85e63d`.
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


## 2026-12-19 — Безопасная диагностика полей metadata API

- Исходный HEAD перед изменением: `d8188463778dac395a19e24378bad006268adc29`; ветка `fix/miragets-diag-lifecycle`.
- Повторная проверка HAR `smersh16/br/mirage/3kinogo-fun_clean.har` (blob `25ade23cb728860255e53a31bb595753b277d598`, 178 entries) подтвердила успешный исходный Kinogo HTML `GET /11364-ripli.html` и iframe Aport с `token` и `token_movie`. В этом HAR нет запросов к настроенному Mirage `init.apihost` и нет ответа его search API; поэтому структура `result.data` из HAR не восстанавливается.
- В `Controller.cs` цепочка подтверждена: `search()` возвращает объект API `data`; `Index()` извлекает из него `token_movie`, затем вызывает `iframe(token_movie)`. Исходная HTML-страница фильма Kinogo текущим кодом не загружается.
- Добавлен `SafeDataFieldSummary(JToken)`: диагностирует только имена верхнеуровневых полей и типы значений, а для имён, похожих на URL/link/iframe/slug/page/href/source, — только состояние/классификацию значения. Сами значения metadata, URL, токены и query не выводятся.
- Диагностика добавлена в событие `index` после получения `result.data`; доступна при Mirage debug.
- Кодовый commit: `e48d698adc6fe49f3a85c273a33c52735b4a4fcc`; Controller blob SHA: `00dbba6273f5c8eee4066490767db4cbf2d47edb`.
- Повторное чтение GitHub подтвердило helper и вызов в `Index()`. GitHub Actions run `50504637240` обнаружен в состоянии queued; сборка ещё не подтверждена.

Статус:
- ВЫПОЛНЕНО И ПРОВЕРЕНО: анализ актуального HEAD, исходника, HAR и цепочки search → result.data → token_movie → iframe.
- ВЫПОЛНЕНО, НО НЕ ПРОВЕРЕНО: безопасная диагностика metadata добавлена и опубликована; ожидается CI.
- НЕ УСТАНОВЛЕНО: содержит ли реальный API `result.data` canonical Kinogo URL/slug или иные данные для получения исходной страницы.

Следующий шаг: дождаться CI для `e48d698`; после success развернуть этот commit, выполнить один запрос Mirage с debug и прислать свежий log. По `data_fields` и `url_field_candidates` установить, есть ли исходный URL; не публиковать metadata values или токены.
