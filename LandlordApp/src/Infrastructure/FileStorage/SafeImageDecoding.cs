using SkiaSharp;

namespace Lander.src.Infrastructure.FileStorage;

/// <summary>
/// How images that users upload are decoded (SkiaSharp, MIT licence). The format is found from the bytes,
/// not from the file name or the declared type, and only the formats the site accepts are decoded: anything
/// else (TIFF, HEIF, ICO, RAW...) fails as an unsupported image. Animated images are read as their first
/// frame, huge dimensions (a small file that expands to gigabytes of pixels) are refused before any pixel
/// is allocated, and the picture is turned upright from its EXIF orientation and converted to sRGB.
/// Nothing of the original file's metadata (EXIF with GPS, XMP, ICC) is carried into what is saved.
/// </summary>
public static class SafeImageDecoding
{
    /// <summary>40 megapixels: more than any phone photo, far less than a decompression bomb.</summary>
    public const long MaxPixels = 40_000_000;

    private static readonly HashSet<SKEncodedImageFormat> Accepted =
    [
        SKEncodedImageFormat.Jpeg, SKEncodedImageFormat.Png, SKEncodedImageFormat.Webp,
        SKEncodedImageFormat.Gif, SKEncodedImageFormat.Bmp,
    ];

    /// <summary>
    /// Decodes an uploaded image, upright. Throws <see cref="UnsupportedImageException"/>,
    /// <see cref="InvalidImageException"/> or <see cref="ImageTooLargeException"/>.
    /// </summary>
    public static SKBitmap Load(byte[] bytes)
    {
        using var data = SKData.CreateCopy(bytes);
        using var codec = SKCodec.Create(data) ?? throw new UnsupportedImageException();
        if (!Accepted.Contains(codec.EncodedFormat)) throw new UnsupportedImageException();

        var (width, height) = (codec.Info.Width, codec.Info.Height);
        if (width <= 0 || height <= 0) throw new InvalidImageException();
        if ((long)width * height > MaxPixels) throw new ImageTooLargeException(width, height);

        var info = new SKImageInfo(width, height, SKColorType.Rgba8888, SKAlphaType.Premul, SKColorSpace.CreateSrgb());
        var bitmap = new SKBitmap(info);
        // A truncated or damaged file is refused rather than saved half grey.
        if (codec.GetPixels(info, bitmap.GetPixels()) != SKCodecResult.Success)
        {
            bitmap.Dispose();
            throw new InvalidImageException();
        }
        return ImageProcessing.Upright(bitmap, codec.EncodedOrigin);
    }

    public static async Task<SKBitmap> LoadAsync(Stream stream, CancellationToken ct = default)
    {
        using var buffer = new MemoryStream();
        await stream.CopyToAsync(buffer, ct);
        return Load(buffer.ToArray());
    }
}

/// <summary>Resizing and encoding of decoded images.</summary>
public static class ImageProcessing
{
    private static readonly SKSamplingOptions Smooth = new(SKCubicResampler.Mitchell);

    /// <summary>Shrinks to fit inside <paramref name="maxWidth"/>×<paramref name="maxHeight"/>, keeping the shape; never enlarges.</summary>
    public static SKBitmap Fit(SKBitmap source, int maxWidth, int maxHeight)
    {
        var scale = Math.Min(1.0, Math.Min((double)maxWidth / source.Width, (double)maxHeight / source.Height));
        if (scale >= 1.0) return source.Copy();
        var width = Math.Max(1, (int)Math.Round(source.Width * scale));
        var height = Math.Max(1, (int)Math.Round(source.Height * scale));
        return Draw(source, width, height, new SKRect(0, 0, source.Width, source.Height));
    }

    /// <summary>Exactly <paramref name="width"/>×<paramref name="height"/>: scaled to cover, the overflow cut off evenly.</summary>
    public static SKBitmap Fill(SKBitmap source, int width, int height)
    {
        var scale = Math.Max((double)width / source.Width, (double)height / source.Height);
        var cropWidth = (float)(width / scale);
        var cropHeight = (float)(height / scale);
        var left = (source.Width - cropWidth) / 2f;
        var top = (source.Height - cropHeight) / 2f;
        return Draw(source, width, height, new SKRect(left, top, left + cropWidth, top + cropHeight));
    }

    public static byte[] Webp(SKBitmap bitmap, int quality) => Encode(bitmap, SKEncodedImageFormat.Webp, quality);

    public static byte[] Png(SKBitmap bitmap) => Encode(bitmap, SKEncodedImageFormat.Png, 100);

    public static byte[] Jpeg(SKBitmap bitmap, int quality) => Encode(bitmap, SKEncodedImageFormat.Jpeg, quality);

    /// <summary>Turns a photo upright from its EXIF orientation (phones store most photos sideways).</summary>
    internal static SKBitmap Upright(SKBitmap source, SKEncodedOrigin origin)
    {
        if (origin == SKEncodedOrigin.TopLeft) return source;
        var sideways = origin is SKEncodedOrigin.LeftTop or SKEncodedOrigin.RightTop
            or SKEncodedOrigin.RightBottom or SKEncodedOrigin.LeftBottom;
        int w = source.Width, h = source.Height;
        var upright = new SKBitmap(new SKImageInfo(sideways ? h : w, sideways ? w : h, source.ColorType, source.AlphaType, source.ColorSpace));
        using (var canvas = new SKCanvas(upright))
        {
            switch (origin)
            {
                case SKEncodedOrigin.TopRight: canvas.Translate(w, 0); canvas.Scale(-1, 1); break;
                case SKEncodedOrigin.BottomRight: canvas.Translate(w, h); canvas.RotateDegrees(180); break;
                case SKEncodedOrigin.BottomLeft: canvas.Translate(0, h); canvas.Scale(1, -1); break;
                case SKEncodedOrigin.LeftTop: canvas.RotateDegrees(90); canvas.Scale(1, -1); break;
                case SKEncodedOrigin.RightTop: canvas.Translate(h, 0); canvas.RotateDegrees(90); break;
                case SKEncodedOrigin.RightBottom: canvas.Translate(h, w); canvas.RotateDegrees(90); canvas.Scale(-1, 1); break;
                case SKEncodedOrigin.LeftBottom: canvas.Translate(0, w); canvas.RotateDegrees(-90); break;
            }
            canvas.DrawBitmap(source, 0, 0, SKSamplingOptions.Default);
        }
        source.Dispose();
        return upright;
    }

    private static SKBitmap Draw(SKBitmap source, int width, int height, SKRect sourceRect)
    {
        var target = new SKBitmap(new SKImageInfo(width, height, source.ColorType, source.AlphaType, source.ColorSpace));
        using var canvas = new SKCanvas(target);
        using var image = SKImage.FromBitmap(source);
        canvas.DrawImage(image, sourceRect, new SKRect(0, 0, width, height), Smooth);
        return target;
    }

    private static byte[] Encode(SKBitmap bitmap, SKEncodedImageFormat format, int quality)
    {
        using var data = bitmap.Encode(format, quality) ?? throw new InvalidImageException();
        return data.ToArray();
    }
}

/// <summary>The bytes are not one of the image formats the site accepts.</summary>
public sealed class UnsupportedImageException() : Exception("The file is not a JPEG, PNG, WebP, GIF or BMP image.");

/// <summary>The image is damaged or incomplete.</summary>
public sealed class InvalidImageException() : Exception("The image could not be decoded.");

public sealed class ImageTooLargeException(int width, int height)
    : Exception($"The image is {width}×{height} pixels, more than {SafeImageDecoding.MaxPixels} in total.");
