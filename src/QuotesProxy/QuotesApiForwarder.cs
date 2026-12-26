using System.Net.Http.Headers;
using Azure.Core;
using Azure.Identity;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace QuotesProxy;

public sealed class QuotesApiForwarder(HttpClient http, TokenCredential credential,
    IOptions<QuotesApiOptions> options, ILogger<QuotesApiForwarder> logger)
{
    public const string UserTokenHeader = "X-User-Token";
    private const string _totalCountHeader = "X-Total-Count";

    // Both must match the API.
    private const string _refreshCookie = "quotes_refresh";
    private const string _csrfHeader = "X-Quotes-Auth";

    public async Task<IActionResult> ForwardAsync(
        HttpRequest request, string path, UpstreamToken token, CancellationToken ct)
    {
        try
        {
            using var upstream = new HttpRequestMessage(new HttpMethod(request.Method), path + request.QueryString);
            // Static Web Apps replaces the incoming Authorization header, so it is never forwarded.
            upstream.Headers.Authorization = await GetAuthorizationAsync(request, token, ct);
            if (HttpMethods.IsPost(request.Method))
                upstream.Content = CreateBody(request);
            if (path.StartsWith("/api/auth/", StringComparison.Ordinal))
                CopyAuthHeaders(request, upstream);

            using var response = await http.SendAsync(upstream, ct);
            return await ToResultAsync(request.HttpContext.Response, response, ct);
        }
        catch (AuthenticationFailedException ex)
        {
            // No fallback to an anonymous call: that would hide a broken identity.
            logger.LogError(ex, "Could not get a managed identity token");
            return Failure(StatusCodes.Status502BadGateway);
        }
        catch (HttpRequestException ex)
        {
            logger.LogError(ex, "Could not reach the Quotes API");
            return Failure(StatusCodes.Status502BadGateway);
        }
        catch (OperationCanceledException ex) when (!ct.IsCancellationRequested)
        {
            logger.LogError(ex, "The Quotes API timed out");
            return Failure(StatusCodes.Status504GatewayTimeout);
        }
    }

    private async Task<AuthenticationHeaderValue?> GetAuthorizationAsync(
        HttpRequest request, UpstreamToken token, CancellationToken ct)
    {
        switch (token)
        {
            case UpstreamToken.ManagedIdentity:
                var access = await credential.GetTokenAsync(new TokenRequestContext([options.Value.Scope]), ct);
                return new AuthenticationHeaderValue("Bearer", access.Token);
            case UpstreamToken.SignedInUser:
                var userToken = request.Headers[UserTokenHeader].ToString();
                return userToken.Length == 0 ? null : new AuthenticationHeaderValue("Bearer", userToken);
            default:
                return null;
        }
    }

    private static StreamContent CreateBody(HttpRequest request)
    {
        var body = new StreamContent(request.Body);
        body.Headers.TryAddWithoutValidation("Content-Type", request.ContentType);
        return body;
    }

    // Only our cookie is forwarded, never the Static Web Apps ones.
    private static void CopyAuthHeaders(HttpRequest request, HttpRequestMessage upstream)
    {
        if (request.Cookies[_refreshCookie] is { } token)
            upstream.Headers.Add("Cookie", $"{_refreshCookie}={Uri.EscapeDataString(token)}");
        if (request.Headers.TryGetValue(_csrfHeader, out var csrf))
            upstream.Headers.Add(_csrfHeader, csrf.ToString());
    }

    private static async Task<ContentResult> ToResultAsync(
        HttpResponse target, HttpResponseMessage response, CancellationToken ct)
    {
        if (response.Headers.TryGetValues(_totalCountHeader, out var total))
            target.Headers[_totalCountHeader] = total.ToArray();
        if (response.Headers.TryGetValues("Set-Cookie", out var cookies))
            target.Headers.Append("Set-Cookie", cookies.ToArray());

        var body = await response.Content.ReadAsStringAsync(ct);
        return new ContentResult
        {
            StatusCode = (int)response.StatusCode,
            ContentType = response.Content.Headers.ContentType?.ToString(),
            Content = body.Length == 0 ? null : body,
        };
    }

    private static ObjectResult Failure(int status) =>
        new(new ProblemDetails { Status = status, Title = "The quotes service is unavailable." })
        {
            StatusCode = status,
        };
}
