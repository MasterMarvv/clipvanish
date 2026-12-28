using System.Net.Http.Headers;
using System.Security.Cryptography;

namespace ClipVanish.Core;

/// <summary>The only part of ClipVanish that uses the network.</summary>
public sealed class ReleaseClient(HttpMessageHandler handler) : IDisposable
{
    // The timeout does not include the content of a download, only the wait for it to begin.
    private readonly HttpClient _http = new(handler) { Timeout = TimeSpan.FromSeconds(30) };

    public async Task<Release> FindLatestAsync(string variant)
    {
        using HttpRequestMessage request = Request(Release.LatestUrl);
        request.Headers.Accept.Add(new MediaTypeWithQualityHeaderValue("application/vnd.github+json"));
        using HttpResponseMessage response = await _http.SendAsync(request);
        response.EnsureSuccessStatusCode();
        return Release.Parse(await response.Content.ReadAsStringAsync(), variant);
    }

    /// <summary>The file appears at <paramref name="path"/> only if it is complete and its checksum is right.</summary>
    /// <param name="progress">Receives whole percents.</param>
    /// <exception cref="InvalidDataException">The content is not what the release promised.</exception>
    public async Task DownloadAsync(Release release, string path, IProgress<int> progress, CancellationToken cancel)
    {
        ReleaseFile file = release.File ?? throw new ArgumentException("This release has no file.", nameof(release));
        string part = path + ".part";
        Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(path))!);
        try
        {
            using HttpRequestMessage request = Request(release.FileUrl!);
            using HttpResponseMessage response = await _http.SendAsync(request, HttpCompletionOption.ResponseHeadersRead, cancel);
            response.EnsureSuccessStatusCode();
            using var hash = IncrementalHash.CreateHash(HashAlgorithmName.SHA256);
            await using (Stream source = await response.Content.ReadAsStreamAsync(cancel))
            await using (var target = new FileStream(part, FileMode.Create, FileAccess.Write))
            {
                var buffer = new byte[128 * 1024];
                long done = 0;
                int shown = -1;
                for (int read; (read = await source.ReadAsync(buffer, cancel)) > 0;)
                {
                    done += read;
                    if (done > file.Size) throw new InvalidDataException("The file is larger than announced.");
                    hash.AppendData(buffer, 0, read);
                    await target.WriteAsync(buffer.AsMemory(0, read), cancel);
                    int percent = (int)(done * 100 / file.Size);
                    if (percent != shown) progress.Report(shown = percent);
                }
            }
            if (Convert.ToHexStringLower(hash.GetHashAndReset()) != file.Sha256)
                throw new InvalidDataException("The checksum is wrong.");
            File.Move(part, path, overwrite: true);
        }
        catch
        {
            try { File.Delete(part); }
            catch (Exception e) when (e is IOException or UnauthorizedAccessException) { }
            throw;
        }
    }

    /// <summary>GitHub requires a name. It contains nothing about the user or the PC.</summary>
    private static HttpRequestMessage Request(Uri url) =>
        new(HttpMethod.Get, url) { Headers = { UserAgent = { new ProductInfoHeaderValue("ClipVanish", null) } } };

    public void Dispose() => _http.Dispose();
}
