using System;
using System.IO;
using System.Text;

namespace Arena.Core
{
    /// <summary>A message from the network that does not follow the protocol.</summary>
    public sealed class InvalidPacketException : Exception
    {
        public InvalidPacketException(string message, Exception cause = null) : base(message, cause)
        {
        }
    }

    /// <summary>Builds one network message.</summary>
    public sealed class PacketWriter
    {
        private readonly MemoryStream _stream = new MemoryStream();
        private readonly BinaryWriter _writer;

        public PacketWriter() => _writer = new BinaryWriter(_stream, Encoding.UTF8);

        public PacketWriter Byte(int value)
        {
            _writer.Write(checked((byte)value));
            return this;
        }

        public PacketWriter Bool(bool value)
        {
            _writer.Write(value);
            return this;
        }

        public PacketWriter Int(int value)
        {
            _writer.Write(value);
            return this;
        }

        public PacketWriter Float(float value)
        {
            _writer.Write(value);
            return this;
        }

        /// <summary>Null is sent as an empty text.</summary>
        public PacketWriter Text(string value)
        {
            _writer.Write(value ?? "");
            return this;
        }

        public byte[] ToArray() => _stream.ToArray();
    }

    /// <summary>
    /// Reads one network message. The sender may be faulty or hostile, so anything
    /// malformed becomes an <see cref="InvalidPacketException"/>.
    /// </summary>
    public sealed class PacketReader
    {
        private readonly BinaryReader _reader;

        public PacketReader(byte[] data) => _reader = new BinaryReader(new MemoryStream(data), Encoding.UTF8);

        public int Byte() => Read(reader => (int)reader.ReadByte());

        public bool Bool() => Read(reader => reader.ReadBoolean());

        public int Int() => Read(reader => reader.ReadInt32());

        public float Float()
        {
            float value = Read(reader => reader.ReadSingle());
            if (float.IsNaN(value) || float.IsInfinity(value)) throw new InvalidPacketException("numero non valido");
            return value;
        }

        public string Text() => Read(reader => reader.ReadString());

        public T Enum<T>() where T : Enum
        {
            object value = System.Enum.ToObject(typeof(T), Byte());
            if (!System.Enum.IsDefined(typeof(T), value)) throw new InvalidPacketException($"{typeof(T).Name} sconosciuto: {value}");
            return (T)value;
        }

        private T Read<T>(Func<BinaryReader, T> read)
        {
            try
            {
                return read(_reader);
            }
            catch (Exception error) when (error is IOException || error is FormatException || error is ArgumentException)
            {
                throw new InvalidPacketException("messaggio incompleto", error);
            }
        }
    }
}
