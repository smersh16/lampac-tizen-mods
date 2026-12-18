# PROJECT_STATUS

Дата обновления: 2026-12-18

## Проект

- Основной репозиторий: https://github.com/smersh16/lampac-tizen-mods
- Рабочая ветка: `fix/miragets-resource-mapping`
- Последний кодовый commit: `77c587085f542d545e278d605d78cdec2d340d80` (добавлена трассировка middleware; CI #162 выполняется, результат компиляции пока не подтверждён).
- Исследовательский репозиторий: https://github.com/smersh16/br
- Исследовательская ветка: `main`
- Подтверждённый HEAD исследовательского репозитория: `b22ceb53a8553feb71b0dc04079e6eaeeddc4452`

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

- ВЫПОЛНЕНО И ПРОВЕРЕНО: исправление динамической компиляции ResourceCache.
- ВЫПОЛНЕНО И ПРОВЕРЕНО: сквозная диагностика; CI #150 success на HEAD `bfa4afc`.
- ВЫПОЛНЕНО И ПРОВЕРЕНО: статическая сверка базового контракта Lampac `BaseOnlineController` / `ContentTpl`, `EpisodeTpl` и клиентского обработчика `method=call`.
- В ПРОЦЕССЕ: сквозная локализация запроса до MVC. В ModInit.cs добавлена диагностическая подписка на оба прохода EventListener.Middleware и финальный HTTP status/content type; кодовый commit 77c5870, CI #162 ещё выполняется.
- В ПРОЦЕССЕ: end-to-end проверка контракта Lampac → MirageTs → AllPlay → локальные HLS routes → Lampa/Tizen.
- НЕ ВЫПОЛНЕНО: успешное воспроизведение на целевом Tizen.
- НЕ ПОДТВЕРЖДЕНО: точная причина сообщения «Видео не найдено или повреждено».

## Следующий шаг

1. Дождаться CI #162 для commit 77c5870; при успехе развернуть сборку на Lampac.
2. При debug: true воспроизвести один выбор серии и сопоставить [pipeline] stage=first-module, stage=second-module, response и video-request. Логирование выводит только query key names, признаки состояния RequestInfo и итоговый статус/Content-Type; значения токенов не выводятся.
3. Интерпретация: нет first-module — запрос не дошёл до первого module hook (возможен Staticache cache hit либо запрос не отправлен/перехвачен раньше); есть только first-module — остановка между первым и вторым hook (WAF/Authorization/Accsdb/ранний OverrideResponse); есть оба hook, но нет video-request — поздний OverrideResponse/RateLimiter/маршрутизация. HTTP 429 после первого, но до второго укажет на WAF, после второго — на более поздний RateLimiter.
4. Не менять HLS/Playwright/cache logic до установления, что Video() реально вызывается.
