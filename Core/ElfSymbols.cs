using System.Buffers.Binary;
using System.Text;

namespace Nvm.ZRTools;

internal static class ElfSymbols
{
    public static Dictionary<string, long> Read(byte[] data)
    {
        var span = data.AsSpan();
        if (
            data.Length < 64
            || !span[..6].SequenceEqual(new byte[] { 127, 69, 76, 70, 2, 1 })
            || BinaryPrimitives.ReadUInt16LittleEndian(span[18..]) != 62
        )
            throw new InvalidDataException("Expected Linux x64 ELF binary.");
        long U64(int p) => checked((long)BinaryPrimitives.ReadUInt64LittleEndian(data.AsSpan(p, 8)));
        int U32(int p) => checked((int)BinaryPrimitives.ReadUInt32LittleEndian(data.AsSpan(p, 4)));
        long sectionStart = U64(40);
        int sectionSize = BinaryPrimitives.ReadUInt16LittleEndian(span[58..]);
        int count = BinaryPrimitives.ReadUInt16LittleEndian(span[60..]);
        int Section(int i) => checked((int)(sectionStart + (long)i * sectionSize));
        var result = new Dictionary<string, long>(StringComparer.Ordinal);
        for (int i = 0; i < count; i++)
        {
            int sh = Section(i),
                type = U32(sh + 4);
            if (type != 2 && type != 11)
                continue;
            long offset = U64(sh + 24),
                size = U64(sh + 32),
                entrySize = U64(sh + 56);
            if (entrySize < 24)
                throw new InvalidDataException("Invalid ELF symbol entry size.");
            int strings = Section(U32(sh + 40));
            long stringStart = U64(strings + 24),
                stringSize = U64(strings + 32);
            for (long j = 0; j < size; j += entrySize)
            {
                int sym = checked((int)(offset + j));
                int nameOffset = U32(sym);
                if (
                    (data[sym + 4] & 15) != 2
                    || BinaryPrimitives.ReadUInt16LittleEndian(data.AsSpan(sym + 6, 2)) == 0
                    || nameOffset == 0
                )
                    continue;
                int start = checked((int)(stringStart + nameOffset));
                int end = Array.IndexOf(data, (byte)0, start, checked((int)(stringSize - nameOffset)));
                if (end < 0)
                    throw new InvalidDataException("Invalid ELF symbol name.");
                result[Encoding.UTF8.GetString(data, start, end - start)] = U64(sym + 8);
            }
        }
        return result;
    }
}
