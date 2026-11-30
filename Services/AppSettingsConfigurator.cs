using System;
using System.IO;
using System.Text;
using NetmonetInstaller.Models;

namespace NetmonetInstaller.Services
{
    public class InstallOptions
    {
        public bool IsIiko; // true = iiko, false = rkeeper

        // R-Soft common
        public string MrcToken;

        // R-Soft iiko
        public string IikoPin;

        // R-Soft rkeeper
        public string XmlInterfaceUrl;
        public string UserLogin;
        public string UserPassword;

        // iiko plugin
        public string PluginVersion;
        public string PreviewVersion;
        public string DefaultCode;
        public string DefaultWpid;
        public string QrSize;
        public string QrCorrection;
        public bool UseGroupCode;
        public bool QrPayEnabled;
        public bool PrecheckEnabled;
        public bool FiscalChequeEnabled;

        // Network & Scheduler
        public int Port;
        public bool ReservePort;
        public bool CreateScheduledTask;
        public string ScheduledTaskTime;
    }

    public static class AppSettingsConfigurator
    {
        private const string DefaultIikoPluginJsonTemplate = @"{
  ""Port"": 8042,
  ""PrecheckQrCode"": {
    ""Enabled"": false,
    ""DefaultCode"": """",
    ""DefaultWpid"": """",
    ""NetmonetHeader"": ""\u041F\u043E\u0431\u043B\u0430\u0433\u043E\u0434\u0430\u0440\u0438\u0442\u044C\n\u0447\u0435\u0440\u0435\u0437 \u041D\u0435\u0442\u043C\u043E\u043D\u0435\u0442"",
    ""QrPayHeader"": ""\u041E\u043F\u043B\u0430\u0442\u0438\u0442\u044C \u0437\u0430\u043A\u0430\u0437\n\u0438 \u043F\u043E\u0431\u043B\u0430\u0433\u043E\u0434\u0430\u0440\u0438\u0442\u044C\n\u0447\u0435\u0440\u0435\u0437 \u041D\u0435\u0442\u043C\u043E\u043D\u0435\u0442"",
    ""ServiceName"": null,
    ""Url"": ""https://netmonet.co/tip/"",
    ""Line1"": ""\u041D\u0430\u0432\u0435\u0434\u0438\u0442\u0435 \u043A\u0430\u043C\u0435\u0440\u0443 \u043D\u0430 QR-\u043A\u043E\u0434"",
    ""Line2Template"": ""\u0438\u043B\u0438 \u0432\u0432\u0435\u0434\u0438\u0442\u0435 {0} \u043D\u0430 netmonet.co"",
    ""QrSize"": ""small"",
    ""QrCorrection"": ""low"",
    ""UseGroupCode"": false,
    ""QrPayEnabled"": false,
    ""UseGrouping"": false,
    ""StaffCode"": null,
    ""ShowStaffQr"": false,
    ""StaffHeader"": null,
    ""Groups"": []
  },
  ""FiscalChequeQrCode"": {
    ""Enabled"": false,
    ""DefaultCode"": """",
    ""DefaultWpid"": """",
    ""NetmonetHeader"": ""\u041F\u043E\u0431\u043B\u0430\u0433\u043E\u0434\u0430\u0440\u0438\u0442\u044C\n\u0447\u0435\u0440\u0435\u0437 \u041D\u0435\u0442\u043C\u043E\u043D\u0435\u0442"",
    ""QrPayHeader"": ""\u041E\u043F\u043B\u0430\u0442\u0438\u0442\u044C \u0437\u0430\u043A\u0430\u0437\n\u0438 \u043F\u043E\u0431\u043B\u0430\u0433\u043E\u0434\u0430\u0440\u0438\u0442\u044C\n\u0447\u0435\u0440\u0435\u0437 \u041D\u0435\u0442\u043C\u043E\u043D\u0435\u0442"",
    ""ServiceName"": null,
    ""Url"": ""https://netmonet.co/tip/"",
    ""Line1"": ""\u041D\u0430\u0432\u0435\u0434\u0438\u0442\u0435 \u043A\u0430\u043C\u0435\u0440\u0443 \u043D\u0430 QR-\u043A\u043E\u0434"",
    ""Line2Template"": ""\u0438\u043B\u0438 \u0432\u0432\u0435\u0434\u0438\u0442\u0435 {0} \u043D\u0430 netmonet.co"",
    ""QrSize"": ""small"",
    ""QrCorrection"": ""low"",
    ""UseGroupCode"": false,
    ""QrPayEnabled"": false,
    ""UseGrouping"": false,
    ""StaffCode"": null,
    ""ShowStaffQr"": false,
    ""StaffHeader"": null,
    ""Groups"": []
  }
}";

        public static void ConfigureRSoftAppSettings(SettingsManager settings, InstallOptions options, Logger logger)
        {
            string dir = settings.RSoftInstallDir;
            if (!Directory.Exists(dir))
                throw new DirectoryNotFoundException("Директория R-Soft не найдена: " + dir);

            string filePath = Path.Combine(dir, settings.RSoftAppSettingsFileName);
            JsonObject root;

            if (File.Exists(filePath))
            {
                string raw = File.ReadAllText(filePath, Encoding.UTF8);
                root = JsonNode.Parse(raw) as JsonObject;
                if (root == null) root = new JsonObject();
                logger.Info("Редактирование существующего файла R-Soft: " + filePath);
            }
            else
            {
                root = new JsonObject();
                logger.Warn("Файл R-Soft appsettings.json не найден, будет создан новый: " + filePath);
            }

            root.SetRecursiveOrAddAtRoot("MrcToken", JsonValue.FromString(options.MrcToken ?? ""));

            if (options.IsIiko)
            {
                string pin = string.IsNullOrEmpty(options.IikoPin) ? settings.DefaultIikoPin : options.IikoPin;
                root.SetRecursiveOrAddAtRoot("IikoPin", JsonValue.FromString(pin));
                logger.Info("Записаны параметры R-Soft для iiko (MrcToken, IikoPin).");
            }
            else
            {
                string xmlKey = settings.RKeeperXmlInterfaceKey;
                string xmlUrl = string.IsNullOrEmpty(options.XmlInterfaceUrl)
                    ? settings.DefaultRKeeperXmlInterfaceUrl
                    : options.XmlInterfaceUrl;
                string login = string.IsNullOrEmpty(options.UserLogin)
                    ? settings.DefaultRKeeperUserLogin
                    : options.UserLogin;
                string password = string.IsNullOrEmpty(options.UserPassword)
                    ? settings.DefaultRKeeperUserPassword
                    : options.UserPassword;

                root.SetRecursiveOrAddAtRoot(xmlKey, JsonValue.FromString(xmlUrl));
                root.SetRecursiveOrAddAtRoot("UserLogin", JsonValue.FromString(login));
                root.SetRecursiveOrAddAtRoot("UserPassword", JsonValue.FromString(password));
                logger.Info("Записаны параметры R-Soft для R-Keeper 7 (MrcToken, " + xmlKey + ", UserLogin, UserPassword).");
            }

            File.WriteAllText(filePath, root.ToJsonString(true) + Environment.NewLine, new UTF8Encoding(false));
            logger.Info("Файл успешно сохранен: " + filePath);
        }

        public static string LocateIikoPluginFolder(SettingsManager settings, string pluginVersion, string previewVersion)
        {
            string expectedName = settings.BuildIikoPluginFolderName(pluginVersion, previewVersion);
            return Path.Combine(settings.IikoPluginsDir, expectedName);
        }

        public static void ConfigureIikoPluginAppSettings(
            SettingsManager settings,
            string pluginFolder,
            InstallOptions options,
            Logger logger)
        {
            if (!Directory.Exists(pluginFolder))
                throw new DirectoryNotFoundException("Директория плагина iiko не найдена: " + pluginFolder);

            string filePath = Path.Combine(pluginFolder, settings.IikoPluginAppSettingsFileName);
            if (!File.Exists(filePath))
            {
                // Fallback: search inside plugin folder in case archive has an extra subfolder
                string[] found = Directory.GetFiles(pluginFolder, settings.IikoPluginAppSettingsFileName, SearchOption.AllDirectories);
                if (found.Length > 0)
                    filePath = found[0];
            }

            JsonObject root;
            if (File.Exists(filePath))
            {
                string raw = File.ReadAllText(filePath, Encoding.UTF8);
                root = JsonNode.Parse(raw) as JsonObject;
                if (root == null)
                    root = JsonNode.Parse(DefaultIikoPluginJsonTemplate) as JsonObject;
                logger.Info("Редактирование конфигурации плагина iiko: " + filePath);
            }
            else
            {
                root = JsonNode.Parse(DefaultIikoPluginJsonTemplate) as JsonObject;
                logger.Warn("appsettings.json плагина не найден, создается из шаблона: " + filePath);
            }

            int port = options.Port > 0 ? options.Port : settings.DefaultPort;
            root.Set("Port", JsonValue.FromLong(port));

            JsonObject precheck = root.GetOrCreateObject("PrecheckQrCode");
            ApplyQrSection(precheck, options, options.PrecheckEnabled);

            JsonObject fiscal = root.GetOrCreateObject("FiscalChequeQrCode");
            ApplyQrSection(fiscal, options, options.FiscalChequeEnabled);

            File.WriteAllText(filePath, root.ToJsonString(true) + Environment.NewLine, new UTF8Encoding(false));
            logger.Info(string.Format(
                "Конфигурация плагина iiko сохранена: Port={0}, DefaultCode={1}, DefaultWpid={2}, QrSize={3}, QrCorrection={4}, UseGroupCode={5}, QrPayEnabled={6}",
                port,
                options.DefaultCode ?? "",
                options.DefaultWpid ?? "",
                options.QrSize ?? "small",
                options.QrCorrection ?? "low",
                options.UseGroupCode,
                options.QrPayEnabled));
        }

        private static void ApplyQrSection(JsonObject section, InstallOptions options, bool enabled)
        {
            section.Set("Enabled", JsonValue.FromBool(enabled));

            string code = options.DefaultCode;
            if (string.IsNullOrEmpty(code))
            {
                JsonValue existingCode = section.Get("DefaultCode") as JsonValue;
                if (existingCode != null && !string.IsNullOrEmpty(existingCode.AsString()))
                    code = existingCode.AsString();
            }

            string wpid = options.DefaultWpid;
            if (string.IsNullOrEmpty(wpid))
            {
                JsonValue existingWpid = section.Get("DefaultWpid") as JsonValue;
                if (existingWpid != null && !string.IsNullOrEmpty(existingWpid.AsString()))
                    wpid = existingWpid.AsString();
            }

            section.Set("DefaultCode", JsonValue.FromString(code ?? ""));
            section.Set("DefaultWpid", JsonValue.FromString(wpid ?? ""));
            section.Set("QrSize", JsonValue.FromString(string.IsNullOrEmpty(options.QrSize) ? "small" : options.QrSize));
            section.Set("QrCorrection", JsonValue.FromString(string.IsNullOrEmpty(options.QrCorrection) ? "low" : options.QrCorrection));
            section.Set("UseGroupCode", JsonValue.FromBool(options.UseGroupCode));
            section.Set("QrPayEnabled", JsonValue.FromBool(options.QrPayEnabled));
        }

        public static void TryReadExistingCodeAndWpid(
            string pluginFolder,
            string appSettingsFileName,
            ref string defaultCode,
            ref string defaultWpid)
        {
            try
            {
                if (!Directory.Exists(pluginFolder)) return;
                string filePath = Path.Combine(pluginFolder, appSettingsFileName);
                if (!File.Exists(filePath))
                {
                    string[] found = Directory.GetFiles(pluginFolder, appSettingsFileName, SearchOption.AllDirectories);
                    if (found.Length == 0) return;
                    filePath = found[0];
                }

                JsonObject root = JsonNode.Parse(File.ReadAllText(filePath, Encoding.UTF8)) as JsonObject;
                if (root == null) return;

                string[] sections = new string[] { "PrecheckQrCode", "FiscalChequeQrCode" };
                for (int i = 0; i < sections.Length; i++)
                {
                    JsonObject sec = root.Get(sections[i]) as JsonObject;
                    if (sec == null) continue;

                    if (string.IsNullOrEmpty(defaultCode))
                    {
                        JsonValue c = sec.Get("DefaultCode") as JsonValue;
                        if (c != null && !string.IsNullOrEmpty(c.AsString()))
                            defaultCode = c.AsString();
                    }
                    if (string.IsNullOrEmpty(defaultWpid))
                    {
                        JsonValue w = sec.Get("DefaultWpid") as JsonValue;
                        if (w != null && !string.IsNullOrEmpty(w.AsString()))
                            defaultWpid = w.AsString();
                    }
                }
            }
            catch
            {
            }
        }
    }
}
