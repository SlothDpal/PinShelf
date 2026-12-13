static class Ui
{
    public static bool English { get; private set; }
    static string LanguageFile => Path.Combine(Path.GetDirectoryName(FolderPreference.FileName)!, "language.txt");

    public static void Load(string? file = null)
    {
        try { English = File.ReadAllText(file ?? LanguageFile).Trim() == "en"; }
        catch (IOException) { English = false; }
        catch (UnauthorizedAccessException) { English = false; }
    }

    public static void Select(bool english, string? file = null)
    {
        file ??= LanguageFile;
        Directory.CreateDirectory(Path.GetDirectoryName(file)!);
        File.WriteAllText(file, english ? "en" : "ru");
        English = english;
    }

    public static string T(string text) =>
        English && translations.TryGetValue(text, out var value) ? value : text;

    public static string Outcome(string text)
    {
        const string suffix = " • исходник не сохранён";
        return text.EndsWith(suffix, StringComparison.Ordinal)
            ? T(text[..^suffix.Length]) + T(suffix) : T(text);
    }

    static readonly Dictionary<string,string> translations = new()
    {
        ["Недопустимый символ в данных."] = "Invalid character in data.",
        ["Ссылка вместо базы."] = "The database path is a link.",
        ["Не удалось открыть "] = "Could not open ",
        ["Неизвестный формат pinshelf.db."] = "Unknown pinshelf.db format.",
        ["Неизвестная версия pinshelf.db."] = "Unknown pinshelf.db version.",
        ["В работе"] = "In progress",
        ["Перенумерация"] = "Renumbering",
        ["Для экспорта выберите файл .txt"] = "Choose a .txt file for export.",
        ["Выберите другое имя. Этот файл не является таблицей PinShelf."] = "Choose another name. This file is not a PinShelf table.",
        ["Файл изменился во время проверки: "] = "File changed during verification: ",
        ["Окно браузера закрыто."] = "The browser window was closed.",
        ["Очистить копии…"] = "Clean up copies…",
        ["Требуется локальный диск и путь короче 260 символов."] = "A local drive and a path shorter than 260 characters are required.",
        ["PinShelf   /   Проверка копий"] = "PinShelf   /   Review duplicates",
        ["Группа"] = "Group",
        ["Действие"] = "Action",
        ["Файл"] = "File",
        ["Изменён"] = "Modified",
        ["Отмеченные файлы отправятся в Корзину. Оставьте хотя бы один файл в каждой группе.\nПо умолчанию остаётся файл с самой ранней датой изменения."] = "Checked files will go to the Recycle Bin. Keep at least one file in each group.\nBy default, the file with the earliest modification date is kept.",
        ["В Корзину"] = "Recycle",
        ["Снять отметки"] = "Uncheck all",
        ["Оставить старые"] = "Keep oldest",
        ["Отмена"] = "Cancel",
        ["Оставить"] = "Keep",
        ["В группе должен остаться один файл. Сначала снимите отметку с другого файла."] = "Keep at least one file in this group. Uncheck another file first.",
        ["Подтверждение"] = "Confirm",
        ["В Корзине"] = "Recycled",
        ["Пропуск"] = "Skipped",
        ["Файл изменился • "] = "File changed • ",
        ["Ошибка"] = "Error",
        ["Остановлено"] = "Stopped",
        ["Очистка отменена"] = "Cleanup canceled",
        ["Готово"] = "Done",
        ["PinShelf — старые служебные файлы"] = "PinShelf — legacy files",
        ["Данные этих файлов уже есть в базе. Переместить отмеченные файлы в Корзину?\r\n"] = "The database already contains this data. Move checked files to the Recycle Bin?\r\n",
        ["Оставить всё"] = "Keep all",
        ["Очистка отменена."] = "Cleanup canceled.",
        ["Проверка старых файлов. "] = "Checking legacy files. ",
        ["Повреждён файл прогресса."] = "Corrupt progress file.",
        [" Проверьте окно браузера и нажмите «Продолжить»."] = " Check the browser window and click Resume.",
        ["Вставьте ссылку на главную Pinterest, пин, поиск, pin.it или i.pinimg.com."] = "Paste a link to the Pinterest home feed, a pin, search, pin.it or i.pinimg.com.",
        ["Ограничение"] = "Rate limit",
        ["Ссылка не совпадает с заданием."] = "The link does not match the job.",
        ["Запуск"] = "Launch",
        ["Прервано"] = "Interrupted",
        ["Лимит уже достигнут"] = "Limit already reached",
        ["Проверяю индекс SQLite…"] = "Checking SQLite index…",
        ["Уже загружено"] = "Already downloaded",
        ["Копия"] = "Duplicate",
        [" • без загрузки"] = " • no download",
        ["Уже обработано"] = "Already processed",
        ["Копия пропущена"] = "Duplicate skipped",
        ["Пропущено"] = "Skipped",
        ["Сохранено"] = "Saved",
        ["Файл уже есть"] = "File already exists",
        ["Картинка недоступна"] = "Image unavailable",
        ["Новые картинки не появляются"] = "No new images",
        ["Ожидаю страницу Pinterest. Если нужно, войдите в браузере."] = "Waiting for Pinterest. Sign in through the browser if needed.",
        ["Страница недоступна"] = "Page unavailable",
        ["Достигнут лимит"] = "Limit reached",
        ["Нет доступных карточек"] = "No available pins",
        ["Если Pinterest просит вход, войдите в окне браузера."] = "If Pinterest asks you to sign in, use the browser window.",
        ["   •   Прокручиваю…"] = "   •   Scrolling…",
        [" • исходник не сохранён"] = " • original not saved",
        ["Недоступно • "] = "Unavailable • ",
        ["Найдено"] = "Found",
        ["Совпадение"] = "Match",
        ["История загрузок"] = "Download history",
        ["Начало"] = "Started",
        ["Статус"] = "Status",
        ["Ссылка"] = "Link",
        ["Возобновить"] = "Resume",
        ["Ссылка в форму"] = "Use link",
        ["Другая папка…"] = "Other folder…",
        ["Забыть прогресс"] = "Forget progress",
        ["Нет истории. Выберите папку с загрузкой."] = "No history. Choose a download folder.",
        ["Архив"] = "Archive",
        ["Запуск из журнала"] = "Log entry",
        ["Удалить прогресс задания? Изображения и журнал источников сохранятся."] = "Delete job progress? Images and source history will be kept.",
        ["Загрузка"]="Download",
        ["Файлы"]="Files",
        ["База данных"]="Database",
        ["Папка"]="Folder",
        ["Язык"]="Language",
        ["Обновить"]="Refresh",
        ["Поиск копий в папке и подпапках"]="Duplicates in this folder and its subfolders",
        ["Файлы в выбранной папке"]="Files in the selected folder",
        ["История"] = "History",
        ["Импорт"] = "Import",
        ["Журнал загрузки"] = "Download log",
        ["Найти копии"] = "Find duplicates",
        ["Выберите существующую папку."] = "Choose an existing folder.",
        ["Проверяю папку и подпапки. Двойной щелчок по совпадению покажет файл в Проводнике."] = "Checking this folder and its subfolders. Double-click a match to show the file in Explorer.",
        ["Ищу изображения…"] = "Looking for images…",
        ["Проверка"] = "Checking",
        ["\nДвойной щелчок по совпадению откроет его в Проводнике."] = "\nDouble-click a match to show it in Explorer.",
        ["\nНажмите «Очистить копии…», чтобы выбрать файлы."] = "\nClick Clean up copies… to select files.",
        ["Проверка прервана"] = "Scan interrupted",
        ["Проверка остановлена"] = "Scan stopped",
        ["Время"] = "Time",
        ["Событие"] = "Event",
        ["Подробности"] = "Details",
        ["Здесь появятся события загрузки"] = "Download events will appear here",
        ["Ожидание"] = "Waiting",
        ["Пауза"] = "Pause",
        ["Создавать в папке подпапку со штампом времени"] = "Create a timestamped subfolder for each download",
        ["Для входа в Pinterest откроется отдельное окно браузера."] = "A separate browser window will open for Pinterest sign-in.",
        ["Скачать"] = "Download",
        ["Остановить"] = "Stop",
        ["История загрузок…"] = "Download history…",
        ["Не удалось сохранить настройки. "] = "Could not save settings. ",
        ["Не удалось прочитать настройки. "] = "Could not read settings. ",
        ["Настройки папки. "] = "Folder settings. ",
        ["Как скачать?"] = "How to download",
        ["Папки и файлы"] = "Folders and files",
        ["""
            У каждой папки свои настройки. Со штампом времени каждая
            новая загрузка получает подпапку со своей историей.
            Для переноса закройте PinShelf и скопируйте всю папку с pinshelf.db.

            Если PinShelf предложит удалить старые служебные файлы,
            нажмите «Оставить всё», чтобы сохранить их.

            «Найти копии» ищет точные совпадения и в подпапках.
            В «Очистить копии…» лишние файлы уже отмечены.
            Проверьте отметки и нажмите «В Корзину». Если Windows
            предложит удалить файлы безвозвратно, нажмите «Нет».

            «Упорядочить файлы…» покажет новые имена до переименования.
            «Рескан» проверяет файлы без подпапок.
            «Экспорт SHA-256…» сохраняет текущий список контрольных сумм.
            """] = "Each folder has its own settings. With timestamps enabled, each\ndownload gets a subfolder with its own history.\nTo move your collection, close PinShelf and copy the entire folder,\nincluding pinshelf.db.\n\nIf prompted to remove legacy files, click Keep all to retain them.\n\nFind duplicates checks subfolders for exact matches too.\nClean up copies… preselects extra files. Review the selection and\nclick Recycle. If Windows offers permanent deletion, choose No.\n\nOrganize files… previews new names before renaming.\nRescan checks only the selected folder.\nExport SHA-256… saves the current list of checksums.",
        ["PinShelf — папки и файлы"] = "PinShelf — folders and files",
        ["""
            1. Нажмите «Выбрать…» и укажите папку для картинок.
            2. Выберите установленный браузер.
            3. Скопируйте ссылку на главную, поиск или пин (можно pin.it).
               Для одной картинки скопируйте ссылку с i.pinimg.com.
               Нажмите «Вставить».
            4. Укажите лимит и нажмите «Скачать».
               Если Pinterest попросит войти, войдите в открывшемся окне.
            5. Нажмите «Открыть папку», чтобы посмотреть результат.

            Лимит 10 — до 10 новых картинок. 0 — без ограничения.
            У пина лимит касается только рекомендаций.

            После проверки в браузере нажмите «Продолжить», если стоит пауза.
            После остановки выберите «История» → задание → «Возобновить».
            Если задания нет, нажмите «Выбрать…» и укажите папку с картинками.
            """] = "1. Click Browse… and choose a folder for the images.\n2. Select an installed browser.\n3. Copy a home feed, search or pin link (including pin.it), or an\n   i.pinimg.com link for a single image. Click Paste.\n4. Set a limit and click Download. If Pinterest asks you to sign in,\n   use the browser window that opens.\n5. Click Open folder to view the images.\n\nA limit of 10 saves up to 10 new images. Use 0 for no limit.\nFor a pin, the limit applies only to recommendations.\n\nAfter browser verification, click Resume if paused.\nTo resume a stopped download, open History,\nselect the job and click Resume. If it is missing, click Browse…\nand choose the folder containing the images.",
        ["PinShelf — как скачать картинки"] = "PinShelf — how to download images",
        ["Сменить аккаунт"] = "Switch account",
        ["Браузер"] = "Browser",
        ["Ссылка на поиск Pinterest, пин или картинку"] = "Pinterest search, pin or image link",
        ["Вставить"] = "Paste",
        ["Куда сохранить"] = "Save to",
        ["Выбрать…"] = "Browse…",
        ["Если файл уже есть"] = "If a file exists",
        ["Сравнить и добавить номер, если файлы разные"] = "Compare and add a number if different",
        ["Не перезаписывать (пропустить)"] = "Skip existing files",
        ["Перезаписывать"] = "Overwrite",
        ["Лимит картинок"] = "Image limit",
        ["0 — без ограничения"] = "0 — unlimited",
        ["Задержка, с"] = "Delay, s",
        ["Напр. 0,5"] = "e.g. 0.5",
        ["Продолжить"] = "Resume",
        ["Продолжение"] = "Resumed",
        ["Пауза после текущего запроса. "] = "Pausing after the current request. ",
        ["Продолжаю…"] = "Resuming…",
        ["Открыть папку"] = "Open folder",
        ["Папка не найдена. Проверьте выбранный путь."] = "Folder not found. Check the selected path.",
        ["Рескан"] = "Rescan",
        ["Экспорт SHA-256…"] = "Export SHA-256…",
        ["Очистить журнал"] = "Clear log",
        ["Укажите полный путь к папке."] = "Enter the full folder path.",
        ["Введите задержку от 0 до 3600 секунд, например 0,5."] = "Enter a delay from 0 to 3600 seconds, e.g. 0.5.",
        ["Начинаю загрузку…"] = "Starting download…",
        ["Старт"] = "Start",
        ["Запускаю"] = "Starting",
        ["Проверяю"] = "Checking",
        ["Подготовка"] = "Preparing",
        ["Завершено"] = "Finished",
        ["Остановлено   •   "] = "Stopped   •   ",
        ["Не удалось создать резервную копию "] = "Could not create backup ",
        ["Не удалось начать резервное копирование."] = "Could not start backup.",
        ["Неверная версия резервной копии."] = "Invalid backup version.",
        ["Нарушена целостность базы PinShelf."] = "PinShelf database integrity check failed.",
        ["Неизвестная версия базы."] = "Unknown database version.",
        ["Нет миграции для версии "] = "No migration for version ",
        ["Обнаружена незавершённая перенумерация. Проверьте карту *.pending.tsv перед дальнейшими изменениями."] = "Unfinished renumbering detected. Check the *.pending.tsv map before making further changes.",
        ["Состав папки изменился. Повторите проверку."] = "Folder contents changed. Scan again.",
        ["Переименовываю файлы…"] = "Renaming files…",
        ["Пересчитываю SHA-256 и обновляю базу…"] = "Recalculating SHA-256 and updating the database…",
        ["Не удалось вернуть все имена. Карта восстановления — "] = "Could not restore all names. Recovery map: ",
        ["Упорядочить файлы…"] = "Organize files…",
        ["Выберите папку с изображениями."] = "Choose an image folder.",
        ["Таблица SHA-256|*.txt"] = "SHA-256 table|*.txt",
        ["Готовлю экспорт SHA-256…"] = "Preparing SHA-256 export…",
        ["Пересчитываю SHA-256 в выбранной папке без подпапок…"] = "Recalculating SHA-256 in the selected folder only…",
        ["Экспорт"] = "Export",
        ["Экспорт отменён."] = "Export canceled.",
        ["Рескан отменён. Таблица не изменена."] = "Rescan canceled. Table unchanged.",
        ["В выбранной папке нет изображений. Подпапки не проверялись."] = "No images in this folder. Subfolders were not checked.",
        ["Перенумерация • "] = "Renumbering • ",
        ["Сейчас"] = "Current name",
        ["После"] = "New name",
        ["Применить и пересчитать"] = "Apply and recalculate",
        ["Порядок"] = "Order",
        ["Порядок файлов сохранён"] = "File order saved",
        ["Перенумерация отменена"] = "Renumbering canceled",
        ["Некорректные настройки папки."] = "Invalid folder settings.",
        ["Повреждён файл прогресса "] = "Corrupt progress file ",
        ["Firefox не найден в стандартных папках."] = "Firefox was not found in the default folders.",
        ["Не удалось подключиться к Firefox. Закройте окно Firefox программы и повторите."] = "Could not connect to Firefox. Close the Firefox window opened by PinShelf and try again.",
        ["Соединение с Firefox прервано."] = "Firefox disconnected.",
        ["Pinterest сообщает об ограничении активности."] = "Pinterest has limited your activity.",
        ["Возможна CAPTCHA."] = "Possible CAPTCHA.",
        ["Pinterest запрашивает вход."] = "Pinterest requires sign-in.",
    };
}
