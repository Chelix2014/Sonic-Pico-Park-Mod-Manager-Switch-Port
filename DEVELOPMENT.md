# Build / Сборка

The project targets .NET 9. Use the .NET SDK and run the following command from the repository root.

Проект рассчитан на .NET 9. Установите .NET SDK и выполните команду из корня репозитория.

```sh
dotnet publish src/SppModManager.csproj -c Release -r win-x64 --self-contained true -p:PublishSingleFile=true -p:IncludeNativeLibrariesForSelfExtract=true -p:DebugType=None -o publish
```

**Windows x64** · `publish/SppModManager.exe`

The first build downloads packages from NuGet. The standalone executable includes the .NET runtime.

При первой сборке пакеты загружаются из NuGet. Среда выполнения .NET входит в автономный EXE.

## Windows update packages

Set `Version` in `src/SppModManager.csproj` to a higher numeric version before publishing. From the repository root run

```sh
dotnet publish src/SppModManager.csproj -c Release -r win-x64 --self-contained true -p:PublishSingleFile=true -p:IncludeNativeLibrariesForSelfExtract=true -p:DebugType=None -p:CreateUpdatePackage=true -o publish
```

Create a stable GitHub release tagged `v<Version>` and mark it as latest. Attach the generated `Sonic-Pico-Park-Mod-Manager-v<Version>-win-x64.zip` and `SHA256SUMS.txt`. The update client checks the GitHub asset digest. The ZIP must contain only `SppModManager.exe` at its root. Keep the executable name and the startup acknowledgement in future builds so the previous installer can detect a successful restart.

## Обновление менеджера

Перед сборкой увеличьте `Version` в проекте и выполните команду выше. Создайте стабильный релиз с тегом `v<Version>`, отметьте его как Latest и приложите созданные ZIP и SHA256SUMS.txt. Версии тега, имени архива и EXE должны совпадать. Не меняйте имя EXE и подтверждение успешного запуска для установщика.

Менеджер проверяет публичные GitHub Releases автоматически при запуске. Если репозиторий закрыт или сеть недоступна, проверка завершается без уведомлений.
