using System;
using System.Diagnostics;
using System.IO;
using System.Runtime.InteropServices;
using System.Security.Principal;
using System.Text;
using Microsoft.Win32;

namespace NetmonetInstaller.Services
{
    public static class SystemHelper
    {
        [DllImport("kernel32.dll", SetLastError = true)]
        private static extern bool IsWow64Process(IntPtr hProcess, out bool wow64Process);

        public static bool IsOs64Bit()
        {
            if (IntPtr.Size == 8) return true;
            try
            {
                bool isWow64;
                if (IsWow64Process(Process.GetCurrentProcess().Handle, out isWow64))
                    return isWow64;
            }
            catch
            {
            }
            return false;
        }

        public static string GetOsDescription()
        {
            try
            {
                using (RegistryKey key = Registry.LocalMachine.OpenSubKey(@"SOFTWARE\Microsoft\Windows NT\CurrentVersion"))
                {
                    if (key != null)
                    {
                        string productName = key.GetValue("ProductName") as string ?? "Windows";
                        string csd = key.GetValue("CSDVersion") as string ?? "";
                        string build = key.GetValue("CurrentBuild") as string ?? "";
                        string arch = IsOs64Bit() ? "x64" : "x86";
                        return (productName + " " + csd + " (Build " + build + ", " + arch + ")").Replace("  ", " ").Trim();
                    }
                }
            }
            catch
            {
            }
            return Environment.OSVersion.VersionString + (IsOs64Bit() ? " (x64)" : " (x86)");
        }

        public static bool IsRegistryUninstallKeyPresent(string subKeyPath)
        {
            if (string.IsNullOrEmpty(subKeyPath)) return false;

            if (KeyExists(Registry.LocalMachine, subKeyPath))
                return true;

            // On 64-bit Windows, 32-bit installers write under SOFTWARE\WOW6432Node\...
            if (subKeyPath.StartsWith(@"SOFTWARE\", StringComparison.OrdinalIgnoreCase) &&
                subKeyPath.IndexOf(@"WOW6432Node\", StringComparison.OrdinalIgnoreCase) < 0)
            {
                string wowPath = @"SOFTWARE\WOW6432Node\" + subKeyPath.Substring(@"SOFTWARE\".Length);
                if (KeyExists(Registry.LocalMachine, wowPath))
                    return true;
            }

            if (KeyExists(Registry.CurrentUser, subKeyPath))
                return true;

            return false;
        }

        private static bool KeyExists(RegistryKey hive, string path)
        {
            try
            {
                using (RegistryKey k = hive.OpenSubKey(path))
                {
                    return k != null;
                }
            }
            catch
            {
                return false;
            }
        }

        public static string GetExeVersion(string exePath)
        {
            if (string.IsNullOrEmpty(exePath) || !File.Exists(exePath))
                return null;

            FileVersionInfo fvi = FileVersionInfo.GetVersionInfo(exePath);
            if (fvi.FileMajorPart > 0 || fvi.FileMinorPart > 0)
            {
                return string.Format("{0}.{1}.{2}.{3}",
                    fvi.FileMajorPart, fvi.FileMinorPart, fvi.FileBuildPart, fvi.FilePrivatePart);
            }
            if (!string.IsNullOrEmpty(fvi.FileVersion)) return fvi.FileVersion.Trim();
            if (!string.IsNullOrEmpty(fvi.ProductVersion)) return fvi.ProductVersion.Trim();
            return null;
        }

        public static int RunProcessAndWait(
            string fileName,
            string arguments,
            string workingDirectory,
            bool hidden,
            Logger logger)
        {
            if (logger != null)
                logger.Info("Запуск: \"" + fileName + "\" " + (arguments ?? ""));

            ProcessStartInfo psi = new ProcessStartInfo();
            psi.FileName = fileName;
            psi.Arguments = arguments ?? "";
            if (!string.IsNullOrEmpty(workingDirectory) && Directory.Exists(workingDirectory))
                psi.WorkingDirectory = workingDirectory;

            if (hidden)
            {
                psi.CreateNoWindow = true;
                psi.UseShellExecute = false;
                psi.WindowStyle = ProcessWindowStyle.Hidden;
                psi.RedirectStandardOutput = true;
                psi.RedirectStandardError = true;
            }
            else
            {
                psi.UseShellExecute = true;
            }

            using (Process proc = new Process())
            {
                proc.StartInfo = psi;
                StringBuilder outBuf = new StringBuilder();
                StringBuilder errBuf = new StringBuilder();

                if (hidden)
                {
                    proc.OutputDataReceived += delegate(object sender, DataReceivedEventArgs e)
                    {
                        if (!string.IsNullOrEmpty(e.Data)) outBuf.AppendLine(e.Data);
                    };
                    proc.ErrorDataReceived += delegate(object sender, DataReceivedEventArgs e)
                    {
                        if (!string.IsNullOrEmpty(e.Data)) errBuf.AppendLine(e.Data);
                    };
                }

                proc.Start();

                if (hidden)
                {
                    proc.BeginOutputReadLine();
                    proc.BeginErrorReadLine();
                }

                proc.WaitForExit();

                if (hidden)
                {
                    string stdOut = outBuf.ToString().Trim();
                    string stdErr = errBuf.ToString().Trim();
                    if (!string.IsNullOrEmpty(stdOut) && logger != null)
                        logger.Info("  [stdout] " + stdOut);
                    if (!string.IsNullOrEmpty(stdErr) && logger != null)
                        logger.Warn("  [stderr] " + stdErr);
                }

                if (logger != null)
                    logger.Info("Завершено с кодом выхода: " + proc.ExitCode);

                return proc.ExitCode;
            }
        }

        public static void LaunchDetached(string fileName, string arguments, string workingDirectory, Logger logger)
        {
            if (logger != null)
                logger.Info("Запуск приложения: \"" + fileName + "\" " + (arguments ?? ""));

            ProcessStartInfo psi = new ProcessStartInfo();
            psi.FileName = fileName;
            psi.Arguments = arguments ?? "";
            if (!string.IsNullOrEmpty(workingDirectory) && Directory.Exists(workingDirectory))
                psi.WorkingDirectory = workingDirectory;
            psi.UseShellExecute = true;

            Process.Start(psi);
        }

        public static int InstallPackageSilently(string packagePath, string exeSilentArgs, Logger logger)
        {
            string ext = Path.GetExtension(packagePath);
            if (string.Equals(ext, ".msu", StringComparison.OrdinalIgnoreCase))
            {
                string wusa = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.System), "wusa.exe");
                if (!File.Exists(wusa)) wusa = "wusa.exe";
                return RunProcessAndWait(wusa, "\"" + packagePath + "\" /quiet /norestart", Path.GetDirectoryName(packagePath), true, logger);
            }
            return RunProcessAndWait(packagePath, exeSilentArgs, Path.GetDirectoryName(packagePath), true, logger);
        }

        public static bool IsSuccessOrRebootExitCode(int exitCode, string packagePath, out string note)
        {
            note = null;
            if (exitCode == 0) return true;
            if (exitCode == 3010)
            {
                note = "Установка завершена успешно, требуется перезагрузка ОС (код 3010).";
                return true;
            }
            if (exitCode == 1638)
            {
                note = "Более новая версия уже установлена (код 1638).";
                return true;
            }
            if (string.Equals(Path.GetExtension(packagePath), ".msu", StringComparison.OrdinalIgnoreCase) && exitCode == 2359302)
            {
                note = "Обновление Windows (MSU) уже установлено на этом компьютере.";
                return true;
            }
            return false;
        }

        public static void ReservePort(
            int port,
            bool reserveUrlAcl,
            bool createFirewallRule,
            string firewallRuleNameTemplate,
            Logger logger)
        {
            if (port <= 0 || port > 65535)
                throw new ArgumentOutOfRangeException("port", "Некорректный номер порта: " + port);

            string netsh = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.System), "netsh.exe");
            if (!File.Exists(netsh)) netsh = "netsh.exe";

            if (reserveUrlAcl)
            {
                string url = "http://+:" + port + "/";
                string worldAccount = GetEveryoneAccountName();
                logger.Info("Резервирование URL ACL для " + url + " (пользователь: " + worldAccount + ")...");

                // Delete existing reservation if present (ignore non-zero if absent)
                RunProcessAndWait(netsh, "http delete urlacl url=" + url, null, true, logger);

                int rc = RunProcessAndWait(netsh,
                    "http add urlacl url=" + url + " user=\"" + worldAccount + "\"",
                    null, true, logger);

                if (rc != 0)
                    throw new InvalidOperationException("Не удалось зарезервировать URL ACL для порта " + port + " (код: " + rc + ").");

                logger.Info("Порт " + port + " успешно зарезервирован в HTTP.SYS (urlacl).");
            }

            if (createFirewallRule)
            {
                string ruleName = (string.IsNullOrEmpty(firewallRuleNameTemplate)
                    ? "Netmonet Port {port}"
                    : firewallRuleNameTemplate).Replace("{port}", port.ToString());

                logger.Info("Добавление правила брандмауэра Windows для TCP-порта " + port + "...");
                RunProcessAndWait(netsh,
                    "advfirewall firewall delete rule name=\"" + ruleName + "\"",
                    null, true, logger);

                int fwRc = RunProcessAndWait(netsh,
                    "advfirewall firewall add rule name=\"" + ruleName + "\" dir=in action=allow protocol=TCP localport=" + port,
                    null, true, logger);

                if (fwRc != 0)
                    logger.Warn("Предупреждение: не удалось добавить правило брандмауэра (код: " + fwRc + ").");
                else
                    logger.Info("Правило брандмауэра \"" + ruleName + "\" успешно создано.");
            }
        }

        private static string GetEveryoneAccountName()
        {
            try
            {
                SecurityIdentifier sid = new SecurityIdentifier(WellKnownSidType.WorldSid, null);
                NTAccount account = (NTAccount)sid.Translate(typeof(NTAccount));
                return account.Value;
            }
            catch
            {
                return "Everyone";
            }
        }

        public static void CreateRSoftRestartScheduledTask(
            string rsoftInstallDir,
            string restartScriptName,
            string taskName,
            string scheduleType,
            string timeHHmm,
            string[] services,
            Logger logger)
        {
            if (services == null || services.Length == 0)
                services = new string[] { "NM_SOFT", "NM_UPDATER" };

            if (!Directory.Exists(rsoftInstallDir))
                Directory.CreateDirectory(rsoftInstallDir);

            string scriptPath = Path.Combine(rsoftInstallDir,
                string.IsNullOrEmpty(restartScriptName) ? "restart_rsoft.cmd" : restartScriptName);

            StringBuilder cmd = new StringBuilder();
            cmd.AppendLine("@echo off");
            cmd.AppendLine("rem Auto-generated by NetmonetInstaller to restart R-Soft services");
            for (int i = services.Length - 1; i >= 0; i--)
            {
                cmd.AppendLine("net stop \"" + services[i] + "\" /y >nul 2>&1");
            }
            cmd.AppendLine("ping -n 4 127.0.0.1 >nul");
            for (int i = 0; i < services.Length; i++)
            {
                cmd.AppendLine("net start \"" + services[i] + "\" >nul 2>&1");
            }

            File.WriteAllText(scriptPath, cmd.ToString(), Encoding.ASCII);
            logger.Info("Создан скрипт перезапуска служб: " + scriptPath);

            string schtasks = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.System), "schtasks.exe");
            if (!File.Exists(schtasks)) schtasks = "schtasks.exe";

            string st = string.IsNullOrEmpty(timeHHmm) ? "04:00" : timeHHmm.Trim();
            string sc = string.IsNullOrEmpty(scheduleType) ? "DAILY" : scheduleType.Trim();
            string tn = string.IsNullOrEmpty(taskName) ? "Netmonet_Restart_RSoft" : taskName.Trim();

            string args = string.Format(
                "/Create /F /TN \"{0}\" /TR \"\\\"{1}\\\"\" /SC {2} /ST {3} /RU SYSTEM /RL HIGHEST",
                tn, scriptPath, sc, st);

            int rc = RunProcessAndWait(schtasks, args, null, true, logger);
            if (rc != 0)
                throw new InvalidOperationException("Не удалось создать задачу в планировщике задач (код: " + rc + ").");

            logger.Info("Задача \"" + tn + "\" (" + sc + " в " + st + ") успешно создана в планировщике задач.");
        }
    }
}
