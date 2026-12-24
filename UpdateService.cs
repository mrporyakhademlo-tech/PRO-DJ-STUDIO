using System;
using System.IO;
using System.Linq;
using System.Net.Http;
using System.Net.Http.Headers;
using System.Text.Json;
using System.Diagnostics;
using System.Threading.Tasks;

namespace ProDjStudio;

internal sealed record ReleaseUpdate(Version Version, Uri InstallerUri);

internal static class UpdateService
{
    private const string LatestReleaseApi =
        "https://api.github.com/repos/mrporyakhademlo-tech/PRO-DJ-STUDIO/releases/latest";

    private static readonly HttpClient Client = CreateClient();

    private static HttpClient CreateClient()
    {
        var client = new HttpClient { Timeout = TimeSpan.FromMinutes(10) };
        client.DefaultRequestHeaders.UserAgent.ParseAdd("DJTAVALOD-Updater/1.0");
        client.DefaultRequestHeaders.Accept.Add(new MediaTypeWithQualityHeaderValue("application/vnd.github+json"));
        return client;
    }

    public static async Task<ReleaseUpdate?> GetLatestAsync()
    {
        using var response = await Client.GetAsync(LatestReleaseApi);
        if (response.StatusCode == System.Net.HttpStatusCode.NotFound) return null;
        response.EnsureSuccessStatusCode();

        using var document = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        var root = document.RootElement;
        var tag = root.GetProperty("tag_name").GetString() ?? "";
        var versionText = tag.TrimStart('v', 'V');
        // AssemblyVersion values are four-part (0.2.1.0); normalize three-part release tags.
        if (versionText.Count(c => c == '.') == 2) versionText += ".0";
        if (!Version.TryParse(versionText, out var version)) return null;

        var installer = root.GetProperty("assets").EnumerateArray().FirstOrDefault(a =>
            string.Equals(a.GetProperty("name").GetString(), "DJTAVALOD-Setup.exe",
                StringComparison.OrdinalIgnoreCase));
        if (installer.ValueKind == JsonValueKind.Undefined) return null;

        var url = installer.GetProperty("browser_download_url").GetString();
        return Uri.TryCreate(url, UriKind.Absolute, out var uri)
            ? new ReleaseUpdate(version, uri) : null;
    }

    public static async Task DownloadAndInstallAsync(ReleaseUpdate update)
    {
        var installerPath = Path.Combine(Path.GetTempPath(), $"DJTAVALOD-Setup-{update.Version}.exe");
        using (var response = await Client.GetAsync(update.InstallerUri, HttpCompletionOption.ResponseHeadersRead))
        {
            response.EnsureSuccessStatusCode();
            await using var source = await response.Content.ReadAsStreamAsync();
            await using var target = new FileStream(installerPath, FileMode.Create, FileAccess.Write,
                FileShare.None, 81920, useAsync: true);
            await source.CopyToAsync(target);
        }

        var start = new ProcessStartInfo
        {
            FileName = installerPath,
            Arguments = "/VERYSILENT /SUPPRESSMSGBOXES /NORESTART",
            UseShellExecute = true,
            Verb = "runas"
        };
        Process.Start(start);
    }
}
