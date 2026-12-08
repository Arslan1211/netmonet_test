using System;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using System.Text;
using NetmonetInstaller.Models;

namespace NetmonetInstaller.Services
{
    public class IikoPluginRule
    {
        public string RawRange;
        public string PluginVersionOverride;
        public string PreviewVersion;
    }

    public class SettingsManager
    {
        private readonly string _localPath;
        private IniFile _ini;
        private string _rawContent;

        public string LocalPath { get { return _localPath; } }
        public string RawContent { get { return _rawContent; } }
        public IniFile Ini { get { return _ini; } }

        public SettingsManager()
        {
            _localPath = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "settings.ini");
            _ini = new IniFile();
            _rawContent = "";
        }

        public static string NormalizeToCrLf(string text)
        {
            if (string.IsNullOrEmpty(text)) return "";
            return text.Replace("\r\n", "\n").Replace("\r", "\n").Replace("\n", "\r\n");
        }

        public void LoadLocalOrEmbedded(Logger logger)
        {
            if (!File.Exists(_localPath))
            {
                string embedded = ReadEmbeddedDefaultSettings();
                if (!string.IsNullOrEmpty(embedded))
                {
                    File.WriteAllText(_localPath, NormalizeToCrLf(embedded), new UTF8Encoding(false));
                    if (logger != null)
                        logger.Info("Создан файл конфигурации по умолчанию: " + _localPath);
                }
            }

            if (File.Exists(_localPath))
            {
                _rawContent = NormalizeToCrLf(File.ReadAllText(_localPath, Encoding.UTF8));
                _ini = IniFile.Parse(_rawContent);
                if (logger != null)
                    logger.Info("Загружена локальная конфигурация: " + _localPath);
            }
            else
            {
                string embedded = ReadEmbeddedDefaultSettings();
                if (!string.IsNullOrEmpty(embedded))
                {
                    _rawContent = NormalizeToCrLf(embedded);
                    _ini = IniFile.Parse(_rawContent);
                }
                if (logger != null)
                    logger.Warn("Файл settings.ini не найден, используются встроенные настройки.");
            }
        }

        public bool TrySyncFromRemote(Logger logger)
        {
            string remoteUrl = RemoteSettingsUrl;
            if (string.IsNullOrEmpty(remoteUrl) || remoteUrl.Trim().Length == 0)
                return false;

            remoteUrl = remoteUrl.Trim();
            int timeout = _ini.GetInt("Config", "RemoteTimeoutSeconds", 10);
            if (timeout <= 0) timeout = 10;

            try
            {
                if (logger != null)
                    logger.Info("Загрузка settings.ini из удаленного источника: " + remoteUrl);

                string downloaded = NormalizeToCrLf(FileDownloader.DownloadString(remoteUrl, timeout, logger));
                IniFile parsed = IniFile.Parse(downloaded);

                if (!parsed.HasSection("RSoft") || !parsed.HasSection("Iiko"))
                {
                    if (logger != null)
                        logger.Warn("Удаленный settings.ini имеет некорректный формат (отсутствуют секции [RSoft]/[Iiko]). Сохранена локальная версия.");
                    return false;
                }

                // Preserve local RemoteSettingsUrl if remote template leaves it blank
                string remoteSelfUrl = parsed.GetValue("Config", "RemoteSettingsUrl", "");
                File.WriteAllText(_localPath, downloaded, new UTF8Encoding(false));
                if (string.IsNullOrEmpty(remoteSelfUrl) || remoteSelfUrl.Trim().Length == 0)
                {
                    IniFile.UpdateKeyInRawFile(_localPath, "Config", "RemoteSettingsUrl", remoteUrl);
                    downloaded = NormalizeToCrLf(File.ReadAllText(_localPath, Encoding.UTF8));
                    parsed = IniFile.Parse(downloaded);
                }

                _rawContent = downloaded;
                _ini = parsed;

                if (logger != null)
                    logger.Info("Конфигурация settings.ini успешно обновлена из удаленного источника.");
                return true;
            }
            catch (Exception ex)
            {
                if (logger != null)
                    logger.Warn("Не удалось загрузить удаленный settings.ini (" + ex.Message + "). Используется локальный файл.");
                return false;
            }
        }

        public void SaveRemoteSettingsUrl(string url)
        {
            if (!File.Exists(_localPath))
            {
                string embedded = ReadEmbeddedDefaultSettings();
                File.WriteAllText(_localPath, NormalizeToCrLf(embedded ?? ""), new UTF8Encoding(false));
            }
            IniFile.UpdateKeyInRawFile(_localPath, "Config", "RemoteSettingsUrl", url == null ? "" : url.Trim());
            _rawContent = NormalizeToCrLf(File.ReadAllText(_localPath, Encoding.UTF8));
            _ini = IniFile.Parse(_rawContent);
        }

        private static string ReadEmbeddedDefaultSettings()
        {
            try
            {
                Assembly asm = Assembly.GetExecutingAssembly();
                string[] names = asm.GetManifestResourceNames();
                for (int i = 0; i < names.Length; i++)
                {
                    if (names[i].EndsWith("settings.ini", StringComparison.OrdinalIgnoreCase))
                    {
                        using (Stream s = asm.GetManifestResourceStream(names[i]))
                        using (StreamReader sr = new StreamReader(s, Encoding.UTF8))
                        {
                            return sr.ReadToEnd();
                        }
                    }
                }
            }
            catch
            {
            }
            return null;
        }

        #region Config Properties

        public string RemoteSettingsUrl
        {
            get { return _ini.GetValue("Config", "RemoteSettingsUrl", "https://raw.githubusercontent.com/Arslan1211/netmonet_test/refs/heads/main/settings.ini").Trim(); }
        }

        public string DownloadTempDir
        {
            get
            {
                string v = _ini.GetValue("Config", "DownloadTempDir", "").Trim();
                if (string.IsNullOrEmpty(v) || v == ".")
                    return AppDomain.CurrentDomain.BaseDirectory;
                if (!Path.IsPathRooted(v))
                    return Path.Combine(AppDomain.CurrentDomain.BaseDirectory, v);
                return v;
            }
        }

        public string LogsDir
        {
            get { return _ini.GetValue("Config", "LogsDir", "logs").Trim(); }
        }

        public string DotNet6RegKey
        {
            get { return _ini.GetValue("Prerequisites", "DotNet6DesktopRuntimeRegKey", @"SOFTWARE\Microsoft\Windows\CurrentVersion\Uninstall\{8BA8D6A7-8281-40B9-B0FB-F2835CA89051}").Trim(); }
        }

        public string DotNet6Url
        {
            get { return _ini.GetValue("Prerequisites", "DotNet6DesktopRuntimeUrl", "https://download.visualstudio.microsoft.com/download/pr/ea0e40d2-e326-453b-8cac-2719cbbefeca/b26458b139a500d3067ec25987030497/windowsdesktop-runtime-6.0.16-win-x86.exe").Trim(); }
        }

        public string DotNet6SilentArgs
        {
            get { return _ini.GetValue("Prerequisites", "DotNet6DesktopRuntimeSilentArgs", "/install /quiet /norestart").Trim(); }
        }

        public string RSoftSetupUrl
        {
            get { return _ini.GetValue("RSoft", "SetupUrl", "https://storage.yandexcloud.net/rkeeper-bucket/Installer/x86/setup.exe").Trim(); }
        }

        public string RSoftSetupMsiUrl
        {
            get { return _ini.GetValue("RSoft", "SetupMsiUrl", "https://storage.yandexcloud.net/rkeeper-bucket/Installer/x86/Setup-x86.msi").Trim(); }
        }

        public string RSoftSetupSilentArgs
        {
            get { return _ini.GetValue("RSoft", "SetupSilentArgs", "/qn /norestart").Trim(); }
        }

        public string RSoftLauncherUrl
        {
            get { return _ini.GetValue("RSoft", "LauncherUrl", "https://storage.yandexcloud.net/rkeeper-bucket/Installer/Launcher.Console.exe").Trim(); }
        }

        public string RSoftInstallDir
        {
            get { return _ini.GetValue("RSoft", "InstallDir", @"C:\Program Files (x86)\NM\R-Soft").Trim(); }
        }

        public string RSoftAppSettingsFileName
        {
            get { return _ini.GetValue("RSoft", "AppSettingsFileName", "appsettings.json").Trim(); }
        }

        public string RSoftUiExeRelativePath
        {
            get { return _ini.GetValue("RSoft", "UiExeRelativePath", @"Services\RSoft.UI.exe").Trim(); }
        }

        public string RSoftLauncherArgsTemplate
        {
            get { return _ini.GetValue("RSoft", "LauncherArgsTemplate", "/a=install /s={system} /r=false /d=false").Trim(); }
        }

        public string[] RSoftServices
        {
            get
            {
                string raw = _ini.GetValue("RSoft", "Services", "NM SOFT,NM UPDATER");
                string[] parts = raw.Split(new char[] { ',' }, StringSplitOptions.RemoveEmptyEntries);
                for (int i = 0; i < parts.Length; i++) parts[i] = parts[i].Trim();
                return parts;
            }
        }

        public string DefaultIikoPin
        {
            get { return _ini.GetValue("RSoftIikoDefaults", "IikoPin", "12344321"); }
        }

        public string RKeeperXmlInterfaceKey
        {
            get { return _ini.GetValue("RSoftRKeeperDefaults", "XmlInterfaceKey", "XmlInerface").Trim(); }
        }

        public string DefaultRKeeperXmlInterfaceUrl
        {
            get { return _ini.GetValue("RSoftRKeeperDefaults", "XmlInterfaceUrl", "https://127.0.0.1:80/rk7api/v0/xmlinterface.xml").Trim(); }
        }

        public string DefaultRKeeperUserLogin
        {
            get { return _ini.GetValue("RSoftRKeeperDefaults", "UserLogin", "Netmonet"); }
        }

        public string DefaultRKeeperUserPassword
        {
            get { return _ini.GetValue("RSoftRKeeperDefaults", "UserPassword", "Netmonet"); }
        }

        public string IikoFrontExePath
        {
            get { return _ini.GetValue("Iiko", "FrontExePath", @"C:\Program Files\iiko\iikoRMS\Front.Net\iikoFront.Net.exe").Trim(); }
        }

        public string IikoPluginsDir
        {
            get { return _ini.GetValue("Iiko", "PluginsDir", @"C:\Program Files\iiko\iikoRMS\Front.Net\Plugins").Trim(); }
        }

        public string IikoPluginVersion
        {
            get { return _ini.GetValue("Iiko", "PluginVersion", "1.0.1.8").Trim(); }
        }

        public string IikoPluginUrlTemplate
        {
            get { return _ini.GetValue("Iiko", "PluginUrlTemplate", "https://rkeeper-bucket.storage.yandexcloud.net/IikoPluginWebServer/{version}/WebServer.Netmonet.{version}.V{previewVersion}.zip").Trim(); }
        }

        public string IikoPluginFolderTemplate
        {
            get { return _ini.GetValue("Iiko", "PluginFolderTemplate", "WebServer.Netmonet.{version}.V{previewVersion}").Trim(); }
        }

        public string IikoPluginAppSettingsFileName
        {
            get { return _ini.GetValue("Iiko", "PluginAppSettingsFileName", "appsettings.json").Trim(); }
        }

        public int DefaultPort
        {
            get { return _ini.GetInt("Network", "DefaultPort", 8042); }
        }

        public bool ReserveUrlAcl
        {
            get { return _ini.GetBool("Network", "ReserveUrlAcl", true); }
        }

        public bool CreateFirewallRule
        {
            get { return _ini.GetBool("Network", "CreateFirewallRule", true); }
        }

        public string FirewallRuleNameTemplate
        {
            get { return _ini.GetValue("Network", "FirewallRuleNameTemplate", "Netmonet Port {port}").Trim(); }
        }

        public string DefaultQrSize
        {
            get { return _ini.GetValue("IikoPluginDefaults", "QrSize", "small").Trim(); }
        }

        public string DefaultQrCorrection
        {
            get { return _ini.GetValue("IikoPluginDefaults", "QrCorrection", "low").Trim(); }
        }

        public bool DefaultUseGroupCode
        {
            get { return _ini.GetBool("IikoPluginDefaults", "UseGroupCode", false); }
        }

        public bool DefaultQrPayEnabled
        {
            get { return _ini.GetBool("IikoPluginDefaults", "QrPayEnabled", false); }
        }

        public bool DefaultPrecheckEnabled
        {
            get { return _ini.GetBool("IikoPluginDefaults", "PrecheckEnabled", false); }
        }

        public bool DefaultFiscalChequeEnabled
        {
            get { return _ini.GetBool("IikoPluginDefaults", "FiscalChequeEnabled", false); }
        }

        public string TaskName
        {
            get { return _ini.GetValue("TaskScheduler", "TaskName", "Netmonet_Restart_RSoft").Trim(); }
        }

        public string TaskDefaultTime
        {
            get { return _ini.GetValue("TaskScheduler", "DefaultTime", "04:00").Trim(); }
        }

        public string TaskScheduleType
        {
            get { return _ini.GetValue("TaskScheduler", "ScheduleType", "DAILY").Trim(); }
        }

        public string TaskRestartScriptName
        {
            get { return _ini.GetValue("TaskScheduler", "RestartScriptName", "restart_rsoft.cmd").Trim(); }
        }

        public List<IniSectionEntry> GetWin7x64Components()
        {
            return _ini.GetSectionEntries("Win7x64");
        }

        public List<IniSectionEntry> GetWin7x32Components()
        {
            return _ini.GetSectionEntries("Win7x32");
        }

        #endregion

        #region iiko Version Resolution

        public string BuildIikoPluginUrl(string version, string previewVersion)
        {
            return IikoPluginUrlTemplate
                .Replace("{version}", version)
                .Replace("{previewVersion}", previewVersion);
        }

        public string BuildIikoPluginFolderName(string version, string previewVersion)
        {
            return IikoPluginFolderTemplate
                .Replace("{version}", version)
                .Replace("{previewVersion}", previewVersion);
        }

        public List<string> GetAvailablePreviewVersions()
        {
            List<string> result = new List<string>();
            List<IniSectionEntry> rules = _ini.GetSectionEntries("IikoPluginVersions");
            for (int i = 0; i < rules.Count; i++)
            {
                string val = rules[i].Value == null ? "" : rules[i].Value.Trim();
                int pipeIdx = val.IndexOf('|');
                string preview = pipeIdx > 0 ? val.Substring(pipeIdx + 1).Trim() : val;
                if (string.IsNullOrEmpty(preview)) continue;

                bool exists = false;
                for (int j = 0; j < result.Count; j++)
                {
                    if (string.Equals(result[j], preview, StringComparison.OrdinalIgnoreCase))
                    {
                        exists = true;
                        break;
                    }
                }
                if (!exists) result.Add(preview);
            }
            return result;
        }

        public bool ResolveIikoPluginForFileVersion(
            string rawFileVersion,
            out string pluginVersion,
            out string previewVersion,
            out string normalizedVersion)
        {
            pluginVersion = IikoPluginVersion;
            previewVersion = "";
            normalizedVersion = "";

            if (string.IsNullOrEmpty(rawFileVersion))
                return false;

            int[] verParts = ParseNormalizedIikoVersion(rawFileVersion);
            if (verParts == null)
                return false;

            normalizedVersion = verParts[0] + "." + verParts[1] + "." + verParts[2];

            List<IniSectionEntry> rules = _ini.GetSectionEntries("IikoPluginVersions");
            for (int i = 0; i < rules.Count; i++)
            {
                string range = rules[i].Key.Trim();
                string value = rules[i].Value.Trim();

                if (MatchesVersionRange(verParts, range))
                {
                    int pipeIdx = value.IndexOf('|');
                    if (pipeIdx > 0)
                    {
                        pluginVersion = value.Substring(0, pipeIdx).Trim();
                        previewVersion = value.Substring(pipeIdx + 1).Trim();
                    }
                    else
                    {
                        pluginVersion = IikoPluginVersion;
                        previewVersion = value;
                    }
                    return true;
                }
            }

            return false;
        }

        /// <summary>
        /// Normalizes iiko version strings like 9.1.6012.0 -> [9, 1, 6] and 9.1.7017.0 -> [9, 1, 7],
        /// while also handling 9.1.6.0 -> [9, 1, 6].
        /// </summary>
        public static int[] ParseNormalizedIikoVersion(string rawVersion)
        {
            if (string.IsNullOrEmpty(rawVersion)) return null;

            string cleaned = rawVersion.Trim();
            int dash = cleaned.IndexOf('-');
            if (dash > 0) cleaned = cleaned.Substring(0, dash);
            int space = cleaned.IndexOf(' ');
            if (space > 0) cleaned = cleaned.Substring(0, space);

            string[] tokens = cleaned.Split('.');
            if (tokens.Length < 2) return null;

            int major, minor, build = 0;
            if (!int.TryParse(tokens[0], out major)) return null;
            if (!int.TryParse(tokens[1], out minor)) return null;
            if (tokens.Length >= 3)
            {
                if (!int.TryParse(tokens[2], out build)) build = 0;
            }

            // In iiko Front builds, 9.1.6xxx.0 represents marketing release 9.1.6
            if (build >= 1000 && build <= 9999)
            {
                build = build / 1000;
            }

            return new int[] { major, minor, build };
        }

        private static bool MatchesVersionRange(int[] version, string range)
        {
            if (string.IsNullOrEmpty(range)) return false;

            int dashIdx = range.IndexOf('-');
            string minStr;
            string maxStr;

            if (dashIdx >= 0)
            {
                minStr = range.Substring(0, dashIdx).Trim();
                maxStr = range.Substring(dashIdx + 1).Trim();
            }
            else
            {
                minStr = range.Trim();
                maxStr = range.Trim();
            }

            int[] minBound = ParseBound(minStr, false);
            int[] maxBound = ParseBound(maxStr, true);
            if (minBound == null || maxBound == null) return false;

            return CompareTuple(version, minBound) >= 0 && CompareTuple(version, maxBound) <= 0;
        }

        private static int[] ParseBound(string boundStr, bool isUpperBound)
        {
            if (boundStr == "*" || string.IsNullOrEmpty(boundStr))
            {
                return isUpperBound
                    ? new int[] { int.MaxValue, int.MaxValue, int.MaxValue }
                    : new int[] { 0, 0, 0 };
            }

            string[] parts = boundStr.Split('.');
            int[] res = new int[3];
            for (int i = 0; i < 3; i++)
            {
                if (i < parts.Length)
                {
                    string p = parts[i].Trim();
                    if (p == "*")
                    {
                        res[i] = isUpperBound ? int.MaxValue : 0;
                    }
                    else
                    {
                        int n;
                        if (!int.TryParse(p, out n)) return null;
                        res[i] = n;
                    }
                }
                else
                {
                    res[i] = isUpperBound ? int.MaxValue : 0;
                }
            }
            return res;
        }

        private static int CompareTuple(int[] a, int[] b)
        {
            for (int i = 0; i < 3; i++)
            {
                if (a[i] < b[i]) return -1;
                if (a[i] > b[i]) return 1;
            }
            return 0;
        }

        #endregion
    }
}
