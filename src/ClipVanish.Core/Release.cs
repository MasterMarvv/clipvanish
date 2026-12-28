using System.Text.Json;
using System.Text.Json.Serialization;
using System.Text.RegularExpressions;

namespace ClipVanish.Core;

/// <param name="Sha256">Checksum that GitHub calculated when the file was uploaded, in lower case.</param>
public sealed record ReleaseFile(string Name, long Size, string Sha256);

/// <summary>A published version on GitHub.</summary>
/// <param name="File">The file for this PC, or null if the release has none.</param>
public sealed partial record Release(Version Version, ReleaseFile? File)
{
    private const string Repository = "MasterMarvv/clipvanish";

    /// <summary>Knows neither drafts nor prereleases.</summary>
    public static readonly Uri LatestUrl = new($"https://api.github.com/repos/{Repository}/releases/latest");

    /// <summary>Addresses are put together here instead of being taken from the answer.</summary>
    public Uri PageUrl => new($"https://github.com/{Repository}/releases/tag/v{Version}");

    public Uri? FileUrl => File is null ? null : new($"https://github.com/{Repository}/releases/download/v{Version}/{File.Name}");

    /// <summary>The name that build.sh gives the file.</summary>
    /// <param name="variant">For example <c>x64-small</c>.</param>
    public static string FileName(Version version, string variant) => $"ClipVanish-{version}-{variant}.exe";

    /// <param name="variant">Empty for a build that did not come from build.sh.</param>
    /// <exception cref="JsonException">The answer is not a release of ClipVanish.</exception>
    public static Release Parse(string json, string variant)
    {
        Answer? answer = JsonSerializer.Deserialize<Answer>(json);
        if (answer?.Tag is not ['v', .. string number] || ParseVersion(number) is not { } version)
            throw new JsonException("No version found.");

        string name = FileName(version, variant);
        Asset? asset = variant.Length == 0 ? null : answer.Assets?.FirstOrDefault(a => a?.Name == name);
        // Without a checksum the file could not be verified, so it counts as missing.
        return new Release(version, asset is { Size: > 0, Digest: { } digest } && Digest().IsMatch(digest)
            ? new ReleaseFile(name, asset.Size, digest["sha256:".Length..])
            : null);
    }

    /// <returns>Null for anything but MAJOR.MINOR.PATCH.</returns>
    public static Version? ParseVersion(string? text) =>
        text is not null && Number().IsMatch(text) ? Version.Parse(text) : null;

    public bool IsNewerThan(Version current) => Version > current;

    /// <param name="ignored">The version the user does not want to hear about. Later ones are announced again.</param>
    public bool IsIgnored(string ignored) => ParseVersion(ignored) is { } version && Version <= version;

    [GeneratedRegex(@"^(0|[1-9]\d{0,5})\.(0|[1-9]\d{0,5})\.(0|[1-9]\d{0,5})\z", RegexOptions.CultureInvariant)]
    private static partial Regex Number();

    [GeneratedRegex(@"^sha256:[0-9a-f]{64}\z", RegexOptions.CultureInvariant)]
    private static partial Regex Digest();

    private sealed record Answer(
        [property: JsonPropertyName("tag_name")] string? Tag,
        [property: JsonPropertyName("assets")] IReadOnlyList<Asset?>? Assets);

    private sealed record Asset(
        [property: JsonPropertyName("name")] string? Name,
        [property: JsonPropertyName("size")] long Size,
        [property: JsonPropertyName("digest")] string? Digest);
}
