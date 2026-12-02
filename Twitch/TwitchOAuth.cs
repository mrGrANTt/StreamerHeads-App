
using StreamerHeads;
using System;
using System.IO;
using System.Net.Http;
using System.Net.Http.Headers;
using System.Text.Json;
using System.Threading.Tasks;

public class TwitchOAuth
{
    private readonly string CONFIG_FILE = Path.Combine(AppContext.BaseDirectory, "Twitch.cnf");

    private const string ValidateUrl = "https://id.twitch.tv/oauth2/validate";
    private const string AuthUrl = "https://twitchtokengenerator.com/quick/7neoo7yc55";
    private const string RefreshUrl = "https://twitchtokengenerator.com/refresh";

    private static readonly HttpClient _http = new();

    private string? _cachedUsername;
    private string? _cachedToken;

    public class TwitchTokens
    {
        public string AccessToken { get; set; } = string.Empty;
    }

    private string GetAccessToken()
    {
        try
        {
            if (!File.Exists(CONFIG_FILE))
                return string.Empty;

            return File.ReadAllText(CONFIG_FILE).Trim();
        }
        catch (Exception ex)
        {
            App.Error($"[TwitchOAuth] Read error: {ex.Message}");
            return string.Empty;
        }
    }

    public async Task SetAccessToken(string token)
    {
        if (string.IsNullOrWhiteSpace(token))
            throw new ArgumentException("Token cannot be empty");

        if (!await ValidateTokenAsync(token))
            throw new ArgumentException("Token is invalid");

        File.WriteAllText(CONFIG_FILE, token.Trim());

        _cachedToken = token.Trim();

        App.Success("[TwitchOAuth] Token saved.");
    }


    public async Task<TwitchTokens> GetTokensAsync()
    {
        string token = GetAccessToken();

        if (string.IsNullOrWhiteSpace(token))
        {
            App.Error($"[TwitchOAuth] Token not set. Get it: {AuthUrl}");
            throw new InvalidOperationException("AccessToken not set");
        }

        if (_cachedToken == token && !string.IsNullOrEmpty(_cachedUsername))
        {
            return new TwitchTokens { AccessToken = token };
        }

        if (!await ValidateTokenAsync(token))
        {
            App.Error($"[TwitchOAuth] Invalid token. Refresh it: {RefreshUrl}");
            throw new InvalidOperationException("AccessToken invalid");
        }

        _cachedToken = token;

        return new TwitchTokens { AccessToken = token };
    }

    public async Task<string> GetUsernameAsync()
    {
        await GetTokensAsync();

        if (string.IsNullOrEmpty(_cachedUsername))
            throw new InvalidOperationException("Twitch username not received");

        return _cachedUsername;
    }

    private async Task<bool> ValidateTokenAsync(string accessToken)
    {
        using var request = new HttpRequestMessage(
            HttpMethod.Get, ValidateUrl);

        request.Headers.Authorization =
            new AuthenticationHeaderValue("OAuth", accessToken);

        using var response = await _http.SendAsync(request);

        if (!response.IsSuccessStatusCode)
            return false;

        string json = await response.Content.ReadAsStringAsync();

        using var doc = JsonDocument.Parse(json);

        if (doc.RootElement.TryGetProperty("login", out var loginProp))
        {
            _cachedUsername = loginProp.GetString();
            return !string.IsNullOrEmpty(_cachedUsername);
        }

        return false;
    }
}