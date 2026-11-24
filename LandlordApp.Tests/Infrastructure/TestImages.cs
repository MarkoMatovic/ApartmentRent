using System.Text;
using SkiaSharp;

namespace LandlordApp.Tests.Infrastructure;

/// <summary>Real images for upload tests, made in memory: plain ones, phone-like JPEGs with EXIF, and a TIFF.</summary>
public static class TestImages
{
    /// <summary>A picture whose left half is red and right half blue, so a turn or a flip can be seen.</summary>
    public static SKBitmap Halves(int width, int height)
    {
        var bitmap = new SKBitmap(width, height);
        using var canvas = new SKCanvas(bitmap);
        canvas.Clear(SKColors.Blue);
        using var red = new SKPaint { Color = SKColors.Red };
        canvas.DrawRect(0, 0, width / 2f, height, red);
        return bitmap;
    }

    public static byte[] Jpeg(int width = 16, int height = 16)
    {
        using var bitmap = Halves(width, height);
        return bitmap.Encode(SKEncodedImageFormat.Jpeg, 90).ToArray();
    }

    public static byte[] Png(int width = 16, int height = 16)
    {
        using var bitmap = Halves(width, height);
        return bitmap.Encode(SKEncodedImageFormat.Png, 100).ToArray();
    }

    /// <summary>
    /// A JPEG as a phone saves it: EXIF with the camera ("TestCam"), a GPS position (north, 44° 49')
    /// and an orientation (1 = upright, 6 = stored turned and to be shown turned 90° clockwise).
    /// </summary>
    public static byte[] PhoneJpeg(int width = 800, int height = 600, ushort orientation = 1)
    {
        var tiff = new List<byte>();
        void U16(int v) { tiff.Add((byte)v); tiff.Add((byte)(v >> 8)); }
        void U32(long v) { U16((int)(v & 0xFFFF)); U16((int)(v >> 16)); }

        // TIFF header, then IFD0 at 8 with Make, Orientation and the GPS IFD pointer.
        tiff.AddRange("II"u8.ToArray()); U16(42); U32(8);
        const int ifd0Entries = 3;
        var gpsIfd = 8 + 2 + ifd0Entries * 12 + 4;
        U16(ifd0Entries);
        U16(0x010F); U16(2); U32(4); tiff.AddRange("Cam\0"u8.ToArray());          // Make
        U16(0x0112); U16(3); U32(1); U16(orientation); U16(0);                     // Orientation
        U16(0x8825); U16(4); U32(1); U32(gpsIfd);                                   // GPS IFD
        U32(0);
        // GPS IFD: latitude ref "N" and latitude 44/1, 49/1, 0/1.
        const int gpsEntries = 2;
        var rationals = gpsIfd + 2 + gpsEntries * 12 + 4;
        U16(gpsEntries);
        U16(0x0001); U16(2); U32(2); tiff.AddRange("N\0\0\0"u8.ToArray());          // GPSLatitudeRef
        U16(0x0002); U16(5); U32(3); U32(rationals);                                // GPSLatitude
        U32(0);
        foreach (var degree in new[] { 44, 49, 0 }) { U32(degree); U32(1); }
        // The camera's name in full, as an extra marker that must not reach the stored file.
        tiff.AddRange(Encoding.ASCII.GetBytes("TestCam"));

        var app1 = new List<byte> { 0xFF, 0xE1 };
        var length = 2 + 6 + tiff.Count;
        app1.Add((byte)(length >> 8));
        app1.Add((byte)length);
        app1.AddRange("Exif\0\0"u8.ToArray());
        app1.AddRange(tiff);

        var jpeg = Jpeg(width, height);
        return jpeg.Take(2).Concat(app1).Concat(jpeg.Skip(2)).ToArray();
    }

    /// <summary>A valid 1×1 uncompressed TIFF: a format the site does not decode.</summary>
    public static byte[] Tiff()
    {
        var b = new List<byte>();
        void U16(int v) { b.Add((byte)v); b.Add((byte)(v >> 8)); }
        void U32(int v) { U16(v & 0xFFFF); U16(v >> 16); }
        void Entry(int tag, int type, int count, int value) { U16(tag); U16(type); U32(count); U32(value); }

        b.AddRange("II"u8.ToArray()); U16(42); U32(8);
        const int entries = 8;
        var pixel = 8 + 2 + entries * 12 + 4;
        U16(entries);
        Entry(0x0100, 3, 1, 1);      // ImageWidth
        Entry(0x0101, 3, 1, 1);      // ImageLength
        Entry(0x0102, 3, 1, 8);      // BitsPerSample
        Entry(0x0103, 3, 1, 1);      // Compression: none
        Entry(0x0106, 3, 1, 1);      // Photometric: black is zero
        Entry(0x0111, 4, 1, pixel);  // StripOffsets
        Entry(0x0116, 3, 1, 1);      // RowsPerStrip
        Entry(0x0117, 4, 1, 1);      // StripByteCounts
        U32(0);
        b.Add(0x80);
        return b.ToArray();
    }

    /// <summary>The format and size of encoded image bytes, read back.</summary>
    public static (SKEncodedImageFormat Format, int Width, int Height) Read(byte[] bytes)
    {
        using var codec = SKCodec.Create(SKData.CreateCopy(bytes)) ?? throw new InvalidOperationException("Not an image.");
        return (codec.EncodedFormat, codec.Info.Width, codec.Info.Height);
    }

    /// <summary>The colour at a point of encoded image bytes.</summary>
    public static SKColor PixelAt(byte[] bytes, int x, int y)
    {
        using var bitmap = SKBitmap.Decode(bytes);
        return bitmap.GetPixel(x, y);
    }

    /// <summary>True when the bytes still hold EXIF data or the camera's name.</summary>
    public static bool HasPhoneMetadata(byte[] bytes)
    {
        var text = Encoding.Latin1.GetString(bytes);
        return text.Contains("Exif") || text.Contains("TestCam");
    }
}
