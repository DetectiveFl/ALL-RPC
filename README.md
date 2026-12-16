# ALL-RPC (RPC-ALL)

Windows-приложение на WPF, которое отслеживает активное окно и обновляет Discord Rich Presence. Показывает название программы, заголовок окна и изображение, когда оно доступно. При закрытии окна продолжает работать в системном трее.

## Сборка

Установите .NET 10 SDK для Windows. В корне репозитория выполните:

```powershell
dotnet build RPC-ALL.csproj -c Release
dotnet run --project RPC-ALL.csproj
```

Для публикации автономного EXE под Windows x64:

```powershell
dotnet publish RPC-ALL.csproj -c Release -r win-x64 --self-contained true -p:PublishSingleFile=true -p:IncludeNativeLibrariesForSelfExtract=true -p:IncludeAllContentForSelfExtract=true
```

Результат находится в `bin/Release/net10.0-windows/win-x64/publish/`.

## Использование

1. Запустите настольный Discord и включите отображение активности.
2. Создайте приложение в [Discord Developer Portal](https://discord.com/developers/applications).
3. В настройках RPC-ALL укажите Application ID.
4. Переключитесь на нужное окно. Кнопка × скрывает приложение в трей. Для выхода используйте меню иконки в трее.

Для YouTube используется превью по адресу видео, если браузер предоставляет адрес через Windows UI Automation. Для сайтов и известных программ используются иконки доменов через Google S2 Favicon. Домен передаётся Google, а URL изображения — Discord. В настройках можно отключить изображения и заголовки окон, а также указать резервный ключ изображения Discord или публичный HTTPS URL.
