namespace Launcher.Infrastructure;

public static class HttpFileDownloader
{
    public static async Task DownloadAsync(
        HttpClient client,
        HttpRequestMessage request,
        string destinationPath,
        TimeSpan idleTimeout,
        CancellationToken cancellationToken = default)
    {
        using var response = await client
            .SendAsync(request, HttpCompletionOption.ResponseHeadersRead, cancellationToken)
            .ConfigureAwait(false);
        response.EnsureSuccessStatusCode();
        var source = await response.Content.ReadAsStreamAsync(cancellationToken).ConfigureAwait(false);
        await using (source.ConfigureAwait(false))
        {
            var destination = new FileStream(
                destinationPath, FileMode.Create, FileAccess.Write, FileShare.None, 81920, useAsync: true);
            await using (destination.ConfigureAwait(false))
            {
                await CopyWithIdleTimeoutAsync(source, destination, idleTimeout, cancellationToken).ConfigureAwait(false);
            }
        }
    }

    static async Task CopyWithIdleTimeoutAsync(
        Stream source, Stream destination, TimeSpan idleTimeout, CancellationToken cancellationToken)
    {
        var buffer = new byte[81920];
        using var idle = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        while (true)
        {
            int read;
            idle.CancelAfter(idleTimeout);
            try
            {
                read = await source.ReadAsync(buffer, idle.Token).ConfigureAwait(false);
            }
            catch (Exception e) when (e is OperationCanceledException or IOException
                && idle.IsCancellationRequested && !cancellationToken.IsCancellationRequested)
            {
                throw new TimeoutException(
                    $"データの受信が{idleTimeout.TotalSeconds:0}秒間止まったため、ダウンロードを中断しました。", e);
            }
            idle.CancelAfter(Timeout.InfiniteTimeSpan);
            if (read == 0) return;
            await destination.WriteAsync(buffer.AsMemory(0, read), cancellationToken).ConfigureAwait(false);
        }
    }
}
