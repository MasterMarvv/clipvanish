using System.Buffers.Binary;

namespace ClipVanish.Core;

/// <summary>
/// Goes to the clipboard next to the image. It proves that the content is ours before anything is
/// deleted, and lets a restarted ClipVanish finish the job of one that crashed.
/// </summary>
public readonly record struct ClipMarker(Guid Id, DateTimeOffset Expires, TimeSpan Lifetime)
{
    public const string FormatName = "ClipVanish.Marker.v1";
    private const int Size = 16 + 8 + 8;

    public static ClipMarker Create(DateTimeOffset now, TimeSpan lifetime) => new(Guid.NewGuid(), now + lifetime, lifetime);

    /// <summary>Never more than the lifetime, even if the system clock was changed.</summary>
    public TimeSpan Left(DateTimeOffset now)
    {
        TimeSpan left = Expires - now;
        return left < TimeSpan.Zero || left > Lifetime ? TimeSpan.Zero : left;
    }

    public byte[] ToBytes()
    {
        var bytes = new byte[Size];
        Id.TryWriteBytes(bytes);
        BinaryPrimitives.WriteInt64LittleEndian(bytes.AsSpan(16), Expires.ToUnixTimeMilliseconds());
        BinaryPrimitives.WriteInt64LittleEndian(bytes.AsSpan(24), (long)Lifetime.TotalMilliseconds);
        return bytes;
    }

    /// <summary>The system may hand back a larger block than was stored, so extra bytes are fine.</summary>
    public static bool TryRead(ReadOnlySpan<byte> bytes, out ClipMarker marker)
    {
        marker = default;
        if (bytes.Length < Size) return false;
        long expires = BinaryPrimitives.ReadInt64LittleEndian(bytes[16..]);
        long lifetime = BinaryPrimitives.ReadInt64LittleEndian(bytes[24..]);
        if (lifetime is < 0 or > AppSettings.MaxSeconds * 1000L) return false;
        if (expires < 0 || expires > DateTimeOffset.MaxValue.ToUnixTimeMilliseconds()) return false;
        marker = new ClipMarker(new Guid(bytes[..16]), DateTimeOffset.FromUnixTimeMilliseconds(expires),
            TimeSpan.FromMilliseconds(lifetime));
        return true;
    }
}
