using System.Buffers.Binary;
using Nvm.ZRTools;

public static class MapAudioTests
{
    public static void Run(Action<bool, string> check)
    {
        byte[] Volume(float value)
        {
            var bytes = new byte[11];
            BinaryPrimitives.WriteUInt32LittleEndian(bytes, MapAudioCodec.VolumeHash);
            bytes[4] = 8;
            bytes[5] = 4;
            BinaryPrimitives.WriteSingleLittleEndian(bytes.AsSpan(7), value);
            return bytes;
        }
        check(
            MapAudioCodec.SoundHash("custom.dark_souls.sfx.metall_door.global") == 0x83F33B7F,
            "door hash matches previously observed Source 2 event"
        );
        var implicitValue = MapAudioCodec.Limit(Array.Empty<byte>(), .2f)!;
        check(
            implicitValue.Length == 11
                && BinaryPrimitives.ReadSingleLittleEndian(implicitValue.AsSpan(7)) == .2f,
            "implicit loud event receives explicit volume cap"
        );
        var loud = Volume(5);
        var limited = MapAudioCodec.Limit(loud, .2f)!;
        check(
            BinaryPrimitives.ReadSingleLittleEndian(limited.AsSpan(7)) == .2f
                && BinaryPrimitives.ReadSingleLittleEndian(loud.AsSpan(7)) == 5,
            "explicit volume capped without mutating input"
        );
        var quiet = Volume(.1f);
        check(ReferenceEquals(quiet, MapAudioCodec.Limit(quiet, .2f)), "already quiet sound is never raised");
        var position = new byte[19];
        position[0] = 42;
        position[4] = 10;
        position[5] = 12;
        for (int i = 7; i < 19; i++)
            position[i] = (byte)i;
        var combined = position.Concat(loud).ToArray();
        var result = MapAudioCodec.Limit(combined, .2f)!;
        check(
            result.AsSpan(0, 19).SequenceEqual(position)
                && BinaryPrimitives.ReadSingleLittleEndian(result.AsSpan(26)) == .2f,
            "position and unknown fields survive volume edit"
        );
        check(
            MapAudioCodec.Limit(position, .2f)!.AsSpan(0, 19).SequenceEqual(position),
            "volume appended without discarding position"
        );
        check(
            MapAudioCodec.Limit(new byte[] { 1, 2, 3 }, .2f) == null,
            "truncated parameter header left unchanged"
        );
        var invalid = Volume(1);
        invalid[5] = 9;
        check(MapAudioCodec.Limit(invalid, .2f) == null, "overlong parameter rejected");
        check(
            MapAudioCodec.Limit(Volume(float.NaN), .2f) == null
                && MapAudioCodec.Limit(Volume(float.PositiveInfinity), .2f) == null,
            "nonfinite wire volumes rejected"
        );
        check(
            MapAudioCodec.Limit(Volume(1).Concat(Volume(2)).ToArray(), .2f) == null,
            "duplicate volume fields rejected"
        );
        check(
            MapAudioCodec.Limit(Array.Empty<byte>(), -1) == null
                && MapAudioCodec.Limit(Array.Empty<byte>(), 2) == null,
            "unsafe cap values rejected"
        );
        var wrong = Volume(1);
        wrong[4] = 10;
        check(MapAudioCodec.Limit(wrong, .2f) == null, "wrong volume parameter type rejected");
        check(
            MapAudioCodec.Limit(Array.Empty<byte>(), 0)!.AsSpan(7).SequenceEqual(new byte[4]),
            "zero cap supports explicit mute"
        );
    }
}
