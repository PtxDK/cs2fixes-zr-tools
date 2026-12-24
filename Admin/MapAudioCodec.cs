using System.Buffers.Binary;
using System.Text;

namespace Nvm.ZRTools;

public static class MapAudioCodec
{
    public const uint VolumeHash = 0xBD6054E9;

    public static uint SoundHash(string name)
    {
        byte[] bytes = Encoding.UTF8.GetBytes(name);
        uint h = 0x53524332 ^ (uint)bytes.Length;
        int i = 0;
        unchecked
        {
            while (i + 4 <= bytes.Length)
            {
                uint k = BinaryPrimitives.ReadUInt32LittleEndian(bytes.AsSpan(i));
                k *= 0x5bd1e995;
                k ^= k >> 24;
                k *= 0x5bd1e995;
                h *= 0x5bd1e995;
                h ^= k;
                i += 4;
            }
            int remaining = bytes.Length - i;
            if (remaining >= 3)
                h ^= (uint)bytes[i + 2] << 16;
            if (remaining >= 2)
                h ^= (uint)bytes[i + 1] << 8;
            if (remaining >= 1)
            {
                h ^= bytes[i];
                h *= 0x5bd1e995;
            }
            h ^= h >> 13;
            h *= 0x5bd1e995;
            h ^= h >> 15;
            return h;
        }
    }

    // SoS packed parameters are hash:uint32, type:byte, size:uint16, then payload.
    // Unknown well-formed fields are copied verbatim; malformed layouts remain untouched.
    public static byte[]? Limit(byte[] original, float cap)
    {
        if (!float.IsFinite(cap) || cap < 0 || cap > 1 || original.Length > 65524)
            return null;
        int offset = 0,
            volume = -1;
        while (offset < original.Length)
        {
            if (original.Length - offset < 7)
                return null;
            int size = BinaryPrimitives.ReadUInt16LittleEndian(original.AsSpan(offset + 5));
            if (size > original.Length - offset - 7)
                return null;
            if (BinaryPrimitives.ReadUInt32LittleEndian(original.AsSpan(offset)) == VolumeHash)
            {
                if (volume >= 0 || original[offset + 4] != 8 || size != 4)
                    return null;
                float value = BinaryPrimitives.ReadSingleLittleEndian(original.AsSpan(offset + 7));
                if (!float.IsFinite(value) || value < 0)
                    return null;
                volume = offset + 7;
                if (value <= cap)
                {
                    offset += 7 + size;
                    continue;
                }
            }
            offset += 7 + size;
        }
        if (volume >= 0)
        {
            float value = BinaryPrimitives.ReadSingleLittleEndian(original.AsSpan(volume));
            if (value <= cap)
                return original;
            var result = (byte[])original.Clone();
            BinaryPrimitives.WriteSingleLittleEndian(result.AsSpan(volume), cap);
            return result;
        }
        var appended = new byte[original.Length + 11];
        original.CopyTo(appended, 0);
        BinaryPrimitives.WriteUInt32LittleEndian(appended.AsSpan(original.Length), VolumeHash);
        appended[original.Length + 4] = 8;
        BinaryPrimitives.WriteUInt16LittleEndian(appended.AsSpan(original.Length + 5), 4);
        BinaryPrimitives.WriteSingleLittleEndian(appended.AsSpan(original.Length + 7), cap);
        return appended;
    }
}
