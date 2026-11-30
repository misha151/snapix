# Snapix

**Как установить и пользоваться — [УСТАНОВКА.md](УСТАНОВКА.md).**

Лёгкий скриншотер для Windows с кнопкой «отправить в Claude». C# / .NET 10, WinForms, без сторонних библиотек.
В фоне ≈ 12 МБ собственной памяти, 0% ЦП.

## Клавиши

| Где | Клавиша | Что делает |
|---|---|---|
| везде | `PrtSc` | снимок области |
| везде | `Win+Shift+S` | тоже снимок области (галка в настройках) |
| везде | `Ctrl+PrtSc` | снимок для Claude: выделил → пометки → Enter (или кнопка «В Claude») → подпись → Enter |
| оверлей | мышь | выделить область; клик без движения — окно целиком (или монитор) |
| оверлей | `P` `A` `R` `M` `T` `B` `N` | карандаш, стрелка, рамка, маркер, текст, размытие, номер |
| оверлей | цвет или толщина без инструмента | сразу включает последний инструмент (сначала карандаш) |
| оверлей | `1`–`6`, `W` | цвет, толщина |
| оверлей | `Ctrl+Z` / `Ctrl+Y` | отменить / повторить |
| оверлей | `Ctrl+C` `Ctrl+S` `Ctrl+P` `Ctrl+Enter` | копировать, сохранить, закрепить, в Claude |
| оверлей | `Enter`, двойной клик | действие по умолчанию (в настройках) |
| оверлей | стрелки (+Shift) | сдвинуть выделение на 1 (10) px |
| оверлей | `Ctrl+A` | весь монитор |
| оверлей | ПКМ / `Esc` | снять инструмент → сбросить выделение → выйти |
| закреплённый | колесо / Ctrl+колесо | масштаб / прозрачность; двойной клик или Esc — закрыть |

Если клавиша занята другой программой (например, у Rewind на `PrtSc` висит скриншот) — Snapix покажет
уведомление и сам заберёт клавишу, как только её освободят.

## Claude

Скрины кнопкой «В Claude» ложатся в `%LOCALAPPDATA%\Snapix\inbox\` (`<id>.png` + `<id>.json`, последние 50,
длинная сторона ≤ 1568 px). Обычные снимки туда не попадают.

- **Слушать:** в сессии Claude Code сказать «слушай Snapix» — Claude запустит
  `node bridge/snapix-listen.mjs`, новые скрины будут приходить сами. Значок в трее получает зелёную точку.
- **Разово:** «глянь последний скрин» — `node bridge/snapix-listen.mjs --last 1`.
- **Ответ в Snapix:** `node bridge/snapix-reply.mjs <id|last> "текст" --status working|done|question`.

## Сборка

```powershell
dotnet publish src\Snapix\Snapix.csproj -c Release -o dist   # dist\Snapix.exe
```

Значок exe рисуется кодом: `Snapix.exe --export-icon src\Snapix\snapix.ico`.

## Что меняет в Windows

Только HKCU: `Control Panel\Keyboard\PrintScreenKeyForSnippingEnabled` (PrtSc не открывает «Ножницы»,
выключается галкой в настройках) и `Run\Snapix` (автозапуск, если включён). Настройки —
`%APPDATA%\Snapix\settings.json`.

## Устройство

```
src/Snapix/
  App/       TrayApp (трей, клавиши, запуск снимка), HotkeyService, Settings, SystemTweaks
  Capture/   ScreenGrabber (кадр всех мониторов), WindowFinder (окна для прилипания, активное окно)
  Overlay/   OverlayForm (выделение, пометки), Toolbar, Magnifier, ToolIcons
  Editing/   IShape + Shapes/*, ToolRegistry, ShapeHistory
  Actions/   IShotAction: Copy, Save, Pin, Claude
  Claude/    ClaudeInbox (очередь, ответы), CaptionForm (подпись)
  Pin/       PinForm
  UI/        Theme, Toast, SettingsForm, HotkeyBox, DarkMenuRenderer, AppIcon
bridge/      snapix-listen.mjs, snapix-reply.mjs (Node, без зависимостей)
```

Новый инструмент — класс `IShape` + строка в `ToolRegistry`. Новое действие — класс `IShotAction` + строка в `TrayApp`.

## Удаление и возврат «Ножниц»

**Проще всего:** правый клик по значку в трее → «Удалить Snapix…». Вернёт «Ножницы», уберёт автозапуск, удалит программу,
настройки и очередь (исходники — только по отдельному «Да»).

Пока Snapix запущен, он забирает `PrtSc`, `Ctrl+PrtSc` и `Win+Shift+S`. При выходе (трей → «Выход») `PrtSc` и
`Win+Shift+S` сразу снова открывают «Ножницы». Галки в настройках возвращают их и без выхода.

Удалить совсем (PowerShell):

```powershell
Stop-Process -Name Snapix -ErrorAction SilentlyContinue
Set-ItemProperty "HKCU:\Control Panel\Keyboard" PrintScreenKeyForSnippingEnabled 1 -Type DWord   # PrtSc → «Ножницы»
Remove-ItemProperty "HKCU:\Software\Microsoft\Windows\CurrentVersion\Run" Snapix -ErrorAction SilentlyContinue
Remove-Item -Recurse -Force "$env:APPDATA\Snapix", "$env:LOCALAPPDATA\Snapix", "<папка с Snapix>"
```

Сохранённые скрины в выбранной вами папке не трогаются. .NET SDK, если больше не нужен:
`winget uninstall Microsoft.DotNet.SDK.10`.
