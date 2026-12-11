using System.IO;
using System.Net;
using System.Net.Http;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;

namespace BaiduPanClient;

// 本地只获取访问令牌，不持有百度应用密钥和刷新令牌。
public class AuthService
{
    private static readonly HttpClient Client = new() { Timeout = TimeSpan.FromSeconds(45) };
    public async Task<string> GetAccessTokenAsync()
    {
        var path = Path.Combine(AppContext.BaseDirectory, "clientsettings.json");
        var settings = JsonSerializer.Deserialize<ClientSettings>(await File.ReadAllTextAsync(path))
            ?? throw new InvalidOperationException("clientsettings.json 配置无效。");
        if (!Uri.TryCreate(settings.ServerUrl, UriKind.Absolute, out var server) || !IsAllowedServer(server))
            throw new InvalidOperationException("ServerUrl 必须使用 HTTPS，或本机、局域网 IP 的 HTTP。");
        using var request = new HttpRequestMessage(HttpMethod.Get, new Uri(server, "/api/token"));
        if (!string.IsNullOrWhiteSpace(settings.ClientKey))
            request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", settings.ClientKey);
        using var response = await Client.SendAsync(request);
        if (response.StatusCode == HttpStatusCode.Conflict)
            throw new InvalidOperationException("服务端尚未授权或授权已失效，请联系管理员授权百度账号。");
        if (response.StatusCode == HttpStatusCode.Unauthorized)
            throw new InvalidOperationException("接入密钥无效，请检查 ClientKey。");
        response.EnsureSuccessStatusCode();
        var result = await response.Content.ReadFromJsonAsync<TokenResponse>();
        return !string.IsNullOrWhiteSpace(result?.AccessToken) ? result.AccessToken
            : throw new InvalidOperationException("服务端未返回有效访问令牌。");
    }
    private static bool IsAllowedServer(Uri server)
    {
        if (server.Scheme == "https")
            return true;
        if (server.Scheme != "http")
            return false;
        if (server.IsLoopback)
            return true;
        if (!IPAddress.TryParse(server.IdnHost, out var address))
            return false;
        if (address.IsIPv4MappedToIPv6)
            address = address.MapToIPv4();
        var bytes = address.GetAddressBytes();
        if (bytes.Length != 4)
            return false;
        return bytes[0] == 10
            || (bytes[0] == 172 && bytes[1] is >= 16 and <= 31)
            || (bytes[0] == 192 && bytes[1] == 168);
    }

    private sealed record ClientSettings(string ServerUrl, string ClientKey = "");
    private sealed record TokenResponse(string AccessToken, DateTimeOffset ExpiresAt);
}
