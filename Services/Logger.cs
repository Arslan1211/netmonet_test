using System;
using System.IO;
using System.Text;

namespace NetmonetInstaller.Services
{
    public class Logger
    {
        private readonly object _sync = new object();
        private string _logFilePath;
        private readonly Action<string> _uiCallback;

        public string LogFilePath
        {
            get { return _logFilePath; }
        }

        public Logger(string logsDirectory, Action<string> uiCallback)
        {
            _uiCallback = uiCallback;
            InitLogFile(logsDirectory);
        }

        public void InitLogFile(string logsDirectory)
        {
            lock (_sync)
            {
                try
                {
                    if (string.IsNullOrEmpty(logsDirectory))
                        logsDirectory = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "logs");
                    else if (!Path.IsPathRooted(logsDirectory))
                        logsDirectory = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, logsDirectory);

                    if (!Directory.Exists(logsDirectory))
                        Directory.CreateDirectory(logsDirectory);

                    string fileName = "install_" + DateTime.Now.ToString("yyyyMMdd_HHmmss") + ".log";
                    _logFilePath = Path.Combine(logsDirectory, fileName);
                }
                catch
                {
                    _logFilePath = null;
                }
            }
        }

        public void Info(string message)
        {
            Write("INFO", message);
        }

        public void Warn(string message)
        {
            Write("WARN", message);
        }

        public void Error(string message)
        {
            Write("ERROR", message);
        }

        public void Error(string message, Exception ex)
        {
            Write("ERROR", message + ": " + ex.Message + Environment.NewLine + ex.StackTrace);
        }

        private void Write(string level, string message)
        {
            string line = string.Format("[{0}] [{1}] {2}",
                DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss"),
                level,
                message);

            lock (_sync)
            {
                if (!string.IsNullOrEmpty(_logFilePath))
                {
                    try
                    {
                        File.AppendAllText(_logFilePath, line + Environment.NewLine, Encoding.UTF8);
                    }
                    catch
                    {
                        // Ignore file write errors so logging never crashes installer
                    }
                }
            }

            if (_uiCallback != null)
            {
                try
                {
                    _uiCallback(line);
                }
                catch
                {
                }
            }
        }
    }
}
