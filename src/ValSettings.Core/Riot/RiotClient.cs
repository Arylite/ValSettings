using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using ValSettings.Core.Settings;

namespace ValSettings.Core.Riot;

public sealed class RiotClient : IDisposable
{
    private const string SettingsType = "Ares.PlayerSettings";

    // No redirects: the entitlements header would follow them to another host.
    private static readonly HttpClient Web =
        new(new HttpClientHandler { AllowAutoRedirect = false }) { Timeout = TimeSpan.FromSeconds(15) };

    private static readonly string ClientPlatform = Convert.ToBase64String(Encoding.UTF8.GetBytes(
        """{"platformType":"PC","platformOS":"Windows","platformOSVersion":"10.0.19042.1.256.64bit","platformChipset":"Unknown"}"""));

    private readonly HttpClient _local;
    private string? _host;

    private RiotClient(HttpClient local) => _local = local;

    public string Puuid { get; private set; } = "";
    public string RiotId { get; private set; } = "";

    /// <summary>Null when the Riot Client is not running or nobody is signed in.</summary>
    public static async Task<RiotClient?> ConnectAsync()
    {
        var lockfile = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
            "Riot Games", "Riot Client", "Config", "lockfile");
        if (!File.Exists(lockfile)) return null;

        using var stream = new FileStream(lockfile, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete);
        using var reader = new StreamReader(stream);
        if ((await reader.ReadToEndAsync()).Split(':') is not [_, _, var port, var password, _] || !int.TryParse(port, out var number))
            return null;

        var client = new RiotClient(CreateLocalHttpClient(number, password));
        try
        {
            var session = await client._local.GetFromJsonAsync<JsonObject>("chat/v1/session");
            client.Puuid = session?["puuid"]?.GetValue<string>() ?? "";
            client.RiotId = $"{session?["game_name"]}#{session?["game_tag"]}";
        }
        catch (Exception e) when (e is HttpRequestException or TaskCanceledException or JsonException)
        {
            client.Puuid = "";
        }

        if (client.Puuid.Length > 0) return client;
        client.Dispose();
        return null;
    }

    public async Task<JsonObject> ReadSettingsAsync()
    {
        var failures = new List<string>();
        foreach (var host in await GetWebHostsAsync())
        {
            try
            {
                using var request = await CreateWebRequestAsync(HttpMethod.Get, $"{host}/playerPref/v3/getPreference/{SettingsType}");
                using var response = await Web.SendAsync(request);
                if (!response.IsSuccessStatusCode)
                {
                    failures.Add($"{new Uri(host).Host}: {(int)response.StatusCode}");
                    continue;
                }

                var body = await response.Content.ReadFromJsonAsync<JsonObject>();
                var document = CloudSettings.Decode(body?["data"]);
                _host = host;
                return document;
            }
            catch (Exception e) when (e is HttpRequestException or TaskCanceledException)
            {
                failures.Add($"{new Uri(host).Host}: unreachable");
            }
        }
        throw new HttpRequestException($"Could not read the online settings ({string.Join(", ", failures)}).");
    }

    /// <summary>Writes to the service the settings were last read from, so it must follow a read.</summary>
    public async Task WriteSettingsAsync(JsonObject document)
    {
        var host = _host ?? throw new InvalidOperationException("Settings must be read before they are written.");
        using var request = await CreateWebRequestAsync(HttpMethod.Put, $"{host}/playerPref/v3/savePreference");
        request.Content = JsonContent.Create(new JsonObject { ["type"] = SettingsType, ["data"] = CloudSettings.Encode(document) });
        using var response = await Web.SendAsync(request);
        await EnsureAcceptedAsync(response);
    }

    /// <returns>Riot IDs by PUUID. Accounts Riot does not return are absent.</returns>
    public async Task<Dictionary<string, string>> ResolveNamesAsync(IReadOnlyCollection<string> puuids, string region)
    {
        if (region is "latam" or "br") region = "na";
        if (region is not ("eu" or "na" or "ap" or "kr")) return [];

        using var request = await CreateWebRequestAsync(HttpMethod.Put, $"https://pd.{region}.a.pvp.net/name-service/v2/players");
        request.Content = JsonContent.Create(puuids);
        request.Headers.Add("X-Riot-ClientPlatform", ClientPlatform);
        request.Headers.Add("X-Riot-ClientVersion", await GetClientVersionAsync());
        using var response = await Web.SendAsync(request);
        if (!response.IsSuccessStatusCode) return [];

        var players = await response.Content.ReadFromJsonAsync<JsonArray>();
        return (players ?? []).OfType<JsonObject>()
            .Where(p => !string.IsNullOrEmpty(p["GameName"]?.GetValue<string>()))
            .ToDictionary(p => p["Subject"]!.GetValue<string>(), p => $"{p["GameName"]}#{p["TagLine"]}");
    }

    // Riot rejects a version older than the latest patch, so it cannot be hardcoded.
    private static async Task<string> GetClientVersionAsync()
    {
        var version = await Web.GetFromJsonAsync<JsonObject>("https://valorant-api.com/v1/version");
        return version?["data"]?["riotClientVersion"]?.GetValue<string>()
            ?? throw new HttpRequestException("Could not get the current client version.");
    }

    public void Dispose() => _local.Dispose();

    private static HttpClient CreateLocalHttpClient(int port, string password)
    {
        var handler = new HttpClientHandler
        {
            // The Riot Client uses a self-signed certificate, accepted for the loopback address only.
            ServerCertificateCustomValidationCallback = (request, _, _, _) => request.RequestUri?.Host == "127.0.0.1",
            AllowAutoRedirect = false,
        };
        var client = new HttpClient(handler)
        {
            BaseAddress = new Uri($"https://127.0.0.1:{port}/"),
            Timeout = TimeSpan.FromSeconds(10),
        };
        client.DefaultRequestHeaders.Authorization =
            new AuthenticationHeaderValue("Basic", Convert.ToBase64String(Encoding.UTF8.GetBytes($"riot:{password}")));
        return client;
    }

    // Riot credentials are only ever sent to these Riot-owned domains.
    private async Task<string[]> GetWebHostsAsync()
    {
        var locale = await _local.GetFromJsonAsync<JsonObject>("riotclient/region-locale");
        var shard = locale?["region"]?.GetValue<string>()?.ToLowerInvariant() switch
        {
            "na" or "latam" or "br" => "usw2",
            "ap" => "apse1",
            "kr" => "apne1",
            _ => "euc1",
        };
        return [$"https://player-preferences-{shard}.pp.sgp.pvp.net", "https://playerpreferences.riotgames.com"];
    }

    private async Task<HttpRequestMessage> CreateWebRequestAsync(HttpMethod method, string url)
    {
        var tokens = await _local.GetFromJsonAsync<JsonObject>("entitlements/v1/token")
            ?? throw new HttpRequestException("The Riot Client has no session.");
        var request = new HttpRequestMessage(method, url);
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", tokens["accessToken"]!.GetValue<string>());
        request.Headers.Add("X-Riot-Entitlements-JWT", tokens["token"]!.GetValue<string>());
        return request;
    }

    private static async Task EnsureAcceptedAsync(HttpResponseMessage response)
    {
        if (response.IsSuccessStatusCode) return;
        var body = await response.Content.ReadAsStringAsync();
        throw new HttpRequestException($"Riot rejected the change ({(int)response.StatusCode}). {body[..Math.Min(body.Length, 200)]}");
    }
}
