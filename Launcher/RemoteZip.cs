using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Net;
using System.Text;
using System.Threading;

namespace Arena.Launcher
{
    public sealed class ZipEntry
    {
        public string Name;
        public uint Crc;
        public long PackedSize;
        public long Size;
        public int Method;
        public long Offset;
        /// <summary>Where the next entry begins.</summary>
        public long End;
    }

    /// <summary>
    /// A zip on a web server, read a piece at a time. The list of its files is at the end, with the size and the
    /// checksum of each one: that is enough to know which ones are different, so the release stays a normal zip.
    /// </summary>
    public sealed class RemoteZip
    {
        private const int EndRecordSize = 22;
        private const int MaxCommentSize = 65535;
        private const uint EndRecordMark = 0x06054b50;
        private const uint EntryMark = 0x02014b50;
        private const uint LocalMark = 0x04034b50;
        private const int Stored = 0;
        private const int Deflated = 8;
        /// <summary>Asking for a few unneeded bytes is faster than another request.</summary>
        private const long MaxGap = 131072;
        private const int Attempts = 4;
        private const int TimeoutMilliseconds = 20000;
        private const int CheckTimeoutMilliseconds = 6000;

        private sealed class Piece
        {
            public long Start;
            public long End;
            public readonly List<ZipEntry> Entries = new List<ZipEntry>();
        }

        private readonly string _address;
        private readonly long _length;

        private RemoteZip(string address, long length)
        {
            _address = address;
            _length = length;
        }

        public List<ZipEntry> Entries { get; private set; }

        public static string ReadText(string address)
        {
            HttpWebRequest request = CreateRequest(address);
            request.Timeout = CheckTimeoutMilliseconds;
            request.ReadWriteTimeout = CheckTimeoutMilliseconds;
            request.Accept = "application/vnd.github+json";
            using (WebResponse response = request.GetResponse())
            using (var reader = new StreamReader(response.GetResponseStream(), Encoding.UTF8))
                return reader.ReadToEnd();
        }

        public static RemoteZip Open(string address)
        {
            long length;
            using (HttpWebResponse response = Ask(address, 0, 1)) length = LengthOf(response);
            var zip = new RemoteZip(address, length);
            zip.Entries = zip.ReadEntries();
            return zip;
        }

        public long SizeOf(IEnumerable<ZipEntry> entries)
        {
            return Pieces(entries).Sum(piece => piece.End - piece.Start);
        }

        /// <summary>Writes the files inside the folder and checks them.</summary>
        /// <param name="report">Receives the bytes read so far. Returns false to stop.</param>
        public void Download(IEnumerable<ZipEntry> entries, string folder, Func<long, bool> report)
        {
            string temporary = Path.Combine(folder, "pezzo.tmp");
            long done = 0;
            foreach (Piece piece in Pieces(entries))
            {
                long before = done;
                using (var file = new FileStream(temporary, FileMode.Create, FileAccess.ReadWrite))
                {
                    Fetch(piece.Start, piece.End, file, received =>
                    {
                        if (!report(before + received)) throw new OperationCanceledException();
                    });
                    foreach (ZipEntry entry in piece.Entries) Unpack(file, piece.Start, entry, folder);
                }
                done += piece.End - piece.Start;
            }
            File.Delete(temporary);
        }

        private List<ZipEntry> ReadEntries()
        {
            long tailStart = Math.Max(0, _length - EndRecordSize - MaxCommentSize);
            byte[] tail = FetchBytes(tailStart, _length);
            int mark = tail.Length - EndRecordSize;
            while (mark >= 0 && BitConverter.ToUInt32(tail, mark) != EndRecordMark) mark--;
            if (mark < 0) throw new InvalidDataException("il file non è uno zip");

            int count = BitConverter.ToUInt16(tail, mark + 10);
            long size = BitConverter.ToUInt32(tail, mark + 12);
            long start = BitConverter.ToUInt32(tail, mark + 16);
            // Files above 4 GB use another format, which this game does not need.
            if (count == 0xFFFF || start == 0xFFFFFFFF || start + size > _length) throw new InvalidDataException("zip non riconosciuto");

            byte[] list = start >= tailStart
                ? tail.Skip((int)(start - tailStart)).Take((int)size).ToArray()
                : FetchBytes(start, start + size);
            var entries = new List<ZipEntry>();
            int position = 0;
            for (int index = 0; index < count; index++)
            {
                if (position + 46 > list.Length || BitConverter.ToUInt32(list, position) != EntryMark) throw new InvalidDataException("elenco dello zip rovinato");
                int nameLength = BitConverter.ToUInt16(list, position + 28);
                if (position + 46 + nameLength > list.Length) throw new InvalidDataException("elenco dello zip rovinato");
                var entry = new ZipEntry
                {
                    Method = BitConverter.ToUInt16(list, position + 10),
                    Crc = BitConverter.ToUInt32(list, position + 16),
                    PackedSize = BitConverter.ToUInt32(list, position + 20),
                    Size = BitConverter.ToUInt32(list, position + 24),
                    Offset = BitConverter.ToUInt32(list, position + 42),
                    Name = Encoding.UTF8.GetString(list, position + 46, nameLength)
                };
                position += 46 + nameLength + BitConverter.ToUInt16(list, position + 30) + BitConverter.ToUInt16(list, position + 32);
                entries.Add(entry);
            }

            entries = entries.OrderBy(entry => entry.Offset).ToList();
            for (int index = 0; index < entries.Count; index++)
                entries[index].End = index + 1 < entries.Count ? entries[index + 1].Offset : start;

            List<ZipEntry> files = entries.Where(entry => !entry.Name.EndsWith("/")).ToList();
            foreach (ZipEntry entry in files) Check(entry);
            return files;
        }

        /// <summary>A name must not lead outside the folder of the game.</summary>
        private static void Check(ZipEntry entry)
        {
            bool isSafe = entry.Name.Length > 0 && entry.Name.IndexOfAny(new[] { '\\', ':', '\0' }) < 0
                && entry.Name.Split('/').All(part => part.Length > 0 && part != "." && part != "..");
            bool isKnown = entry.Method == Stored || entry.Method == Deflated;
            if (!isSafe || !isKnown || entry.End <= entry.Offset || entry.Offset + entry.PackedSize > entry.End)
                throw new InvalidDataException("file non ammesso nello zip: " + entry.Name);
        }

        private static List<Piece> Pieces(IEnumerable<ZipEntry> entries)
        {
            var pieces = new List<Piece>();
            foreach (ZipEntry entry in entries.OrderBy(item => item.Offset))
            {
                Piece last = pieces.LastOrDefault();
                if (last == null || entry.Offset - last.End > MaxGap)
                {
                    last = new Piece { Start = entry.Offset };
                    pieces.Add(last);
                }
                last.End = entry.End;
                last.Entries.Add(entry);
            }
            return pieces;
        }

        private static void Unpack(FileStream piece, long pieceStart, ZipEntry entry, string folder)
        {
            var header = new byte[30];
            piece.Position = entry.Offset - pieceStart;
            if (piece.Read(header, 0, header.Length) != header.Length || BitConverter.ToUInt32(header, 0) != LocalMark)
                throw new InvalidDataException("file rovinato: " + entry.Name);
            piece.Position += BitConverter.ToUInt16(header, 26) + BitConverter.ToUInt16(header, 28);

            string target = Path.Combine(folder, entry.Name.Replace('/', Path.DirectorySeparatorChar));
            Directory.CreateDirectory(Path.GetDirectoryName(target));
            uint crc = 0;
            long written = 0;
            var buffer = new byte[81920];
            using (Stream content = entry.Method == Deflated
                ? new DeflateStream(piece, CompressionMode.Decompress, true)
                : (Stream)new Slice(piece, entry.PackedSize))
            using (FileStream file = File.Create(target))
            {
                int read;
                while (written <= entry.Size && (read = content.Read(buffer, 0, buffer.Length)) > 0)
                {
                    crc = Crc32.Add(crc, buffer, read);
                    written += read;
                    file.Write(buffer, 0, read);
                }
            }
            if (written != entry.Size || crc != entry.Crc) throw new InvalidDataException("file rovinato: " + entry.Name);
        }

        private byte[] FetchBytes(long start, long end)
        {
            using (var memory = new MemoryStream())
            {
                Fetch(start, end, memory, received => { });
                return memory.ToArray();
            }
        }

        /// <summary>If the connection drops it goes on from the last byte.</summary>
        private void Fetch(long start, long end, Stream target, Action<long> report)
        {
            long received = 0;
            var buffer = new byte[81920];
            for (int attempt = 1; received < end - start; attempt++)
            {
                try
                {
                    using (HttpWebResponse response = Ask(_address, start + received, end))
                    {
                        // The file was replaced meanwhile.
                        if (LengthOf(response) != _length) throw new InvalidDataException("la release è cambiata durante lo scaricamento");
                        using (Stream stream = response.GetResponseStream())
                        {
                            int read;
                            while (received < end - start && (read = stream.Read(buffer, 0, (int)Math.Min(buffer.Length, end - start - received))) > 0)
                            {
                                target.Write(buffer, 0, read);
                                received += read;
                                report(received);
                                attempt = 1;
                            }
                        }
                    }
                }
                catch (Exception error)
                {
                    if (!(error is WebException || (error is IOException && !(error is InvalidDataException))) || attempt >= Attempts) throw;
                }
                if (received >= end - start) return;
                if (attempt >= Attempts) throw new IOException("scaricamento interrotto");
                Thread.Sleep(1000 * attempt);
            }
        }

        /// <summary>GitHub sends to another address, valid for a few minutes: it is asked again every time.</summary>
        private static HttpWebResponse Ask(string address, long start, long end)
        {
            for (int hop = 0; hop < 5; hop++)
            {
                HttpWebRequest request = CreateRequest(address);
                request.AllowAutoRedirect = false;
                request.AddRange(start, end - 1);
                var response = (HttpWebResponse)request.GetResponse();
                if (response.StatusCode == HttpStatusCode.PartialContent) return response;

                string next = response.Headers[HttpResponseHeader.Location];
                int status = (int)response.StatusCode;
                response.Close();
                if (status < 300 || status >= 400 || next == null) throw new InvalidDataException("il server non invia parti di un file");
                var target = new Uri(new Uri(address), next);
                if (new Uri(address).Scheme == Uri.UriSchemeHttps && target.Scheme != Uri.UriSchemeHttps)
                    throw new InvalidDataException("indirizzo non protetto");
                address = target.AbsoluteUri;
            }
            throw new InvalidDataException("troppi rinvii");
        }

        private static HttpWebRequest CreateRequest(string address)
        {
            var request = (HttpWebRequest)WebRequest.Create(address);
            request.UserAgent = "Arena-Launcher";
            request.Timeout = TimeoutMilliseconds;
            request.ReadWriteTimeout = TimeoutMilliseconds;
            return request;
        }

        private static long LengthOf(HttpWebResponse response)
        {
            string range = response.Headers[HttpResponseHeader.ContentRange] ?? "";
            long length;
            if (!long.TryParse(range.Substring(range.LastIndexOf('/') + 1), out length)) throw new InvalidDataException("lunghezza del file sconosciuta");
            return length;
        }

        /// <summary>The next bytes of a stream, up to a limit.</summary>
        private sealed class Slice : Stream
        {
            private readonly Stream _source;
            private long _left;

            public Slice(Stream source, long length)
            {
                _source = source;
                _left = length;
            }

            public override bool CanRead { get { return true; } }
            public override bool CanSeek { get { return false; } }
            public override bool CanWrite { get { return false; } }
            public override long Length { get { throw new NotSupportedException(); } }
            public override long Position { get { throw new NotSupportedException(); } set { throw new NotSupportedException(); } }

            public override int Read(byte[] buffer, int offset, int count)
            {
                int read = _source.Read(buffer, offset, (int)Math.Min(count, _left));
                _left -= read;
                return read;
            }

            public override void Flush() { }
            public override long Seek(long offset, SeekOrigin origin) { throw new NotSupportedException(); }
            public override void SetLength(long value) { throw new NotSupportedException(); }
            public override void Write(byte[] buffer, int offset, int count) { throw new NotSupportedException(); }
        }
    }

    /// <summary>The checksum of zip files.</summary>
    public static class Crc32
    {
        private static readonly uint[] Table = CreateTable();

        /// <param name="crc">0, or the result for the bytes before these.</param>
        public static uint Add(uint crc, byte[] data, int count)
        {
            crc = ~crc;
            for (int index = 0; index < count; index++) crc = Table[(crc ^ data[index]) & 0xFF] ^ (crc >> 8);
            return ~crc;
        }

        public static uint OfFile(string path)
        {
            uint crc = 0;
            var buffer = new byte[1 << 20];
            using (FileStream file = File.OpenRead(path))
            {
                int read;
                while ((read = file.Read(buffer, 0, buffer.Length)) > 0) crc = Add(crc, buffer, read);
            }
            return crc;
        }

        private static uint[] CreateTable()
        {
            var table = new uint[256];
            for (uint index = 0; index < 256; index++)
            {
                uint value = index;
                for (int bit = 0; bit < 8; bit++) value = (value & 1) != 0 ? 0xEDB88320 ^ (value >> 1) : value >> 1;
                table[index] = value;
            }
            return table;
        }
    }
}
