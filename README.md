# TrackEngineering

Настольный редактор гусеничной ходовой части на C# и Avalonia UI. Текущая версия предназначена для компоновки и предварительных расчётов. Перед использованием в конструкторской документации нужна независимая валидация.

## Запуск в IDE

Установите [SDK .NET 10](https://dotnet.microsoft.com/download/dotnet/10.0) под архитектуру компьютера. Для Mac с Apple Silicon выберите Arm64, для Intel и Windows 11 x64 выберите x64. Откройте **TrackEngineering.sln** и дождитесь восстановления пакетов.

| IDE | Как запустить |
|---|---|
| Rider на macOS и Windows | Выберите профиль в списке Run/Debug и нажмите Run или Debug. Если профили отсутствуют, откройте контекстное меню файла Properties/launchSettings.json в проекте App и выберите Generate Configurations. |
| Visual Studio 2026 на Windows | Назначьте TrackEngineering.App запускаемым проектом через Set as Startup Project. Выберите профиль рядом с зелёной стрелкой и нажмите F5. |

Обе IDE читают общий файл [launchSettings.json](src/TrackEngineering.App/Properties/launchSettings.json). Профили работают в Debug и Release.

| Профиль | Содержимое при запуске |
|---|---|
| **TrackEngineering.Editor** | Новый проект без колёс. Начальный корпус и массы — редактируемые допущения. |
| **TrackEngineering.Demo** | Демопроект с четырьмя опорными катками на борт. Для расчёта выберите «Поверка → Рассчитать». |

На macOS используйте Rider. [Visual Studio for Mac снята с поддержки](https://learn.microsoft.com/visualstudio/mac/what-happened-to-vs-for-mac) и не поддерживает .NET 10.

## Запуск через терминал

Из корня репозитория выполните сборку и выберите одну из двух команд запуска.

```sh
dotnet restore
dotnet build
dotnet test --no-build
dotnet run --project src/TrackEngineering.App --launch-profile TrackEngineering.Editor
dotnet run --project src/TrackEngineering.App --launch-profile TrackEngineering.Demo
```

[Руководство](docs/UserGuide/README.md) · [Модели](docs/Mathematics.md) · [Проверки](docs/Validation.md) · [Границы версии](ROADMAP.md) · [Проверка литературы](docs/Literature/README.md)

![Поверка демопроекта](docs/Validation/Check.png)

## Автономные сборки

```sh
dotnet publish src/TrackEngineering.App -r win-x64 --self-contained true -c Release
dotnet publish src/TrackEngineering.App -r osx-arm64 --self-contained true -c Release
dotnet publish src/TrackEngineering.App -r osx-x64 --self-contained true -c Release
```

Результат находится в каталоге publish соответствующей платформы. На macOS это исполняемый файл без упаковки в .app и нотариального заверения. Для запуска из IDE публикация не требуется.
