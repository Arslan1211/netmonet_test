using System;
using System.IO;
using System.Net;
using System.Net.Cache;
using System.Runtime.InteropServices;
using System.Text;

namespace NetmonetInstaller.Services
{
    public class DownloadProgressEventArgs : EventArgs
    {
        public long BytesReceived;
        public long TotalBytes;
        public int Percentage;

        public DownloadProgressEventArgs(long received, long total)
        {
            BytesReceived = received;
            TotalBytes = total;
            Percentage = total > 0 ? (int)Math.Min(100, (received * 100L) / total) : -1;
        }
    }

    public static class FileDownloader
    {
        private static bool _tlsConfigured;

        public static void EnsureTlsSupport()
        {
            if (_tlsConfigured) return;
            _tlsConfigured = true;
            try
            {
                // Tls12 (3072) | Tls11 (768) | Tls (192)
                ServicePointManager.SecurityProtocol = (SecurityProtocolType)(3072 | 768 | 192);
            }
            catch
            {
                try
                {
                    ServicePointManager.SecurityProtocol = (SecurityProtocolType)3072;
                }
                catch
                {
                    try
                    {
                        ServicePointManager.SecurityProtocol = SecurityProtocolType.Tls;
                    }
                    catch
                    {
                    }
                }
            }
        }

        public static string DownloadString(string url, int timeoutSeconds, Logger logger)
        {
            EnsureTlsSupport();
            try
            {
                HttpWebRequest req = (HttpWebRequest)WebRequest.Create(url);
                req.Method = "GET";
                req.Timeout = timeoutSeconds * 1000;
                req.ReadWriteTimeout = timeoutSeconds * 1000;
                req.UserAgent = "NetmonetInstaller/1.0";
                req.AllowAutoRedirect = true;
                req.CachePolicy = new RequestCachePolicy(RequestCacheLevel.BypassCache);
                req.Headers.Add("Cache-Control", "no-cache");

                using (HttpWebResponse resp = (HttpWebResponse)req.GetResponse())
                using (Stream stream = resp.GetResponseStream())
                using (StreamReader reader = new StreamReader(stream, Encoding.UTF8))
                {
                    return reader.ReadToEnd();
                }
            }
            catch (Exception ex)
            {
                if (logger != null)
                    logger.Warn("HttpWebRequest string download failed (" + ex.Message + "), trying WinHTTP fallback...");

                byte[] bytes = WinHttpDownloadToMemory(url, timeoutSeconds * 1000);
                return Encoding.UTF8.GetString(bytes);
            }
        }

        public static void DownloadFile(
            string url,
            string destinationPath,
            Logger logger,
            Action<DownloadProgressEventArgs> progressCallback,
            Func<bool> isCancelled)
        {
            string dir = Path.GetDirectoryName(destinationPath);
            if (!string.IsNullOrEmpty(dir) && !Directory.Exists(dir))
                Directory.CreateDirectory(dir);

            string tempPath = destinationPath + ".part";
            if (File.Exists(tempPath)) File.Delete(tempPath);

            EnsureTlsSupport();

            try
            {
                DownloadFileViaWebRequest(url, tempPath, progressCallback, isCancelled);
            }
            catch (OperationCanceledException)
            {
                if (File.Exists(tempPath)) File.Delete(tempPath);
                throw;
            }
            catch (Exception ex)
            {
                if (File.Exists(tempPath)) File.Delete(tempPath);
                if (logger != null)
                    logger.Warn("HttpWebRequest download failed (" + ex.Message + "), switching to WinHTTP (TLS 1.2)...");

                try
                {
                    WinHttpDownloadToFile(url, tempPath, 60000, progressCallback, isCancelled);
                }
                catch
                {
                    if (File.Exists(tempPath)) File.Delete(tempPath);
                    throw;
                }
            }

            if (File.Exists(destinationPath))
                File.Delete(destinationPath);
            File.Move(tempPath, destinationPath);
        }

        private static void DownloadFileViaWebRequest(
            string url,
            string tempPath,
            Action<DownloadProgressEventArgs> progressCallback,
            Func<bool> isCancelled)
        {
            HttpWebRequest req = (HttpWebRequest)WebRequest.Create(url);
            req.Method = "GET";
            req.Timeout = 30000;
            req.ReadWriteTimeout = 60000;
            req.UserAgent = "NetmonetInstaller/1.0";
            req.AllowAutoRedirect = true;

            using (HttpWebResponse resp = (HttpWebResponse)req.GetResponse())
            using (Stream input = resp.GetResponseStream())
            using (FileStream output = new FileStream(tempPath, FileMode.Create, FileAccess.Write, FileShare.None))
            {
                long totalBytes = resp.ContentLength;
                byte[] buffer = new byte[65536];
                long totalRead = 0;
                int read;
                int lastPercent = -1;

                while ((read = input.Read(buffer, 0, buffer.Length)) > 0)
                {
                    if (isCancelled != null && isCancelled())
                        throw new OperationCanceledException("Download cancelled by user.");

                    output.Write(buffer, 0, read);
                    totalRead += read;

                    if (progressCallback != null)
                    {
                        int pct = totalBytes > 0 ? (int)Math.Min(100, (totalRead * 100L) / totalBytes) : -1;
                        if (pct != lastPercent || totalBytes <= 0)
                        {
                            lastPercent = pct;
                            progressCallback(new DownloadProgressEventArgs(totalRead, totalBytes));
                        }
                    }
                }
            }
        }

        #region WinHTTP Fallback for Windows 7 TLS 1.2

        private const uint WINHTTP_ACCESS_TYPE_DEFAULT_PROXY = 0;
        private const uint WINHTTP_FLAG_SECURE = 0x00800000;
        private const uint WINHTTP_OPTION_REDIRECT_POLICY = 88;
        private const uint WINHTTP_OPTION_REDIRECT_POLICY_ALWAYS = 2;
        private const uint WINHTTP_OPTION_SECURE_PROTOCOLS = 84;
        private const uint WINHTTP_FLAG_SECURE_PROTOCOL_TLS1 = 0x00000080;
        private const uint WINHTTP_FLAG_SECURE_PROTOCOL_TLS1_1 = 0x00000200;
        private const uint WINHTTP_FLAG_SECURE_PROTOCOL_TLS1_2 = 0x00000800;

        private const uint WINHTTP_QUERY_CONTENT_LENGTH = 5;
        private const uint WINHTTP_QUERY_STATUS_CODE = 19;
        private const uint WINHTTP_QUERY_FLAG_NUMBER = 0x20000000;

        [DllImport("winhttp.dll", CharSet = CharSet.Unicode, SetLastError = true)]
        private static extern IntPtr WinHttpOpen(
            string pwszUserAgent,
            uint dwAccessType,
            string pwszProxyName,
            string pwszProxyBypass,
            uint dwFlags);

        [DllImport("winhttp.dll", CharSet = CharSet.Unicode, SetLastError = true)]
        private static extern IntPtr WinHttpConnect(
            IntPtr hSession,
            string pswzServerName,
            ushort nServerPort,
            uint dwReserved);

        [DllImport("winhttp.dll", CharSet = CharSet.Unicode, SetLastError = true)]
        private static extern IntPtr WinHttpOpenRequest(
            IntPtr hConnect,
            string pwszVerb,
            string pwszObjectName,
            string pwszVersion,
            string pwszReferrer,
            IntPtr ppwszAcceptTypes,
            uint dwFlags);

        [DllImport("winhttp.dll", CharSet = CharSet.Unicode, SetLastError = true)]
        private static extern bool WinHttpSendRequest(
            IntPtr hRequest,
            string pwszHeaders,
            uint dwHeadersLength,
            IntPtr lpOptional,
            uint dwOptionalLength,
            uint dwTotalLength,
            IntPtr dwContext);

        [DllImport("winhttp.dll", SetLastError = true)]
        private static extern bool WinHttpReceiveResponse(
            IntPtr hRequest,
            IntPtr lpReserved);

        [DllImport("winhttp.dll", CharSet = CharSet.Unicode, SetLastError = true)]
        private static extern bool WinHttpQueryHeaders(
            IntPtr hRequest,
            uint dwInfoLevel,
            string pwszName,
            out uint lpBuffer,
            ref uint lpdwBufferLength,
            ref uint lpdwIndex);

        [DllImport("winhttp.dll", SetLastError = true)]
        private static extern bool WinHttpReadData(
            IntPtr hRequest,
            byte[] lpBuffer,
            uint dwNumberOfBytesToRead,
            out uint lpdwNumberOfBytesRead);

        [DllImport("winhttp.dll", SetLastError = true)]
        private static extern bool WinHttpSetOption(
            IntPtr hInternet,
            uint dwOption,
            ref uint lpBuffer,
            uint dwBufferLength);

        [DllImport("winhttp.dll", SetLastError = true)]
        private static extern bool WinHttpSetTimeouts(
            IntPtr hInternet,
            int nResolveTimeout,
            int nConnectTimeout,
            int nSendTimeout,
            int nReceiveTimeout);

        [DllImport("winhttp.dll", SetLastError = true)]
        private static extern bool WinHttpCloseHandle(IntPtr hInternet);

        private static byte[] WinHttpDownloadToMemory(string url, int timeoutMs)
        {
            using (MemoryStream ms = new MemoryStream())
            {
                WinHttpDownloadToStream(url, ms, timeoutMs, null, null);
                return ms.ToArray();
            }
        }

        private static void WinHttpDownloadToFile(
            string url,
            string filePath,
            int timeoutMs,
            Action<DownloadProgressEventArgs> progressCallback,
            Func<bool> isCancelled)
        {
            using (FileStream fs = new FileStream(filePath, FileMode.Create, FileAccess.Write, FileShare.None))
            {
                WinHttpDownloadToStream(url, fs, timeoutMs, progressCallback, isCancelled);
            }
        }

        private static void WinHttpDownloadToStream(
            string url,
            Stream output,
            int timeoutMs,
            Action<DownloadProgressEventArgs> progressCallback,
            Func<bool> isCancelled)
        {
            Uri uri = new Uri(url);
            bool isHttps = string.Equals(uri.Scheme, "https", StringComparison.OrdinalIgnoreCase);

            IntPtr hSession = IntPtr.Zero;
            IntPtr hConnect = IntPtr.Zero;
            IntPtr hRequest = IntPtr.Zero;

            try
            {
                hSession = WinHttpOpen("NetmonetInstaller/1.0", WINHTTP_ACCESS_TYPE_DEFAULT_PROXY, null, null, 0);
                if (hSession == IntPtr.Zero)
                    throw new IOException("WinHttpOpen failed with error " + Marshal.GetLastWin32Error());

                WinHttpSetTimeouts(hSession, timeoutMs, timeoutMs, timeoutMs, timeoutMs);

                uint protocols = WINHTTP_FLAG_SECURE_PROTOCOL_TLS1_2 | WINHTTP_FLAG_SECURE_PROTOCOL_TLS1_1 | WINHTTP_FLAG_SECURE_PROTOCOL_TLS1;
                WinHttpSetOption(hSession, WINHTTP_OPTION_SECURE_PROTOCOLS, ref protocols, 4);

                hConnect = WinHttpConnect(hSession, uri.Host, (ushort)uri.Port, 0);
                if (hConnect == IntPtr.Zero)
                    throw new IOException("WinHttpConnect failed with error " + Marshal.GetLastWin32Error());

                uint flags = isHttps ? WINHTTP_FLAG_SECURE : 0;
                hRequest = WinHttpOpenRequest(hConnect, "GET", uri.PathAndQuery, null, null, IntPtr.Zero, flags);
                if (hRequest == IntPtr.Zero)
                    throw new IOException("WinHttpOpenRequest failed with error " + Marshal.GetLastWin32Error());

                uint redirectAlways = WINHTTP_OPTION_REDIRECT_POLICY_ALWAYS;
                WinHttpSetOption(hRequest, WINHTTP_OPTION_REDIRECT_POLICY, ref redirectAlways, 4);

                if (!WinHttpSendRequest(hRequest, null, 0, IntPtr.Zero, 0, 0, IntPtr.Zero))
                    throw new IOException("WinHttpSendRequest failed with error " + Marshal.GetLastWin32Error());

                if (!WinHttpReceiveResponse(hRequest, IntPtr.Zero))
                    throw new IOException("WinHttpReceiveResponse failed with error " + Marshal.GetLastWin32Error());

                uint statusCode = 0;
                uint size = 4;
                uint index = 0;
                if (WinHttpQueryHeaders(hRequest, WINHTTP_QUERY_STATUS_CODE | WINHTTP_QUERY_FLAG_NUMBER, null, out statusCode, ref size, ref index))
                {
                    if (statusCode >= 400)
                        throw new WebException("HTTP error status " + statusCode + " for " + url);
                }

                long contentLength = -1;
                uint cl = 0;
                size = 4;
                index = 0;
                if (WinHttpQueryHeaders(hRequest, WINHTTP_QUERY_CONTENT_LENGTH | WINHTTP_QUERY_FLAG_NUMBER, null, out cl, ref size, ref index))
                {
                    contentLength = cl;
                }

                byte[] buffer = new byte[65536];
                long totalRead = 0;
                int lastPercent = -1;

                while (true)
                {
                    if (isCancelled != null && isCancelled())
                        throw new OperationCanceledException("Download cancelled by user.");

                    uint bytesRead;
                    if (!WinHttpReadData(hRequest, buffer, (uint)buffer.Length, out bytesRead))
                        throw new IOException("WinHttpReadData failed with error " + Marshal.GetLastWin32Error());

                    if (bytesRead == 0)
                        break;

                    output.Write(buffer, 0, (int)bytesRead);
                    totalRead += bytesRead;

                    if (progressCallback != null)
                    {
                        int pct = contentLength > 0 ? (int)Math.Min(100, (totalRead * 100L) / contentLength) : -1;
                        if (pct != lastPercent || contentLength <= 0)
                        {
                            lastPercent = pct;
                            progressCallback(new DownloadProgressEventArgs(totalRead, contentLength));
                        }
                    }
                }
            }
            finally
            {
                if (hRequest != IntPtr.Zero) WinHttpCloseHandle(hRequest);
                if (hConnect != IntPtr.Zero) WinHttpCloseHandle(hConnect);
                if (hSession != IntPtr.Zero) WinHttpCloseHandle(hSession);
            }
        }

        #endregion
    }
}
