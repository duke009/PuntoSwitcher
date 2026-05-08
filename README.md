# PuntoSwitcher

**[English](#english) | [Русский](#русский)**

---

## English

### About

PuntoSwitcher is a free, open-source keyboard layout switcher for Windows. It replicates the core functionality of [Yandex Punto Switcher](https://yandex.ru/soft/punto/) — a popular proprietary tool that automatically corrects text typed in the wrong keyboard layout.

Yandex discontinued active development of the original Punto Switcher. This project provides a lightweight, transparent, and open-source alternative with no telemetry, ads, or unnecessary features.

### How It Works

PuntoSwitcher remaps the **Caps Lock** key to act as a layout switch and text converter:

- **Selected text** — converts the selection to the other layout (e.g. "ghbdtn" → "привет")
- **No selection, cursor after text** — converts the last typed word
- **Cursor at whitespace or line start** — simply toggles the keyboard layout

The original Caps Lock behavior is fully suppressed.

### Features

- Automatic text conversion between any two keyboard layouts installed on the system
- Caps Lock key repurposed as the conversion trigger
- System tray icon displaying the current keyboard layout flag
- 30 built-in country flag icons (US, RU, UA, DE, FR, GB, JP, KR, CN, and more)
- Auto-generated text icons for layouts without a built-in flag
- Settings dialog to choose two active layouts
- Start with Windows option (auto-start via registry)
- Clipboard-safe: saves and restores clipboard contents during conversion
- Single-instance protection
- High-DPI aware
- No external dependencies — single self-contained executable

### Supported Layouts

Any keyboard layout installed on your Windows system. Default configuration: English (en-US) and Russian (ru-RU).

### System Requirements

- Windows 7 or later (x64)
- .NET 8.0 (included in the self-contained build)

### Building from Source

```bash
dotnet restore
dotnet build --configuration Release
```

To publish a self-contained single-file executable:

```bash
dotnet publish --configuration Release
```

### Configuration

Settings are stored in `config.json` next to the executable:

| Setting   | Description                        | Default |
|-----------|------------------------------------|---------|
| Layout1   | First keyboard layout              | en-US   |
| Layout2   | Second keyboard layout             | ru-RU   |
| AutoStart | Start with Windows                 | false   |

### License

This is an open-source project. See the repository for license details.

---

## Русский

### О проекте

PuntoSwitcher — бесплатный переключатель раскладки клавиатуры для Windows с открытым исходным кодом. Проект воспроизводит базовую функциональность [Yandex Punto Switcher](https://yandex.ru/soft/punto/) — популярной проприетарной утилиты, которая автоматически исправляет текст, набранный в неправильной раскладке.

Яндекс прекратил активную разработку оригинального Punto Switcher. Данный проект представляет собой лёгкую, прозрачную альтернативу с открытым исходным кодом — без телеметрии, рекламы и лишних функций.

### Как это работает

PuntoSwitcher переназначает клавишу **Caps Lock** для переключения раскладки и конвертации текста:

- **Выделенный текст** — конвертирует выделение в другую раскладку (например, "ghbdtn" → "привет")
- **Нет выделения, курсор после текста** — конвертирует последнее набранное слово
- **Курсор на пробеле или в начале строки** — просто переключает раскладку

Стандартное поведение Caps Lock полностью подавляется.

### Возможности

- Автоматическая конвертация текста между любыми двумя раскладками, установленными в системе
- Клавиша Caps Lock используется как триггер конвертации
- Иконка в системном трее с флагом текущей раскладки
- 30 встроенных флагов стран (US, RU, UA, DE, FR, GB, JP, KR, CN и другие)
- Автоматически генерируемые текстовые иконки для раскладок без встроенного флага
- Диалог настроек для выбора двух активных раскладок
- Автозапуск вместе с Windows (через реестр)
- Безопасная работа с буфером обмена: содержимое сохраняется и восстанавливается при конвертации
- Защита от повторного запуска
- Поддержка High-DPI
- Без внешних зависимостей — один самодостаточный исполняемый файл

### Поддерживаемые раскладки

Любая раскладка клавиатуры, установленная в вашей системе Windows. Конфигурация по умолчанию: английская (en-US) и русская (ru-RU).

### Системные требования

- Windows 7 или новее (x64)
- .NET 8.0 (включён в самодостаточную сборку)

### Сборка из исходного кода

```bash
dotnet restore
dotnet build --configuration Release
```

Для публикации самодостаточного однофайлового исполняемого файла:

```bash
dotnet publish --configuration Release
```

### Конфигурация

Настройки хранятся в файле `config.json` рядом с исполняемым файлом:

| Параметр  | Описание                           | По умолчанию |
|-----------|------------------------------------|--------------|
| Layout1   | Первая раскладка клавиатуры        | en-US        |
| Layout2   | Вторая раскладка клавиатуры        | ru-RU        |
| AutoStart | Запуск вместе с Windows            | false        |

### Лицензия

Проект с открытым исходным кодом. Подробности о лицензии смотрите в репозитории.
