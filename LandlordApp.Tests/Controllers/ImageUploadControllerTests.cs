using FluentAssertions;
using Lander.src.Infrastructure.FileStorage;
using Lander.src.Modules.Listings.Controllers;
using Lander.src.Modules.Listings.Dtos.Dto;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Moq;
using LandlordApp.Tests.Infrastructure;
using SkiaSharp;
using System.Security.Claims;
using System.Text;

namespace LandlordApp.Tests.Controllers;

public class ImageUploadControllerTests
{
    private readonly Mock<IFileStorageService> _mockStorage;
    private readonly Mock<ILogger<ImageUploadController>> _mockLogger;
    private readonly ImageUploadController _controller;

    public ImageUploadControllerTests()
    {
        _mockStorage = new Mock<IFileStorageService>();
        // Echo back a site-relative URL so the controller promotes it to absolute.
        _mockStorage
            .Setup(s => s.UploadAsync(It.IsAny<string>(), It.IsAny<string>(), It.IsAny<Stream>(), It.IsAny<string>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync((string container, string path, Stream _, string __, CancellationToken ___) => $"/uploads/{container}/{path}");

        _mockLogger = new Mock<ILogger<ImageUploadController>>();

        _controller = new ImageUploadController(
            _mockStorage.Object,
            new Mock<IServiceScopeFactory>().Object,
            _mockLogger.Object);
        _controller.ControllerContext = MakeControllerContext();
    }

    // ─── No files ─────────────────────────────────────────────────────────────

    [Fact]
    public async Task UploadImages_NoFiles_ReturnsBadRequest()
    {
        var result = await _controller.UploadImages(new List<IFormFile>());

        result.Result.Should().BeOfType<BadRequestObjectResult>();
    }

    [Fact]
    public async Task UploadImages_NullFiles_ReturnsBadRequest()
    {
        var result = await _controller.UploadImages(null!);

        result.Result.Should().BeOfType<BadRequestObjectResult>();
    }

    // ─── Too many files ───────────────────────────────────────────────────────

    [Fact]
    public async Task UploadImages_TooManyFiles_ReturnsBadRequest()
    {
        var files = Enumerable.Range(0, 11)
            .Select(_ => MakeFakeFile("img.jpg", JpegBytes()))
            .ToList();

        var result = await _controller.UploadImages(files);

        result.Result.Should().BeOfType<BadRequestObjectResult>()
            .Which.Value.As<string>().Should().Contain("Maximum");
    }

    // ─── Extension check ──────────────────────────────────────────────────────

    [Fact]
    public async Task UploadImages_DisallowedExtension_ReturnsBadRequest()
    {
        var file = MakeFakeFile("virus.exe", new byte[] { 0x4D, 0x5A, 0x00 });

        var result = await _controller.UploadImages(new List<IFormFile> { file });

        result.Result.Should().BeOfType<BadRequestObjectResult>()
            .Which.Value.As<string>().Should().Contain("not allowed");
    }

    // ─── Size check ───────────────────────────────────────────────────────────

    [Fact]
    public async Task UploadImages_FileTooLarge_ReturnsBadRequest()
    {
        // 6 MB — over the 5 MB limit
        var bigContent = new byte[6 * 1024 * 1024];
        Array.Copy(JpegBytes(), bigContent, 3); // valid magic bytes
        var file = MakeFakeFile("big.jpg", bigContent);

        var result = await _controller.UploadImages(new List<IFormFile> { file });

        result.Result.Should().BeOfType<BadRequestObjectResult>()
            .Which.Value.As<string>().Should().Contain("5 MB");
    }

    // ─── Magic byte validation ────────────────────────────────────────────────

    [Fact]
    public async Task UploadImages_WrongMagicBytes_ReturnsBadRequest()
    {
        // .jpg extension but content is plaintext (wrong magic bytes)
        var file = MakeFakeFile("fake.jpg", Encoding.UTF8.GetBytes("this is not an image"));

        var result = await _controller.UploadImages(new List<IFormFile> { file });

        result.Result.Should().BeOfType<BadRequestObjectResult>()
            .Which.Value.As<string>().Should().Contain("content does not match");
    }

    // ─── Happy path ───────────────────────────────────────────────────────────

    [Fact]
    public async Task UploadImages_ValidJpeg_ReturnsOkWithUrl()
    {
        var file = MakeFakeFile("photo.jpg", JpegBytes());

        var result = await _controller.UploadImages(new List<IFormFile> { file });

        result.Result.Should().BeOfType<OkObjectResult>();
        var images = result.Result.As<OkObjectResult>().Value.As<List<UploadedImageDto>>();
        images.Should().HaveCount(1);
        images[0].Url.Should().Contain("apartments");
    }

    /// <summary>What reached the storage, by path.</summary>
    private Dictionary<string, byte[]> CaptureUploads()
    {
        var stored = new Dictionary<string, byte[]>();
        _mockStorage
            .Setup(s => s.UploadAsync(It.IsAny<string>(), It.IsAny<string>(), It.IsAny<Stream>(), It.IsAny<string>(), It.IsAny<CancellationToken>()))
            .Returns<string, string, Stream, string, CancellationToken>((container, path, content, _, _) =>
            {
                using var copy = new MemoryStream();
                content.CopyTo(copy);
                stored[path] = copy.ToArray();
                return Task.FromResult($"/uploads/{container}/{path}");
            });
        return stored;
    }

    [Fact]
    public async Task UploadImages_APhonePhoto_IsStoredUprightAsWebp_WithoutItsMetadata_AndGetsAThumbnail()
    {
        var stored = CaptureUploads();
        // 800×600, left half red, stored with "turn 90° clockwise to show": upright it is 600×800 with red on top.
        var file = MakeFakeFile("photo.jpg", TestImages.PhoneJpeg(800, 600, orientation: 6));

        var result = await _controller.UploadImages(new List<IFormFile> { file });

        result.Result.Should().BeOfType<OkObjectResult>();
        var photo = stored.Single(f => !f.Key.Contains("-thumb")).Value;
        var read = TestImages.Read(photo);
        read.Format.Should().Be(SKEncodedImageFormat.Webp);
        (read.Width, read.Height).Should().Be((600, 800));
        TestImages.PixelAt(photo, 300, 20).Red.Should().BeGreaterThan(200);
        TestImages.PixelAt(photo, 300, 780).Blue.Should().BeGreaterThan(200);
        TestImages.HasPhoneMetadata(photo).Should().BeFalse("the GPS position and the camera are not published");

        var thumbnail = TestImages.Read(stored.Single(f => f.Key.Contains("-thumb")).Value);
        (thumbnail.Format, thumbnail.Width, thumbnail.Height).Should().Be((SKEncodedImageFormat.Webp, ImageThumbnailFactory.WidthPx, ImageThumbnailFactory.HeightPx));
    }

    [Fact]
    public async Task UploadImages_ALargePhoto_IsShrunkTo2000px_KeepingItsShape()
    {
        var stored = CaptureUploads();
        var file = MakeFakeFile("big.jpg", TestImages.Jpeg(4000, 3000));

        await _controller.UploadImages(new List<IFormFile> { file });

        var photo = TestImages.Read(stored.Single(f => !f.Key.Contains("-thumb")).Value);
        (photo.Width, photo.Height).Should().Be((2000, 1500));
    }

    [Fact]
    public async Task UploadImages_ValidPng_ReturnsOkWithUrl()
    {
        var file = MakeFakeFile("photo.png", PngBytes());

        var result = await _controller.UploadImages(new List<IFormFile> { file });

        result.Result.Should().BeOfType<OkObjectResult>();
    }

    [Fact]
    public async Task UploadImages_MultipleValidFiles_ReturnsAllUrls()
    {
        var files = new List<IFormFile>
        {
            MakeFakeFile("a.jpg", JpegBytes()),
            MakeFakeFile("b.jpg", JpegBytes()),
        };

        var result = await _controller.UploadImages(files);

        result.Result.Should().BeOfType<OkObjectResult>();
        result.Result.As<OkObjectResult>().Value.As<List<UploadedImageDto>>().Should().HaveCount(2);
    }

    [Fact]
    public async Task UploadImages_EmptyFileInBatch_Skipped()
    {
        var emptyFile = MakeFakeFile("empty.jpg", Array.Empty<byte>());
        var validFile = MakeFakeFile("real.jpg", JpegBytes());

        var result = await _controller.UploadImages(new List<IFormFile> { emptyFile, validFile });

        // Empty file is skipped; only the valid one is returned
        result.Result.Should().BeOfType<OkObjectResult>();
        result.Result.As<OkObjectResult>().Value.As<List<UploadedImageDto>>().Should().HaveCount(1);
    }

    // ─── Helpers ─────────────────────────────────────────────────────────────

    private static ControllerContext MakeControllerContext()
    {
        var httpContext = new DefaultHttpContext
        {
            User = new ClaimsPrincipal(new ClaimsIdentity(new[] { new Claim("userId", "1") }, "Test")),
            Request = { Scheme = "https", Host = new HostString("localhost") }
        };
        return new ControllerContext { HttpContext = httpContext };
    }

    private static IFormFile MakeFakeFile(string fileName, byte[] content)
    {
        var mock = new Mock<IFormFile>();
        mock.Setup(f => f.FileName).Returns(fileName);
        mock.Setup(f => f.Length).Returns(content.Length);
        // Svaki poziv OpenReadStream vraća nov stream (sprečava ObjectDisposedException)
        mock.Setup(f => f.OpenReadStream()).Returns(() => new MemoryStream(content));
        mock.Setup(f => f.CopyToAsync(It.IsAny<Stream>(), It.IsAny<CancellationToken>()))
            .Returns<Stream, CancellationToken>((dest, ct) =>
                new MemoryStream(content).CopyToAsync(dest, ct));
        return mock.Object;
    }

    // Real, decodable images so the image pipeline (and thumbnail generation) succeeds.
    private static byte[] JpegBytes() => TestImages.Jpeg();

    private static byte[] PngBytes() => TestImages.Png();
}
