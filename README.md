# TrackEngineering

Настольный редактор симметричной гусеничной ходовой части. Исследовательская версия. Для выпуска конструкторской документации требуется независимая валидация.

Установите .NET 10 SDK и выполните в каталоге решения

```sh
dotnet restore
dotnet build
dotnet test
dotnet run --project src/TrackEngineering.App
```

[Руководство](docs/UserGuide/README.md) · [Модели](docs/Mathematics.md) · [Проверки](docs/Validation.md) · [Границы версии](ROADMAP.md)

## Сборка для Windows 11 x64

Распакуйте готовый ZIP полностью и запустите TrackEngineering.App.exe. Для автономной сборки SDK на целевой машине не требуется. Пакет без цифровой подписи. Для самостоятельной публикации выполните

```sh
dotnet publish src/TrackEngineering.App -r win-x64 --self-contained true -c Release
```

[Редактируемый пример](samples/Demo.trackproj) · [Интерфейс](docs/Validation/Check.png) · [Проверка литературы](docs/Literature/README.md)
