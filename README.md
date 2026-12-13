# PinShelf

[![Создано с помощью ИИ / Built with AI](https://img.shields.io/badge/Built_with_AI-OpenAI_Codex-7048B8)](#ai)
![Windows x64](https://img.shields.io/badge/Windows-x64-0078D4)
![C# и .NET 9](https://img.shields.io/badge/C%23-.NET_9-512BD4)
![Интерфейс / Interface RU и EN](https://img.shields.io/badge/UI-RU_%2F_EN-087F5B)
[![Релизы / Releases](https://img.shields.io/github/v/release/SlothDpal/PinShelf?label=Release)](https://github.com/SlothDpal/PinShelf/releases)

**[Русский](#ru) · [English](#en)**

<a id="ai"></a>

Проект разработан с помощью ИИ (OpenAI Codex).<br>
This project was built with AI assistance from OpenAI Codex.

<a id="ru"></a>

## Русский

PinShelf скачивает изображения с главной страницы Pinterest (`https://ru.pinterest.com/`) и из поиска, отдельные пины и рекомендации к ним. Для одной картинки можно вставить прямую ссылку с `i.pinimg.com`. Короткие ссылки `pin.it` тоже поддерживаются. Для незнакомых региональных адресов вида `pinterest.xx`, `pinterest.co.xx` и `pinterest.com.xx` PinShelf открывает тот же путь и параметры на `www.pinterest.com`.

### Быстрый старт

1. Установите [.NET Desktop Runtime 9 для Windows x64](https://dotnet.microsoft.com/ru-ru/download/dotnet/9.0). Скачайте `PinShelf.exe` со [страницы релизов](https://github.com/SlothDpal/PinShelf/releases) и запустите его.
2. Нажмите **Выбрать…** и укажите папку. Сделайте это до вставки ссылки, поскольку PinShelf восстановит настройки папки, включая предыдущую ссылку.
3. Чтобы использовать Firefox без установки, выберите **Браузер → Скачать Firefox без установки…**. PinShelf проверит подпись Mozilla и распакует браузер в `%LOCALAPPDATA%\PinShelf\FirefoxBin`. В списке он появится как **Firefox (PinShelf)**. Этот шаг можно пропустить.
4. Выберите установленный браузер (Firefox, Chrome, Edge или Opera), вставьте ссылку и задайте лимит. Значение `0` снимает ограничение. Для пина лимит действует только на рекомендации.
5. Нажмите **Скачать**. Если Pinterest попросит войти, сделайте это в открывшемся окне браузера. Если загрузка приостановлена, нажмите **Продолжить**.

По умолчанию интерфейс русский. Переключатель **RU / EN** в правом верхнем углу меняет язык для всех папок. PinShelf запоминает выбор.

### Работа с коллекцией

- **Возобновление.** Откройте вкладку **История**, выберите задание и нажмите **Возобновить**.
- **Просмотр SQLite.** На вкладке **База данных** можно искать и сортировать строки, копировать значения и экспортировать выборку в CSV. В таблице `sources` адреса с пометкой `events` взяты из журнала, а с пометкой `originals` восстановлены по ключу и могут быть недоступны.
- **Проверка файлов.** При повторной загрузке PinShelf проверяет наличие файла и его SHA-256 перед пропуском известной ссылки. В режиме перезаписи эта проверка отключена.
- **Поиск копий.** Кнопка **Найти копии** запускает поиск точных совпадений, включая подпапки. Перед перемещением в Корзину проверьте отметки в окне **Очистить копии…**.
- **Перенос.** Закройте PinShelf и скопируйте папку целиком вместе с `pinshelf.db`. В этой базе SQLite хранятся история, настройки папки и контрольные суммы.

### Сборка и проверка

Установите .NET 9 SDK для Windows x64 и закройте PinShelf. В корне репозитория выполните команду в PowerShell.

```powershell
.\build.ps1
```

Скрипт собирает приложение Windows Forms, публикует `Release\PinShelf.exe` и запускает автоматические тесты.

<a id="en"></a>

## English

PinShelf downloads images from the Pinterest home feed (`https://www.pinterest.com/`), search results, individual pins and their recommendations. Paste a direct `i.pinimg.com` link to download a single image. Short `pin.it` links also work. For unrecognized regional addresses such as `pinterest.xx`, `pinterest.co.xx` and `pinterest.com.xx`, PinShelf opens the same path and query on `www.pinterest.com`.

### Quick start

1. Install the [.NET 9 Desktop Runtime for Windows x64](https://dotnet.microsoft.com/en-us/download/dotnet/9.0). Download `PinShelf.exe` from [Releases](https://github.com/SlothDpal/PinShelf/releases) and run it.
2. Select **EN** in the upper-right corner. Russian is the default. PinShelf remembers your choice across all folders.
3. Click **Browse…** and choose a folder before pasting a link. PinShelf restores that folder’s settings, including the previous link.
4. Optionally, select **Browser → Download Firefox without installation…**. PinShelf verifies the Mozilla signature and extracts **Firefox (PinShelf)** to `%LOCALAPPDATA%\PinShelf\FirefoxBin`.
5. Choose an installed browser (Firefox, Chrome, Edge or Opera), paste the link and set the image limit. Use `0` for unlimited downloads. For a pin, the limit applies only to recommendations.
6. Click **Download**. If Pinterest asks you to sign in, use the browser window that opens. If the download pauses, click **Resume**.

### Managing your collection

- **Resume a download.** Open the **History** tab, select a job and click **Resume**.
- **Browse SQLite.** Use the **Database** tab to search and sort rows, copy values and export filtered results to CSV. In `sources`, URLs marked `events` come from the log. URLs marked `originals` are reconstructed from the key and may be unavailable.
- **Verify files.** Before skipping a previously downloaded URL, PinShelf checks that the file exists and verifies its SHA-256 hash. Overwrite mode disables this check.
- **Find duplicates.** Click **Find duplicates** to scan the folder and its subfolders for exact matches. Review the selection in **Clean up copies…** before moving files to the Recycle Bin.
- **Move a collection.** Close PinShelf and copy the entire folder, including `pinshelf.db`. This SQLite database stores download history, folder settings and file checksums.

### Build and test

Install the .NET 9 SDK for Windows x64 and close PinShelf. From the repository root, run the following command in PowerShell.

```powershell
.\build.ps1
```

The script builds the Windows Forms app, publishes `Release\PinShelf.exe` and runs the automated tests.
