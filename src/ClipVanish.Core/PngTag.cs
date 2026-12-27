using System.Buffers.Binary;

namespace ClipVanish.Core;

/// <summary>
/// Notes in a PNG file that it was saved by this program. Only files with this note are ever
/// deleted, so a file that merely has a similar name is safe.
/// </summary>
public static class PngTag
{
    /// <summary>The note comes right after the signature (8 bytes) and the header chunk (25 bytes).</summary>
    private const int Position = 33;

    private static readonly byte[] Chunk = CreateChunk("tEXtSoftware\0ClipVanish"u8);

    public static byte[] AddTo(ReadOnlySpan<byte> png) => [.. png[..Position], .. Chunk, .. png[Position..]];

    public static bool IsIn(Stream png)
    {
        var start = new byte[Position + Chunk.Length];
        return png.ReadAtLeast(start, start.Length, throwOnEndOfStream: false) == start.Length
            && start.AsSpan(Position).SequenceEqual(Chunk);
    }

    private static byte[] CreateChunk(ReadOnlySpan<byte> typeAndData)
    {
        var chunk = new byte[typeAndData.Length + 8];
        BinaryPrimitives.WriteInt32BigEndian(chunk, typeAndData.Length - 4);
        typeAndData.CopyTo(chunk.AsSpan(4));
        BinaryPrimitives.WriteUInt32BigEndian(chunk.AsSpan(chunk.Length - 4), Crc32(typeAndData));
        return chunk;
    }

    private static uint Crc32(ReadOnlySpan<byte> data)
    {
        uint crc = uint.MaxValue;
        foreach (byte value in data)
        {
            crc ^= value;
            for (int bit = 0; bit < 8; bit++) crc = (crc >> 1) ^ ((crc & 1) * 0xEDB88320);
        }
        return ~crc;
    }
}
