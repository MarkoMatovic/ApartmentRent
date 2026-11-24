using System.Net;
using FluentAssertions;
using Lander.src.Modules.MachineLearning.Embeddings;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using Moq;

namespace LandlordApp.Tests.Services;

/// <summary>The model files are checked before they are used: a changed or damaged download is thrown away.</summary>
public class EmbeddingModelDownloadTests : IDisposable
{
    private readonly string _dir = Path.Combine(Path.GetTempPath(), "turentaj-model-test-" + Guid.NewGuid().ToString("N"));

    private sealed class Serve(byte[] body) : HttpMessageHandler
    {
        public int Requests;
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken ct)
        {
            Requests++;
            return Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK) { Content = new ByteArrayContent(body) });
        }
    }

    private (E5TextEmbedder Embedder, Serve Server) Create()
    {
        var server = new Serve("not the real file"u8.ToArray());
        var http = new Mock<IHttpClientFactory>();
        http.Setup(f => f.CreateClient(E5TextEmbedder.HttpClientName)).Returns(() => new HttpClient(server));
        var embedder = new E5TextEmbedder(
            Options.Create(new EmbeddingModelOptions { ModelDirectory = _dir, TokenizerUrl = "https://model.test/tokenizer.json" }),
            http.Object, NullLogger<E5TextEmbedder>.Instance);
        return (embedder, server);
    }

    [Fact]
    public async Task ADownloadThatDoesNotMatchItsHash_IsThrownAway_AndNothingIsLoaded()
    {
        var (embedder, server) = Create();
        using var _ = embedder;

        var load = () => embedder.LoadAsync(CancellationToken.None);

        await load.Should().ThrowAsync<InvalidOperationException>().WithMessage("*SHA-256*");
        server.Requests.Should().Be(1);
        Directory.GetFiles(_dir).Should().BeEmpty("neither the file nor a partial download may stay");
        embedder.IsReady.Should().BeFalse();
        embedder.Embed("stan", EmbeddingPurpose.Query).Should().BeNull();
    }

    public void Dispose()
    {
        if (Directory.Exists(_dir)) Directory.Delete(_dir, recursive: true);
    }
}
