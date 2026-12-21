using System.Net;
using FluentAssertions;
using Launcher.Infrastructure;
using Xunit;

namespace Launcher.Tests;

public sealed class HttpFileDownloaderTests : IDisposable
{
    readonly string path = Path.Combine(Path.GetTempPath(), "lc-download-" + Guid.NewGuid().ToString("N") + ".bin");

    public void Dispose() => File.Delete(path);

    [Fact]
    public async Task 受信が続く間は全体の時間切れを超えても保存を完了する()
    {
        using var handler = new StreamHandler(new TrickleStream(60, TimeSpan.FromMilliseconds(20)));
        using var client = new HttpClient(handler, disposeHandler: false)
        {
            Timeout = TimeSpan.FromMilliseconds(300),
        };
        using var request = new HttpRequestMessage(HttpMethod.Get, "http://example.invalid/update.zip");

        await HttpFileDownloader.DownloadAsync(client, request, path, TimeSpan.FromSeconds(5));

        File.ReadAllBytes(path).Should().Equal(TrickleStream.Expected(60));
    }

    [Fact]
    public async Task 受信が止まると無受信の上限で中断する()
    {
        using var handler = new StreamHandler(new TrickleStream(3, TimeSpan.FromMilliseconds(10), stallAfter: 3));
        using var client = new HttpClient(handler, disposeHandler: false);
        using var request = new HttpRequestMessage(HttpMethod.Get, "http://example.invalid/update.zip");

        var started = DateTime.UtcNow;
        var act = () => HttpFileDownloader.DownloadAsync(client, request, path, TimeSpan.FromMilliseconds(200));

        await act.Should().ThrowAsync<TimeoutException>();
        (DateTime.UtcNow - started).Should().BeLessThan(TimeSpan.FromSeconds(10));
    }

    [Fact]
    public async Task 呼び出し元の取り消しは時間切れと区別する()
    {
        using var handler = new StreamHandler(new TrickleStream(3, TimeSpan.FromMilliseconds(10), stallAfter: 1));
        using var client = new HttpClient(handler, disposeHandler: false);
        using var request = new HttpRequestMessage(HttpMethod.Get, "http://example.invalid/update.zip");
        using var cancellation = new CancellationTokenSource(TimeSpan.FromMilliseconds(200));

        var act = () => HttpFileDownloader.DownloadAsync(client, request, path, TimeSpan.FromSeconds(30), cancellation.Token);

        await act.Should().ThrowAsync<OperationCanceledException>();
    }

    [Fact]
    public async Task 失敗の応答は保存せずに例外にする()
    {
        using var handler = new StreamHandler(new TrickleStream(1, TimeSpan.Zero), HttpStatusCode.NotFound);
        using var client = new HttpClient(handler, disposeHandler: false);
        using var request = new HttpRequestMessage(HttpMethod.Get, "http://example.invalid/update.zip");

        var act = () => HttpFileDownloader.DownloadAsync(client, request, path, TimeSpan.FromSeconds(5));

        await act.Should().ThrowAsync<HttpRequestException>();
        File.Exists(path).Should().BeFalse();
    }

    sealed class StreamHandler(Stream body, HttpStatusCode status = HttpStatusCode.OK) : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken) =>
            Task.FromResult(new HttpResponseMessage(status) { Content = new StreamContent(body), RequestMessage = request });
    }

    sealed class TrickleStream(int length, TimeSpan interval, int? stallAfter = null) : Stream
    {
        int position;

        public static byte[] Expected(int length) => Enumerable.Range(0, length).Select(i => (byte)i).ToArray();

        public override async ValueTask<int> ReadAsync(Memory<byte> buffer, CancellationToken cancellationToken = default)
        {
            if (position == stallAfter) await Task.Delay(Timeout.InfiniteTimeSpan, cancellationToken);
            if (position >= length || buffer.Length == 0) return 0;
            await Task.Delay(interval, cancellationToken);
            buffer.Span[0] = (byte)position++;
            return 1;
        }

        public override int Read(byte[] buffer, int offset, int count) => throw new NotSupportedException();
        public override bool CanRead => true;
        public override bool CanSeek => false;
        public override bool CanWrite => false;
        public override long Length => throw new NotSupportedException();
        public override long Position { get => throw new NotSupportedException(); set => throw new NotSupportedException(); }
        public override void Flush() { }
        public override long Seek(long offset, SeekOrigin origin) => throw new NotSupportedException();
        public override void SetLength(long value) => throw new NotSupportedException();
        public override void Write(byte[] buffer, int offset, int count) => throw new NotSupportedException();
    }
}
