using System;
using System.Collections.Generic;
using System.IO;
using NetmonetInstaller.Models;

namespace NetmonetInstaller.Services
{
    public class Win7ComponentItem
    {
        public string Name;
        public string Url;

        public Win7ComponentItem(string name, string url)
        {
            Name = name;
            Url = url;
        }
    }

    public static class InstallWorkflow
    {
        public static void RunFullInstall(
            SettingsManager settings,
            InstallOptions options,
            Logger logger,
            Action<int, string> statusCallback,
            Func<bool> isCancelled)
        {
            string tempDir = settings.DownloadTempDir;
            if (!Directory.Exists(tempDir))
                Directory.CreateDirectory(tempDir);

            string systemName = options.IsIiko ? "iiko" : "rkeeper";
            logger.Info("==================================================");
            logger.Info("Начало автоматической установки для системы: " + systemName.ToUpper());
            logger.Info("ОС: " + SystemHelper.GetOsDescription());
            logger.Info("==================================================");

            CheckCancelled(isCancelled);

            // 1. Check and install .NET Desktop Runtime 6.0.16 x86
            Report(statusCallback, 5, "Проверка .NET Desktop Runtime 6.0.16 (x86)...");
            EnsureDotNet6DesktopRuntime(settings, tempDir, logger, statusCallback, isCancelled);
            CheckCancelled(isCancelled);

            // 2. If iiko -> download, extract and configure iiko plugin
            if (options.IsIiko)
            {
                Report(statusCallback, 25, "Подготовка плагина iiko WebServer.Netmonet...");
                InstallAndConfigureIikoPlugin(settings, options, tempDir, logger, statusCallback, isCancelled);
                CheckCancelled(isCancelled);
            }

            // 3. Download setup.exe, Setup-x86.msi and Launcher.Console.exe
            Report(statusCallback, 45, "Загрузка R-Soft (setup.exe)...");
            string setupExePath = Path.Combine(tempDir, GetFileNameFromUrl(settings.RSoftSetupUrl, "setup.exe"));
            DownloadWithLog(settings.RSoftSetupUrl, setupExePath, 45, 53, "R-Soft setup.exe", logger, statusCallback, isCancelled);
            CheckCancelled(isCancelled);

            if (!string.IsNullOrEmpty(settings.RSoftSetupMsiUrl))
            {
                string msiFileName = GetFileNameFromUrl(settings.RSoftSetupMsiUrl, "Setup-x86.msi");
                Report(statusCallback, 54, "Загрузка R-Soft (" + msiFileName + ")...");
                string setupMsiPath = Path.Combine(tempDir, msiFileName);
                DownloadWithLog(settings.RSoftSetupMsiUrl, setupMsiPath, 54, 62, "R-Soft " + msiFileName, logger, statusCallback, isCancelled);
                CheckCancelled(isCancelled);
            }

            Report(statusCallback, 63, "Загрузка Launcher.Console.exe...");
            string launcherDownloadPath = Path.Combine(tempDir, GetFileNameFromUrl(settings.RSoftLauncherUrl, "Launcher.Console.exe"));
            DownloadWithLog(settings.RSoftLauncherUrl, launcherDownloadPath, 63, 69, "Launcher.Console.exe", logger, statusCallback, isCancelled);
            CheckCancelled(isCancelled);

            // 4. Silent install R-Soft setup.exe
            Report(statusCallback, 70, "Установка R-Soft в тихом режиме...");
            logger.Info("Запуск тихой установки R-Soft...");
            int setupRc = SystemHelper.RunProcessAndWait(setupExePath, settings.RSoftSetupSilentArgs, tempDir, true, logger);
            string setupNote;
            if (!SystemHelper.IsSuccessOrRebootExitCode(setupRc, setupExePath, out setupNote))
                throw new InvalidOperationException("Ошибка установки R-Soft setup.exe (код выхода: " + setupRc + ").");
            if (!string.IsNullOrEmpty(setupNote))
                logger.Warn(setupNote);
            CheckCancelled(isCancelled);

            // 5. Copy Launcher.Console.exe into R-Soft directory and run with 4 args
            string rsoftDir = settings.RSoftInstallDir;
            if (!Directory.Exists(rsoftDir))
                Directory.CreateDirectory(rsoftDir);

            string targetLauncherPath = Path.Combine(rsoftDir, "Launcher.Console.exe");
            Report(statusCallback, 78, "Копирование Launcher.Console.exe и настройка служб...");
            File.Copy(launcherDownloadPath, targetLauncherPath, true);
            logger.Info("Скопирован Launcher.Console.exe в " + targetLauncherPath);

            string launcherArgs = settings.RSoftLauncherArgsTemplate.Replace("{system}", systemName);
            int launcherRc = SystemHelper.RunProcessAndWait(targetLauncherPath, launcherArgs, rsoftDir, true, logger);
            if (launcherRc != 0)
                logger.Warn("Launcher.Console.exe завершился с кодом " + launcherRc + ". Продолжение настройки...");
            CheckCancelled(isCancelled);

            // 6. Edit appsettings.json BEFORE starting RSoft.UI.exe
            Report(statusCallback, 86, "Запись настроек в appsettings.json R-Soft...");
            AppSettingsConfigurator.ConfigureRSoftAppSettings(settings, options, logger);
            CheckCancelled(isCancelled);

            // 7. Port reservation (only for iiko)
            if (options.IsIiko && options.ReservePort)
            {
                Report(statusCallback, 90, "Резервирование порта " + options.Port + "...");
                SystemHelper.ReservePort(
                    options.Port,
                    settings.ReserveUrlAcl,
                    settings.CreateFirewallRule,
                    settings.FirewallRuleNameTemplate,
                    logger);
            }
            CheckCancelled(isCancelled);

            // 8. Scheduled task for restarting NM SOFT and NM UPDATER
            if (options.CreateScheduledTask)
            {
                Report(statusCallback, 94, "Создание задания в планировщике задач...");
                SystemHelper.CreateRSoftRestartScheduledTask(
                    rsoftDir,
                    settings.TaskRestartScriptName,
                    settings.TaskName,
                    settings.TaskScheduleType,
                    options.ScheduledTaskTime,
                    settings.RSoftServices,
                    logger);
            }
            CheckCancelled(isCancelled);

            // 9. Launch RSoft.UI.exe
            Report(statusCallback, 98, "Запуск RSoft.UI.exe...");
            string uiExePath = Path.Combine(rsoftDir, settings.RSoftUiExeRelativePath);
            if (File.Exists(uiExePath))
            {
                SystemHelper.LaunchDetached(uiExePath, "", Path.GetDirectoryName(uiExePath), logger);
            }
            else
            {
                logger.Warn("Исполняемый файл не найден по пути: " + uiExePath);
            }

            Report(statusCallback, 100, "Установка завершена успешно!");
            logger.Info("Все этапы установки успешно завершены.");
        }

        private static void EnsureDotNet6DesktopRuntime(
            SettingsManager settings,
            string tempDir,
            Logger logger,
            Action<int, string> statusCallback,
            Func<bool> isCancelled)
        {
            if (SystemHelper.IsRegistryUninstallKeyPresent(settings.DotNet6RegKey))
            {
                logger.Info("Microsoft Windows Desktop Runtime 6.0.16 (x86) уже установлен.");
                return;
            }

            logger.Info("Microsoft Windows Desktop Runtime 6.0.16 (x86) не найден в реестре. Начинаем загрузку...");
            string fileName = GetFileNameFromUrl(settings.DotNet6Url, "windowsdesktop-runtime-6.0.16-win-x86.exe");
            string localPath = Path.Combine(tempDir, fileName);

            DownloadWithLog(settings.DotNet6Url, localPath, 6, 18, ".NET Desktop Runtime 6.0.16", logger, statusCallback, isCancelled);
            CheckCancelled(isCancelled);

            Report(statusCallback, 20, "Установка .NET Desktop Runtime 6.0.16 в тихом режиме...");
            int rc = SystemHelper.RunProcessAndWait(localPath, settings.DotNet6SilentArgs, tempDir, true, logger);
            string note;
            if (!SystemHelper.IsSuccessOrRebootExitCode(rc, localPath, out note))
                throw new InvalidOperationException("Ошибка установки .NET Desktop Runtime 6.0.16 (код выхода: " + rc + ").");
            if (!string.IsNullOrEmpty(note))
                logger.Warn(note);
        }

        private static void InstallAndConfigureIikoPlugin(
            SettingsManager settings,
            InstallOptions options,
            string tempDir,
            Logger logger,
            Action<int, string> statusCallback,
            Func<bool> isCancelled)
        {
            string pluginVersion = options.PluginVersion;
            string previewVersion = options.PreviewVersion;

            if (string.IsNullOrEmpty(previewVersion))
            {
                string rawVersion = SystemHelper.GetExeVersion(settings.IikoFrontExePath);
                if (string.IsNullOrEmpty(rawVersion))
                {
                    throw new FileNotFoundException(
                        "Не найден файл iikoFront.Net.exe (" + settings.IikoFrontExePath + ") и не указана версия плагина вручную.");
                }

                string normalized;
                if (!settings.ResolveIikoPluginForFileVersion(rawVersion, out pluginVersion, out previewVersion, out normalized))
                {
                    throw new InvalidOperationException(
                        "Не удалось подобрать версию плагина для iikoFront.Net.exe версии " + rawVersion + " (норм. " + normalized + ").");
                }
                logger.Info("Обнаружен iikoFront.Net.exe версии " + rawVersion + " (норм. " + normalized + ") -> плагин V" + previewVersion);
            }

            if (string.IsNullOrEmpty(pluginVersion))
                pluginVersion = settings.IikoPluginVersion;

            string zipUrl = settings.BuildIikoPluginUrl(pluginVersion, previewVersion);
            string folderName = settings.BuildIikoPluginFolderName(pluginVersion, previewVersion);
            string pluginsRoot = settings.IikoPluginsDir;
            if (!Directory.Exists(pluginsRoot))
                Directory.CreateDirectory(pluginsRoot);

            string targetPluginDir = Path.Combine(pluginsRoot, folderName);

            // Check existing WebServer.Netmonet* folders: remove outdated ones, keep actual if valid
            bool isActualPluginReady = EnsureCleanAndCheckActualIikoPlugin(
                pluginsRoot, folderName, targetPluginDir, settings.IikoPluginAppSettingsFileName, options, logger);

            if (!isActualPluginReady)
            {
                string zipPath = Path.Combine(tempDir, folderName + ".zip");
                DownloadWithLog(zipUrl, zipPath, 26, 36, "Плагин iiko (" + folderName + ")", logger, statusCallback, isCancelled);
                CheckCancelled(isCancelled);

                Report(statusCallback, 38, "Распаковка плагина iiko...");
                List<string> entryNames = SimpleZipExtractor.ListEntryNames(zipPath);
                bool hasTopFolder = HasTopLevelFolder(entryNames, folderName);

                string extractBaseDir = hasTopFolder ? pluginsRoot : targetPluginDir;
                logger.Info("Распаковка " + zipPath + " -> " + extractBaseDir);
                int count = SimpleZipExtractor.ExtractToDirectory(zipPath, extractBaseDir, null);
                logger.Info("Распаковано файлов плагина: " + count);
            }
            else
            {
                Report(statusCallback, 40, "Актуальный плагин iiko уже установлен.");
            }

            Report(statusCallback, 42, "Настройка appsettings.json плагина iiko...");
            AppSettingsConfigurator.ConfigureIikoPluginAppSettings(settings, targetPluginDir, options, logger);
        }

        public static bool EnsureCleanAndCheckActualIikoPlugin(
            string pluginsRoot,
            string expectedFolderName,
            string targetPluginDir,
            string appSettingsFileName,
            InstallOptions options,
            Logger logger)
        {
            if (!Directory.Exists(pluginsRoot))
                return false;

            string[] allPluginDirs = Directory.GetDirectories(pluginsRoot);
            for (int i = 0; i < allPluginDirs.Length; i++)
            {
                string dirPath = allPluginDirs[i];
                string dirName = Path.GetFileName(dirPath);
                if (!dirName.StartsWith("WebServer.Netmonet", StringComparison.OrdinalIgnoreCase) &&
                    !dirName.StartsWith("WebServer.Nermonet", StringComparison.OrdinalIgnoreCase))
                    continue;
                if (string.Equals(dirName, expectedFolderName, StringComparison.OrdinalIgnoreCase))
                    continue;

                if (logger != null)
                    logger.Warn("Обнаружен устаревший плагин iiko: " + dirName + " (актуальный: " + expectedFolderName + "). Удаляем...");

                if (options != null && (string.IsNullOrEmpty(options.DefaultCode) || string.IsNullOrEmpty(options.DefaultWpid)))
                {
                    string prevCode = options.DefaultCode;
                    string prevWpid = options.DefaultWpid;
                    AppSettingsConfigurator.TryReadExistingCodeAndWpid(dirPath, appSettingsFileName, ref prevCode, ref prevWpid);
                    if (string.IsNullOrEmpty(options.DefaultCode) && !string.IsNullOrEmpty(prevCode))
                    {
                        options.DefaultCode = prevCode;
                        if (logger != null) logger.Info("Перенесен DefaultCode из старого плагина: " + prevCode);
                    }
                    if (string.IsNullOrEmpty(options.DefaultWpid) && !string.IsNullOrEmpty(prevWpid))
                    {
                        options.DefaultWpid = prevWpid;
                        if (logger != null) logger.Info("Перенесен DefaultWpid из старого плагина: " + prevWpid);
                    }
                }

                try
                {
                    Directory.Delete(dirPath, true);
                    if (logger != null)
                        logger.Info("Удалена директория устаревшего плагина: " + dirPath);
                }
                catch (Exception ex)
                {
                    throw new InvalidOperationException(
                        "Не удалось удалить устаревший плагин \"" + dirPath + "\" (возможно, запущен iikoFront.Net.exe): " + ex.Message, ex);
                }
            }

            if (Directory.Exists(targetPluginDir))
            {
                string[] dlls = Directory.GetFiles(targetPluginDir, "*.dll", SearchOption.AllDirectories);
                if (dlls.Length > 0)
                {
                    if (logger != null)
                        logger.Info("Актуальный плагин уже присутствует: " + targetPluginDir + ". Повторное скачивание не требуется.");
                    return true;
                }
            }

            return false;
        }

        private static bool HasTopLevelFolder(List<string> entryNames, string expectedFolderName)
        {
            if (entryNames == null || entryNames.Count == 0) return false;
            string prefix1 = expectedFolderName + "/";
            string prefix2 = expectedFolderName + "\\";
            for (int i = 0; i < entryNames.Count; i++)
            {
                string n = entryNames[i];
                if (n.StartsWith(prefix1, StringComparison.OrdinalIgnoreCase) ||
                    n.StartsWith(prefix2, StringComparison.OrdinalIgnoreCase) ||
                    string.Equals(n.TrimEnd('/', '\\'), expectedFolderName, StringComparison.OrdinalIgnoreCase))
                {
                    return true;
                }
            }
            return false;
        }

        public static void UpdateRSoftAppSettingsOnly(SettingsManager settings, InstallOptions options, Logger logger)
        {
            logger.Info("=== Обновление appsettings.json R-Soft (" + (options.IsIiko ? "iiko" : "rkeeper") + ") ===");
            AppSettingsConfigurator.ConfigureRSoftAppSettings(settings, options, logger);
        }

        public static void UpdateIikoPluginAppSettingsOnly(SettingsManager settings, InstallOptions options, Logger logger)
        {
            logger.Info("=== Обновление appsettings.json плагина iiko ===");
            string pluginVer = string.IsNullOrEmpty(options.PluginVersion) ? settings.IikoPluginVersion : options.PluginVersion;
            string previewVer = options.PreviewVersion;

            if (string.IsNullOrEmpty(previewVer))
            {
                string rawVersion = SystemHelper.GetExeVersion(settings.IikoFrontExePath);
                string normalized;
                if (!string.IsNullOrEmpty(rawVersion) &&
                    settings.ResolveIikoPluginForFileVersion(rawVersion, out pluginVer, out previewVer, out normalized))
                {
                    logger.Info("Определена версия iiko: " + rawVersion + " -> V" + previewVer);
                }
            }

            if (string.IsNullOrEmpty(previewVer))
                throw new InvalidOperationException("Не указана и не определена версия плагина iiko (PreviewVersion).");

            string pluginDir = AppSettingsConfigurator.LocateIikoPluginFolder(settings, pluginVer, previewVer);
            AppSettingsConfigurator.ConfigureIikoPluginAppSettings(settings, pluginDir, options, logger);
        }

        public static void ApplyConfigsOnly(SettingsManager settings, InstallOptions options, Logger logger)
        {
            logger.Info("=== Применение конфигурации (без скачивания/установки) ===");

            if (Directory.Exists(settings.RSoftInstallDir))
            {
                AppSettingsConfigurator.ConfigureRSoftAppSettings(settings, options, logger);
            }
            else
            {
                logger.Warn("Директория R-Soft еще не существует: " + settings.RSoftInstallDir);
            }

            if (options.IsIiko)
            {
                string pluginVer = string.IsNullOrEmpty(options.PluginVersion) ? settings.IikoPluginVersion : options.PluginVersion;
                if (!string.IsNullOrEmpty(options.PreviewVersion))
                {
                    string pluginDir = AppSettingsConfigurator.LocateIikoPluginFolder(settings, pluginVer, options.PreviewVersion);
                    if (Directory.Exists(pluginDir))
                    {
                        AppSettingsConfigurator.ConfigureIikoPluginAppSettings(settings, pluginDir, options, logger);
                    }
                    else
                    {
                        logger.Warn("Директория плагина iiko еще не существует: " + pluginDir);
                    }
                }
                else
                {
                    logger.Warn("Версия плагина iiko (PreviewVersion) не определена, настройка плагина пропущена.");
                }
            }

            if (options.IsIiko && options.ReservePort)
            {
                SystemHelper.ReservePort(
                    options.Port,
                    settings.ReserveUrlAcl,
                    settings.CreateFirewallRule,
                    settings.FirewallRuleNameTemplate,
                    logger);
            }

            if (options.CreateScheduledTask)
            {
                SystemHelper.CreateRSoftRestartScheduledTask(
                    settings.RSoftInstallDir,
                    settings.TaskRestartScriptName,
                    settings.TaskName,
                    settings.TaskScheduleType,
                    options.ScheduledTaskTime,
                    settings.RSoftServices,
                    logger);
            }

            logger.Info("=== Применение конфигурации завершено ===");
        }

        public static void ProcessWin7Components(
            List<Win7ComponentItem> items,
            string downloadFolder,
            bool installAfterDownload,
            Logger logger,
            Action<int, string> statusCallback,
            Func<bool> isCancelled)
        {
            if (items == null || items.Count == 0)
                throw new InvalidOperationException("Не выбрано ни одного компонента.");

            if (!Directory.Exists(downloadFolder))
                Directory.CreateDirectory(downloadFolder);

            logger.Info("=== Обработка компонентов Windows 7 для R-Soft (выбрано: " + items.Count + ") ===");
            logger.Info("Папка загрузки: " + downloadFolder);

            for (int i = 0; i < items.Count; i++)
            {
                CheckCancelled(isCancelled);
                Win7ComponentItem item = items[i];
                string fileName = GetFileNameFromUrl(item.Url, item.Name + ".exe");
                string localPath = Path.Combine(downloadFolder, fileName);

                int basePct = (i * 100) / items.Count;
                int spanPct = Math.Max(1, 100 / items.Count);
                int endDownloadPct = installAfterDownload ? basePct + (spanPct * 2) / 3 : basePct + spanPct;

                DownloadWithLog(item.Url, localPath, basePct, endDownloadPct, item.Name, logger, statusCallback, isCancelled);
                CheckCancelled(isCancelled);

                if (installAfterDownload)
                {
                    Report(statusCallback, endDownloadPct, "Тихая установка: " + fileName + "...");
                    int rc = SystemHelper.InstallPackageSilently(localPath, "/install /quiet /norestart", logger);
                    string note;
                    if (!SystemHelper.IsSuccessOrRebootExitCode(rc, localPath, out note))
                        throw new InvalidOperationException("Ошибка установки " + fileName + " (код выхода: " + rc + ").");
                    if (!string.IsNullOrEmpty(note))
                        logger.Warn(note);
                }
            }

            Report(statusCallback, 100, installAfterDownload ? "Компоненты Windows 7 установлены." : "Загрузка компонентов Windows 7 завершена.");
            logger.Info("=== Обработка компонентов Windows 7 завершена ===");
        }

        private static void DownloadWithLog(
            string url,
            string destinationPath,
            int startPercent,
            int endPercent,
            string displayName,
            Logger logger,
            Action<int, string> statusCallback,
            Func<bool> isCancelled)
        {
            logger.Info("Загрузка [" + displayName + "]: " + url);
            FileDownloader.DownloadFile(
                url,
                destinationPath,
                logger,
                delegate(DownloadProgressEventArgs e)
                {
                    int mapped = startPercent;
                    if (e.Percentage >= 0)
                        mapped = startPercent + ((endPercent - startPercent) * e.Percentage) / 100;

                    string mbRecv = (e.BytesReceived / (1024.0 * 1024.0)).ToString("0.0");
                    string msg = e.TotalBytes > 0
                        ? string.Format("Загрузка {0}: {1}% ({2} / {3} МБ)",
                            displayName, e.Percentage, mbRecv, (e.TotalBytes / (1024.0 * 1024.0)).ToString("0.0"))
                        : string.Format("Загрузка {0}: {1} МБ", displayName, mbRecv);

                    Report(statusCallback, mapped, msg);
                },
                isCancelled);

            FileInfo fi = new FileInfo(destinationPath);
            logger.Info("Файл загружен: " + destinationPath + " (" + (fi.Length / 1024) + " КБ)");
        }

        private static string GetFileNameFromUrl(string url, string fallbackName)
        {
            try
            {
                Uri uri = new Uri(url);
                string name = Path.GetFileName(uri.LocalPath);
                if (!string.IsNullOrEmpty(name)) return name;
            }
            catch
            {
            }
            return fallbackName;
        }

        private static void Report(Action<int, string> statusCallback, int percent, string message)
        {
            if (statusCallback != null)
                statusCallback(Math.Max(0, Math.Min(100, percent)), message);
        }

        private static void CheckCancelled(Func<bool> isCancelled)
        {
            if (isCancelled != null && isCancelled())
                throw new OperationCanceledException("Операция отменена пользователем.");
        }
    }
}
