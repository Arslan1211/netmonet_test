using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Text;

namespace NetmonetInstaller.Models
{
    public static class SimpleZipExtractor
    {
        private const uint EocdSignature = 0x06054B50;
        private const uint CentralDirSignature = 0x02014B50;
        private const uint LocalFileSignature = 0x04034B50;

        private class ZipEntryInfo
        {
            public string FileName;
            public ushort Flags;
            public ushort CompressionMethod;
            public uint CompressedSize;
            public uint UncompressedSize;
            public uint LocalHeaderOffset;
        }

        public static List<string> ListEntryNames(string zipPath)
        {
            using (FileStream fs = new FileStream(zipPath, FileMode.Open, FileAccess.Read, FileShare.Read))
            using (BinaryReader br = new BinaryReader(fs))
            {
                List<ZipEntryInfo> entries = ReadCentralDirectory(fs, br);
                List<string> names = new List<string>(entries.Count);
                for (int i = 0; i < entries.Count; i++)
                    names.Add(entries[i].FileName);
                return names;
            }
        }

        public static int ExtractToDirectory(string zipPath, string destinationDir, Action<int, int, string> progressCallback)
        {
            string fullDestDir = Path.GetFullPath(destinationDir);
            if (!fullDestDir.EndsWith(Path.DirectorySeparatorChar.ToString()))
                fullDestDir += Path.DirectorySeparatorChar;

            Directory.CreateDirectory(fullDestDir);

            int extractedCount = 0;
            using (FileStream fs = new FileStream(zipPath, FileMode.Open, FileAccess.Read, FileShare.Read))
            using (BinaryReader br = new BinaryReader(fs))
            {
                List<ZipEntryInfo> entries = ReadCentralDirectory(fs, br);
                int total = entries.Count;

                for (int i = 0; i < total; i++)
                {
                    ZipEntryInfo entry = entries[i];
                    string normalizedRel = entry.FileName.Replace('/', Path.DirectorySeparatorChar)
                                                         .Replace('\\', Path.DirectorySeparatorChar)
                                                         .TrimStart(Path.DirectorySeparatorChar);

                    if (string.IsNullOrEmpty(normalizedRel))
                        continue;

                    string targetPath = Path.GetFullPath(Path.Combine(fullDestDir, normalizedRel));
                    if (!targetPath.StartsWith(fullDestDir, StringComparison.OrdinalIgnoreCase))
                        throw new InvalidDataException("Unsafe ZIP entry path detected: " + entry.FileName);

                    if (entry.FileName.EndsWith("/") || entry.FileName.EndsWith("\\"))
                    {
                        Directory.CreateDirectory(targetPath);
                        continue;
                    }

                    string parentDir = Path.GetDirectoryName(targetPath);
                    if (!string.IsNullOrEmpty(parentDir) && !Directory.Exists(parentDir))
                        Directory.CreateDirectory(parentDir);

                    ExtractEntry(fs, br, entry, targetPath);
                    extractedCount++;

                    if (progressCallback != null)
                        progressCallback(i + 1, total, entry.FileName);
                }
            }

            return extractedCount;
        }

        private static List<ZipEntryInfo> ReadCentralDirectory(FileStream fs, BinaryReader br)
        {
            long eocdPos = FindEocdOffset(fs);
            if (eocdPos < 0)
                throw new InvalidDataException("Invalid ZIP archive: End of Central Directory not found.");

            fs.Seek(eocdPos + 4, SeekOrigin.Begin);
            br.ReadUInt16(); // disk number
            br.ReadUInt16(); // cd start disk
            br.ReadUInt16(); // entries on this disk
            ushort totalEntries = br.ReadUInt16();
            br.ReadUInt32(); // cd size
            uint cdOffset = br.ReadUInt32();

            fs.Seek(cdOffset, SeekOrigin.Begin);
            List<ZipEntryInfo> entries = new List<ZipEntryInfo>(totalEntries);

            for (int i = 0; i < totalEntries; i++)
            {
                uint sig = br.ReadUInt32();
                if (sig != CentralDirSignature)
                    throw new InvalidDataException("Invalid ZIP Central Directory entry signature.");

                br.ReadUInt16(); // version made by
                br.ReadUInt16(); // version needed
                ushort flags = br.ReadUInt16();
                ushort method = br.ReadUInt16();
                br.ReadUInt16(); // mod time
                br.ReadUInt16(); // mod date
                br.ReadUInt32(); // crc32
                uint compSize = br.ReadUInt32();
                uint uncompSize = br.ReadUInt32();
                ushort nameLen = br.ReadUInt16();
                ushort extraLen = br.ReadUInt16();
                ushort commentLen = br.ReadUInt16();
                br.ReadUInt16(); // disk start
                br.ReadUInt16(); // internal attrs
                br.ReadUInt32(); // external attrs
                uint localOffset = br.ReadUInt32();

                byte[] nameBytes = br.ReadBytes(nameLen);
                if (extraLen > 0) fs.Seek(extraLen, SeekOrigin.Current);
                if (commentLen > 0) fs.Seek(commentLen, SeekOrigin.Current);

                Encoding enc = (flags & 0x0800) != 0 ? Encoding.UTF8 : GetFallbackEncoding();
                string fileName = enc.GetString(nameBytes);

                ZipEntryInfo info = new ZipEntryInfo();
                info.FileName = fileName;
                info.Flags = flags;
                info.CompressionMethod = method;
                info.CompressedSize = compSize;
                info.UncompressedSize = uncompSize;
                info.LocalHeaderOffset = localOffset;
                entries.Add(info);
            }

            return entries;
        }

        private static Encoding GetFallbackEncoding()
        {
            try
            {
                return Encoding.GetEncoding(866);
            }
            catch
            {
                return Encoding.Default;
            }
        }

        private static long FindEocdOffset(FileStream fs)
        {
            long length = fs.Length;
            if (length < 22) return -1;

            int maxSearch = (int)Math.Min(length, 65535 + 22);
            byte[] buffer = new byte[maxSearch];
            fs.Seek(length - maxSearch, SeekOrigin.Begin);
            int read = fs.Read(buffer, 0, maxSearch);

            for (int i = read - 22; i >= 0; i--)
            {
                if (buffer[i] == 0x50 && buffer[i + 1] == 0x4B && buffer[i + 2] == 0x05 && buffer[i + 3] == 0x06)
                {
                    uint sig = BitConverter.ToUInt32(buffer, i);
                    if (sig == EocdSignature)
                        return (length - maxSearch) + i;
                }
            }
            return -1;
        }

        private static void ExtractEntry(FileStream fs, BinaryReader br, ZipEntryInfo entry, string targetPath)
        {
            fs.Seek(entry.LocalHeaderOffset, SeekOrigin.Begin);
            uint sig = br.ReadUInt32();
            if (sig != LocalFileSignature)
                throw new InvalidDataException("Invalid ZIP local file header for " + entry.FileName);

            fs.Seek(22, SeekOrigin.Current); // skip header fields up to filename length
            ushort nameLen = br.ReadUInt16();
            ushort extraLen = br.ReadUInt16();
            fs.Seek(nameLen + extraLen, SeekOrigin.Current);

            using (FileStream outStream = new FileStream(targetPath, FileMode.Create, FileAccess.Write, FileShare.None))
            {
                if (entry.CompressionMethod == 0)
                {
                    CopyBounded(fs, outStream, entry.CompressedSize);
                }
                else if (entry.CompressionMethod == 8)
                {
                    using (BoundedReadStream bounded = new BoundedReadStream(fs, entry.CompressedSize))
                    using (DeflateStream deflate = new DeflateStream(bounded, CompressionMode.Decompress, true))
                    {
                        CopyAll(deflate, outStream);
                    }
                }
                else
                {
                    throw new NotSupportedException("Unsupported ZIP compression method (" + entry.CompressionMethod + ") for " + entry.FileName);
                }
            }
        }

        private static void CopyBounded(Stream source, Stream dest, long bytesToCopy)
        {
            byte[] buffer = new byte[81920];
            long remaining = bytesToCopy;
            while (remaining > 0)
            {
                int toRead = (int)Math.Min(buffer.Length, remaining);
                int read = source.Read(buffer, 0, toRead);
                if (read <= 0) break;
                dest.Write(buffer, 0, read);
                remaining -= read;
            }
        }

        private static void CopyAll(Stream source, Stream dest)
        {
            byte[] buffer = new byte[81920];
            int read;
            while ((read = source.Read(buffer, 0, buffer.Length)) > 0)
            {
                dest.Write(buffer, 0, read);
            }
        }

        private class BoundedReadStream : Stream
        {
            private readonly Stream _inner;
            private long _remaining;

            public BoundedReadStream(Stream inner, long length)
            {
                _inner = inner;
                _remaining = length;
            }

            public override bool CanRead { get { return true; } }
            public override bool CanSeek { get { return false; } }
            public override bool CanWrite { get { return false; } }
            public override long Length { get { throw new NotSupportedException(); } }
            public override long Position
            {
                get { throw new NotSupportedException(); }
                set { throw new NotSupportedException(); }
            }

            public override int Read(byte[] buffer, int offset, int count)
            {
                if (_remaining <= 0) return 0;
                int toRead = (int)Math.Min(count, _remaining);
                int read = _inner.Read(buffer, offset, toRead);
                _remaining -= read;
                return read;
            }

            public override void Flush() { }
            public override long Seek(long offset, SeekOrigin origin) { throw new NotSupportedException(); }
            public override void SetLength(long value) { throw new NotSupportedException(); }
            public override void Write(byte[] buffer, int offset, int count) { throw new NotSupportedException(); }
        }
    }
}
