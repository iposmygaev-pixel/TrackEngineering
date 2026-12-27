# TrackEngineering

Настольный редактор гусеничной ходовой части на C# и Avalonia UI. Текущая версия предназначена для компоновки и предварительных расчётов. Перед использованием в конструкторской документации нужна независимая валидация.

![Главное окно с демонстрационной компоновкой](docs/Validation/Home.png)

Откройте **Файл → Демопроект**. Щёлкните по оранжевой оси на схеме или выберите **Подвеска → Балансир 02** в дереве. Справа доступны угол, длина и пределы хода. [Вид с выбранным балансиром](docs/Validation/Arm.png) · [Поверка в тёмной теме](docs/Validation/Dark.png)

## Этап 2 — натяжители, балансиры и зазоры

Для [примера с дуговым натяжителем](samples/Rotary.trackproj) откройте **Гусеница → Натяжитель → Показать θ**. В [предпросмотре](docs/Validation/Rotary.png) видно, как меняется обвод до применения хода. Для ленты 3600 мм расчёт даёт угол около −85,80448°. Режимы перетаскивания катка выбираются в свойствах балансира. За оранжевое кольцо можно переместить одну ось.

Откройте [пример с линейным натяжителем](samples/Tensioner.trackproj). На вкладке **Гусеница → Натяжитель** нажмите **Показать s**, проверьте длину и нажмите **Применить ход**. Подбор решает задачу длины нерастяжимого корда без расчёта сил. В таблице **Зазоры** нажмите на пару для показа положения минимального зазора за ход двух балансиров.

[Предпросмотр хода](docs/Validation/Guide.png) · [Зазоры](docs/Validation/Clearances.png) · [Контакты с лентой](docs/Validation/Contacts.png) · [Участки обвода](docs/Validation/Wrap.png)

## Этап 1 — редактор компоновки

На вкладке **Чертёж** создайте контур корпуса, задайте размеры и локальное начало XY. В дереве модели откройте **Техническое задание** для ввода требований. Поддерживаются варианты загрузки, независимые борта, история и сохранение в .trackproj. После аварийного завершения проверьте меню **Сеанс → Восстановление**.

[Окно ТЗ](docs/Validation/Brief.png) · [Пример измерений](docs/Validation/Drawing.png) · [Инструкции](docs/UserGuide/README.md)

## Запуск в IDE

Для Visual Studio 2026 и Rider установите [SDK .NET 10](https://dotnet.microsoft.com/download/dotnet/10.0) под архитектуру компьютера. Для Mac с Apple Silicon выберите Arm64, для Intel и Windows 11 x64 выберите x64. Откройте **TrackEngineering.sln** и дождитесь восстановления пакетов.

| IDE | Как запустить |
|---|---|
| Rider на macOS и Windows | Выберите профиль в списке Run/Debug и нажмите Run или Debug. Если профили отсутствуют, откройте контекстное меню файла Properties/launchSettings.json в проекте App и выберите Generate Configurations. |
| Visual Studio 2026 или [2022](#visual-studio-2022) на Windows | Назначьте TrackEngineering.App запускаемым проектом через Set as Startup Project. Выберите профиль рядом с зелёной стрелкой и нажмите F5. |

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

## Visual Studio 2022

В Visual Studio 2022 версии 17.8 и новее с рабочей нагрузкой «Разработка классических приложений .NET» установите [SDK .NET 8](https://dotnet.microsoft.com/download/dotnet/8.0). Для последней линии SDK 8.0.4xx используйте VS 17.11+ или обновите VS 2022 до последней версии. При работе через MSBuild 17 все проекты автоматически собираются для net8.0. При отсутствии среды выполнения 8 допустим запуск на следующей доступной основной версии. Visual Studio 2026 и CLI с SDK 10 используют net10.0. Оба профиля общие.


Если Visual Studio сообщает об отсутствии SDK 10.0.100, обновите ветку main и заново откройте решение. Файл global.json с этой привязкой удалён. В каталоге решения выполните следующие команды для диагностики.

```sh
dotnet --list-sdks
dotnet --version
dotnet msbuild src/TrackEngineering.App/TrackEngineering.App.csproj -getProperty:TargetFramework
```

Команда msbuild выше показывает целевую платформу CLI. При наличии нескольких SDK версия CLI может отличаться от версии MSBuild внутри Visual Studio. Для VS 2022 ожидается net8.0. Проверьте, что SDK установлен вместе со средой выполнения и рабочей нагрузкой для .NET. Если ошибка о global.json остаётся, проверьте указанный в ней путь, включая родительские каталоги решения.
