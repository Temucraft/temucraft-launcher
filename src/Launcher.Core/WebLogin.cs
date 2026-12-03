using System.Text.Json;

namespace Launcher.Core;

/// <summary>
/// Opens the server's websites (AoWoW, the register page...) already logged in (server/web-login.py). Before opening a
/// site's page, the launcher POSTs <c>action=link&amp;url=...</c> to SERVER_URL/web-login with the launcher login it
/// already uses for the files and the character summary. For a site the server knows it answers with a one-time
/// address on that site (the token after "#", single use, 60 seconds), which the browser opens: the site sets its own
/// cookie and shows the page. Anything else (no web-login on the server, a site it doesn't list, no answer) opens the
/// plain address, so the site asks for its username and password as before. The one-time address is never logged.
/// </summary>
public static class WebLogin
{
    public const string ServerPath = "web-login";

    /// <summary>The address to open: the server's one-time address for <paramref name="url"/>, or <paramref name="url"/>
    /// itself. Never throws. <paramref name="post"/>: POST the form to web-login (the launcher login's request).</summary>
    public static async Task<string> LinkAsync(Func<IReadOnlyDictionary<string, string>, CancellationToken, Task<ServerAnswer>> post,
        string url, CancellationToken token = default)
    {
        if (!Uri.TryCreate(url, UriKind.Absolute, out Uri? target) || (target.Scheme != Uri.UriSchemeHttps && target.Scheme != Uri.UriSchemeHttp))
            return url;
        try
        {
            ServerAnswer answer = await post(new Dictionary<string, string> { ["action"] = "link", ["url"] = target.ToString() }, token);
            if (ReadLinkAnswer(target, answer) is { } link) return link;
            if (answer.Status != 404) Logger.Info($"Web login for {target.Host}: the server answered {answer.Status}; opening the page without it", toWindow: false);
        }
        catch (Exception error)
        {
            Logger.Info($"Web login for {target.Host}: {(error is OperationCanceledException ? "no answer in time" : error.Message)}; opening the page without it", toWindow: false);
        }
        return url;
    }

    /// <summary>The one-time address in the server's answer, only when it is on the same site (scheme, host and port)
    /// as the page asked for; else null.</summary>
    public static string? ReadLinkAnswer(Uri target, ServerAnswer answer)
    {
        if (answer.Status != 200) return null;
        try
        {
            using JsonDocument doc = JsonDocument.Parse(answer.Body);
            if (doc.RootElement.ValueKind != JsonValueKind.Object || !doc.RootElement.TryGetProperty("url", out JsonElement value)
                || value.ValueKind != JsonValueKind.String || !Uri.TryCreate(value.GetString(), UriKind.Absolute, out Uri? link))
                return null;
            bool sameSite = link.Scheme == target.Scheme && string.Equals(link.Host, target.Host, StringComparison.OrdinalIgnoreCase)
                            && link.Port == target.Port && link.UserInfo.Length == 0;
            return sameSite ? link.ToString() : null;
        }
        catch (JsonException) { return null; }
    }
}
