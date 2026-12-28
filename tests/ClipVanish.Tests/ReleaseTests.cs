using System.Net;
using System.Reflection;
using System.Security.Cryptography;
using System.Text.Json;
using System.Text.RegularExpressions;
using ClipVanish.Core;

namespace ClipVanish.Tests;

public sealed class ReleaseTests : IDisposable
{
    private static readonly byte[] Content = Enumerable.Range(0, 300_000).Select(i => (byte)(i * 7)).ToArray();
    private readonly string _folder = Path.Combine(Path.GetTempPath(), "clipvanish-" + Guid.NewGuid());
    private string Target => Path.Combine(_folder, "update", "new.exe");

    public void Dispose()
    {
        if (Directory.Exists(_folder)) Directory.Delete(_folder, recursive: true);
    }

    private static string Json(string tag, string file, long size, string? digest) =>
        JsonSerializer.Serialize(new { tag_name = tag, assets = new object[] { new { name = "SHA256SUMS.txt", size = 1 }, new { name = file, size, digest } } });

    private static string DigestOf(byte[] content) => "sha256:" + Convert.ToHexStringLower(SHA256.HashData(content));

    [Theory]
    [InlineData("0.4.0", "0.4.0", false)]
    [InlineData("0.4.0", "0.3.9", false)]
    [InlineData("0.4.0", "0.4.1", true)]
    [InlineData("0.4.9", "0.4.10", true)]
    [InlineData("0.4.9", "0.5.0", true)]
    [InlineData("0.9.9", "1.0.0", true)]
    [InlineData("1.0.0", "0.9.9", false)]
    public void ComparesMajorMinorAndPatch(string current, string latest, bool newer) =>
        Assert.Equal(newer, Release.Parse(Json("v" + latest, "x", 1, null), "x64").IsNewerThan(Version.Parse(current)));

    [Theory]
    [InlineData("", false)]
    [InlineData("0.4.9", false)]
    [InlineData("0.5.0", true)]
    [InlineData("0.5.1", true)]
    public void IgnoresOnlyUpToTheChosenVersion(string ignored, bool expected) =>
        Assert.Equal(expected, new Release(new Version(0, 5, 0), null).IsIgnored(ignored));

    [Theory]
    [InlineData("x64")]
    [InlineData("x64-small")]
    [InlineData("arm64")]
    public void FindsTheFileOfTheSameKind(string variant)
    {
        string digest = DigestOf(Content);
        string json = JsonSerializer.Serialize(new
        {
            tag_name = "v1.2.3",
            assets = new[] { "arm64", "x64-small", "x64" }.Select(v => new { name = $"ClipVanish-1.2.3-{v}.exe", size = 5, digest }),
        });
        Release release = Release.Parse(json, variant);
        Assert.Equal($"https://github.com/MasterMarvv/clipvanish/releases/download/v1.2.3/ClipVanish-1.2.3-{variant}.exe", release.FileUrl!.AbsoluteUri);
        Assert.Equal("https://github.com/MasterMarvv/clipvanish/releases/tag/v1.2.3", release.PageUrl.AbsoluteUri);
    }

    [Theory]
    [InlineData("ClipVanish-1.2.3-arm64.exe", 5, "ok")]
    [InlineData("ClipVanish-1.2.3-x64.exe", 0, "ok")]
    [InlineData("ClipVanish-1.2.3-x64.exe", 5, null)]
    [InlineData("ClipVanish-1.2.3-x64.exe", 5, "md5:00")]
    public void HasNoFileIfItCannotBeUsed(string name, long size, string? digest)
    {
        Release release = Release.Parse(Json("v1.2.3", name, size, digest == "ok" ? DigestOf(Content) : digest), "x64");
        Assert.Equal(new Version(1, 2, 3), release.Version);
        Assert.Null(release.File);
        Assert.Null(release.FileUrl);
    }

    [Fact]
    public void OwnBuildsHaveNoFile() =>
        Assert.Null(Release.Parse(Json("v1.2.3", "ClipVanish-1.2.3-.exe", 5, DigestOf(Content)), "").File);

    [Theory]
    [InlineData("null")]
    [InlineData("{}")]
    [InlineData("<html>")]
    [InlineData("""{ "tag_name": "1.2.3" }""")]
    [InlineData("""{ "tag_name": "v1.2" }""")]
    [InlineData("""{ "tag_name": "v1.2.3-beta" }""")]
    [InlineData("""{ "tag_name": "v1.2.3/../../x" }""")]
    [InlineData("""{ "tag_name": "v1.2.99999999999" }""")]
    public void RejectsOtherAnswers(string json) => Assert.ThrowsAny<JsonException>(() => Release.Parse(json, "x64"));

    [Fact]
    public async Task AsksGitHubWithoutTellingAnythingAboutTheUser()
    {
        HttpRequestMessage? sent = null;
        using var client = new ReleaseClient(new Server(request =>
        {
            sent = request;
            return new HttpResponseMessage { Content = new StringContent(Json("v9.0.0", "x", 1, null)) };
        }));
        Assert.Equal(new Version(9, 0, 0), (await client.FindLatestAsync("x64")).Version);
        Assert.Equal("https://api.github.com/repos/MasterMarvv/clipvanish/releases/latest", sent!.RequestUri!.AbsoluteUri);
        Assert.Equal("ClipVanish", sent.Headers.UserAgent.ToString());
        Assert.Equal(["Accept", "User-Agent"], sent.Headers.Select(h => h.Key).Order());
    }

    [Fact]
    public async Task ReportsHttpErrors()
    {
        using var client = new ReleaseClient(new Server(_ => new HttpResponseMessage(HttpStatusCode.Forbidden)));
        await Assert.ThrowsAsync<HttpRequestException>(() => client.FindLatestAsync("x64"));
    }

    private Task Download(byte[] served, long size, string digest, CancellationToken cancel = default)
    {
        var client = new ReleaseClient(new Server(_ => new HttpResponseMessage { Content = new ByteArrayContent(served) }));
        Release release = Release.Parse(Json("v1.2.3", "ClipVanish-1.2.3-x64.exe", size, digest), "x64");
        return client.DownloadAsync(release, Target, new Progress<int>(), cancel);
    }

    [Fact]
    public async Task DownloadsAndReplacesAnEarlierDownload()
    {
        Directory.CreateDirectory(Path.GetDirectoryName(Target)!);
        File.WriteAllText(Target, "old");
        await Download(Content, Content.Length, DigestOf(Content));
        Assert.Equal(Content, File.ReadAllBytes(Target));
        Assert.Single(Directory.GetFiles(Path.GetDirectoryName(Target)!));
    }

    [Fact]
    public async Task KeepsNothingIfTheContentIsWrong()
    {
        byte[] changed = [.. Content];
        changed[1000] ^= 1;
        await Assert.ThrowsAsync<InvalidDataException>(() => Download(changed, Content.Length, DigestOf(Content)));
        await Assert.ThrowsAsync<InvalidDataException>(() => Download(Content[..^1], Content.Length, DigestOf(Content)));
        await Assert.ThrowsAsync<InvalidDataException>(() => Download(Content, 1000, DigestOf(Content)));
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => Download(Content, Content.Length, DigestOf(Content), new CancellationToken(true)));
        Assert.Empty(Directory.GetFiles(Path.GetDirectoryName(Target)!));
    }

    /// <summary>A missing or additional {0} would crash or hide something in one language only.</summary>
    [Fact]
    public void BothLanguagesHaveTheSamePlaceholders()
    {
        static string Placeholders(object? text) => string.Join(" ", Regex.Matches((string)text!, @"\{\d\}").Select(m => m.Value).Distinct().Order());
        foreach (PropertyInfo text in typeof(Texts).GetProperties().Where(p => p.PropertyType == typeof(string)))
            Assert.Equal((text.Name, Placeholders(text.GetValue(Texts.German))), (text.Name, Placeholders(text.GetValue(Texts.English))));
    }

    private sealed class Server(Func<HttpRequestMessage, HttpResponseMessage> answer) : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancel)
        {
            cancel.ThrowIfCancellationRequested();
            return Task.FromResult(answer(request));
        }
    }
}
