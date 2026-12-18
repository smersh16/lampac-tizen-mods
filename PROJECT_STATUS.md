# PROJECT_STATUS

Дата обновления: 2026-12-18

## Проект

- Основной репозиторий: https://github.com/smersh16/lampac-tizen-mods
- Рабочая ветка: `fix/miragets-resource-mapping`
- Текущий HEAD: `bfa4afcc91da0eb8a0b6d3c7099225262bf3473c`
- Исследовательский репозиторий: https://github.com/smersh16/br
- Исследовательская ветка: `main`
- Подтверждённый HEAD исследовательского репозитория: `b22ceb53a8553feb71b0dc04079e6eaeeddc4452`

## Подтверждённое состояние

- Исправлено подключение `ResourceCache.cs` в `manifest.json`; пользователь подтвердил исчезновение ошибки компиляции.
- Сквозная диагностическая трассировка добавлена в `mods/MirageTs/Controller.cs`; документация диагностики находится в `mods/MirageTs/README.md`.
- Commit `bfa4afcc91da0eb8a0b6d3c7099225262bf3473c` содержит финальную на данный момент версию диагностики и сохранение исходной семантики обработки ошибок в `Index`.
- GitHub Actions #150 для указанного HEAD завершился `success`. Job `compile`: `Check JSON` и `Build every module` завершились успешно; в build log — 0 ошибок компиляции. Есть предупреждения NU1608 о несовпадении версий Microsoft.CodeAnalysis и предупреждение о Node.js 20 в GitHub Actions.
- В workflow модуль собирается вместе с checkout `lampac-nextgen/lampac`; успешная сборка подтверждает компиляционную совместимость с выбранной workflow версией Lampac, но не runtime playback.
- Пользователь ранее сообщил, что на Tizen видео не воспроизводится. Точная runtime причина пока не установлена.
- В последнем переданном фрагменте логов были успешны search и iframe, но отсутствовали события входа в `Video`; этот фрагмент сам по себе не доказывает, что запрос воспроизведения был отправлен клиентом.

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
- ВЫПОЛНЕНО И ПРОВЕРЕНО: статическая сверка базового контракта Lampac `BaseOnlineController` / `ContentTpl` и шаблонов в исходниках Lampac.
- В ПРОЦЕССЕ: end-to-end проверка контракта Lampac → MirageTs → AllPlay → локальные HLS routes → Lampa/Tizen.
- НЕ ВЫПОЛНЕНО: успешное воспроизведение на целевом Tizen.
- НЕ ПОДТВЕРЖДЕНО: точная причина сообщения «Видео не найдено или повреждено».

## Следующий шаг

1. Установить сборку MirageTs с HEAD `bfa4afc` и включить `debug: true`.
2. Выполнить один тест: открыть проблемный сериал, выбрать сезон/эпизод и запустить воспроизведение.
3. Передать полный блок `[Mirage]` от `index-request` до последнего события; не присылать токены, cookie, signed URL и другие секретные значения.
4. Сопоставить последовательность `episode-list` → `content-tpl` → `video-request` → Playwright/AllPlay → `local-trans`/`local-ts` → `cache-wait`.
5. Менять механизм получения ресурсов только после локализации отказа по фактическим логам.
