# KinogoFix

Копия модуля `Modules/OnlineRUS/Kinogo` из lampac-nextgen (коммит 6cc9a31). Изменены адрес сайта по умолчанию разбор результатов поиска и поиск `iframe` на странице фильма, добавлен плеер Venom (`Venom.cs`, разбор по образцу модуля Collaps).

Имя модуля и раздел `init.conf` прежние (`Kinogo`): встроенный модуль нужно отключить, добавив `"Kinogo"` в `BaseModule.SkipModules`. Нужен Playwright.

Адрес сайта по умолчанию: `https://kinogo-fun.tv` (в оригинале `https://kinogo.luxury`).

Качество в плеере Venom: всем устройствам `dash` VP9 до 1080p (на Tizen пробный вариант, не проверен).
