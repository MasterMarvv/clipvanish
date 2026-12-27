using System.Buffers.Binary;

namespace ClipVanish.Core;

/// <summary>Builds the CF_DIB clipboard format: a BITMAPINFOHEADER followed by bottom-up pixel rows.</summary>
public static class DibEncoder
{
    private const int HeaderSize = 40;
    private const int PixelsPerMeterAt96Dpi = 3780;

    /// <param name="bgr">Top-down rows with 24 bits per pixel.</param>
    /// <param name="stride">Distance between two source rows in bytes.</param>
    public static byte[] FromBgr24(ReadOnlySpan<byte> bgr, int width, int height, int stride)
    {
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(width);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(height);
        int rowBytes = checked(width * 3);
        ArgumentOutOfRangeException.ThrowIfLessThan(stride, rowBytes);

        int targetStride = (rowBytes + 3) & ~3;
        int imageSize = checked(targetStride * height);
        var dib = new byte[checked(HeaderSize + imageSize)];

        Span<byte> header = dib.AsSpan(0, HeaderSize);
        BinaryPrimitives.WriteInt32LittleEndian(header, HeaderSize);
        BinaryPrimitives.WriteInt32LittleEndian(header[4..], width);
        BinaryPrimitives.WriteInt32LittleEndian(header[8..], height);
        BinaryPrimitives.WriteInt16LittleEndian(header[12..], 1);
        BinaryPrimitives.WriteInt16LittleEndian(header[14..], 24);
        BinaryPrimitives.WriteInt32LittleEndian(header[20..], imageSize);
        BinaryPrimitives.WriteInt32LittleEndian(header[24..], PixelsPerMeterAt96Dpi);
        BinaryPrimitives.WriteInt32LittleEndian(header[28..], PixelsPerMeterAt96Dpi);

        for (int y = 0; y < height; y++)
            bgr.Slice(y * stride, rowBytes).CopyTo(dib.AsSpan(HeaderSize + (height - 1 - y) * targetStride));
        return dib;
    }
}
