namespace Quotes.Tests.Integration.Infrastructure;

public static class AuthCookie
{
    public const string Name = "quotes_refresh";
    public const string CsrfHeader = "X-Quotes-Auth";

    public static string SetCookie(HttpResponseMessage response) =>
        response.Headers.GetValues("Set-Cookie")
            .Single(c => c.StartsWith(Name + "=", StringComparison.Ordinal));

    public static string ReadToken(HttpResponseMessage response) =>
        Uri.UnescapeDataString(SetCookie(response).Split(';')[0][(Name.Length + 1)..]);

    // The test server is http, so the client's cookie jar would never send a Secure cookie.
    public static HttpRequestMessage Request(string action, string? token, bool csrfHeader = true)
    {
        var request = new HttpRequestMessage(HttpMethod.Post, $"/api/auth/{action}");
        if (token is not null) request.Headers.Add("Cookie", $"{Name}={Uri.EscapeDataString(token)}");
        if (csrfHeader) request.Headers.Add(CsrfHeader, "1");
        return request;
    }

    public static Task<HttpResponseMessage> RefreshAsync(HttpClient client, string? token) =>
        client.SendAsync(Request("refresh", token));

    public static Task<HttpResponseMessage> LogoutAsync(HttpClient client, string? token) =>
        client.SendAsync(Request("logout", token));
}
