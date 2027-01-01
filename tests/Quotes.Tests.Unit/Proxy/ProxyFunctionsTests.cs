using System.Net;
using System.Reflection;
using System.Text;
using Azure.Core;
using Azure.Identity;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Azure.Functions.Worker;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using Quotes.Tests.Unit.TestDoubles;
using QuotesProxy;

namespace Quotes.Tests.Unit.Proxy;

public class ProxyFunctionsTests
{
    private const string _clientId = "00000000-0000-0000-0000-000000000002";

    [Fact]
    public void HttpTriggers_AllFunctions_ExposeOnlyTheAllowedRoutes()
    {
        // Act
        var routes = typeof(ProxyFunctions).Assembly.GetTypes()
            .SelectMany(t => t.GetMethods())
            .SelectMany(m => m.GetParameters())
            .Select(p => p.GetCustomAttribute<HttpTriggerAttribute>())
            .OfType<HttpTriggerAttribute>()
            .SelectMany(t => (t.Methods ?? ["any"]).Select(method => $"{method} {t.Route}"));

        // Assert
        routes.Should().BeEquivalentTo(
            "get quotes",
            "get quotes/mine",
            "get quotes/{id:int}",
            "post quotes",
            "delete quotes/{id:int}",
            "get collections",
            "post collections",
            "get collections/{id:int}",
            "delete collections/{id:int}",
            "post collections/{id:int}/items",
            "delete collections/{id:int}/items/{quoteId:int}",
            "post auth/login",
            "post auth/refresh",
            "post auth/logout");
    }

    [Fact]
    public async Task ListQuotes_WithQuery_SendsManagedIdentityTokenAndReturnsTotalCount()
    {
        // Arrange
        var handler = new RecordingHandler(() =>
        {
            var response = Json(HttpStatusCode.OK, "[]");
            response.Headers.Add("X-Total-Count", "42");
            return response;
        });
        string[]? scopes = null;
        var functions = Build(handler, context =>
        {
            scopes = context.Scopes;
            return "identity-token";
        });
        var request = Request("GET", query: "?page=2&size=5&search=a%26b");

        // Act
        var result = await functions.ListQuotes(request, CancellationToken.None);

        // Assert
        scopes.Should().Equal($"api://{_clientId}/.default");
        handler.Authorization.Should().Be("Bearer identity-token");
        handler.Uri!.AbsoluteUri.Should().Be("https://api.example.test/api/quotes?page=2&size=5&search=a%26b");
        request.HttpContext.Response.Headers["X-Total-Count"].ToString().Should().Be("42");
        var content = result.Should().BeOfType<ContentResult>().Subject;
        content.StatusCode.Should().Be(200);
        content.Content.Should().Be("[]");
        content.ContentType.Should().Be("application/json; charset=utf-8");
    }

    [Fact]
    public async Task GetQuote_ApiReturns404_SendsManagedIdentityTokenAndPassesStatusBack()
    {
        // Arrange
        var handler = new RecordingHandler(() => new HttpResponseMessage(HttpStatusCode.NotFound));
        var functions = Build(handler, _ => "identity-token");

        // Act
        var result = await functions.GetQuote(Request("GET"), 7, CancellationToken.None);

        // Assert
        handler.Authorization.Should().Be("Bearer identity-token");
        handler.Uri!.AbsolutePath.Should().Be("/api/quotes/7");
        result.Should().BeOfType<ContentResult>().Which.StatusCode.Should().Be(404);
    }

    [Fact]
    public async Task CreateQuote_SignedIn_SendsTheUsersTokenAndBody()
    {
        // Arrange
        const string body = """{"author":"Ada","text":"Hé"}""";
        var handler = new RecordingHandler(() => Json(HttpStatusCode.Created, """{"id":1}"""));
        var functions = Build(handler, _ => throw new InvalidOperationException("identity must not be used"));
        var request = Request("POST", body: body);
        request.Headers[QuotesApiForwarder.UserTokenHeader] = "user-token";

        // Act
        var result = await functions.CreateQuote(request, CancellationToken.None);

        // Assert
        handler.Method.Should().Be(HttpMethod.Post);
        handler.Authorization.Should().Be("Bearer user-token");
        handler.Body.Should().Be(body);
        handler.ContentType.Should().Be("application/json");
        result.Should().BeOfType<ContentResult>().Which.StatusCode.Should().Be(201);
    }

    [Fact]
    public async Task CreateQuote_NoUserToken_SendsNoToken()
    {
        // Arrange
        var handler = new RecordingHandler(() => new HttpResponseMessage(HttpStatusCode.Unauthorized));
        var functions = Build(handler, _ => throw new InvalidOperationException("identity must not be used"));

        // Act
        var result = await functions.CreateQuote(Request("POST", body: "{}"), CancellationToken.None);

        // Assert
        handler.Authorization.Should().BeNull();
        result.Should().BeOfType<ContentResult>().Which.StatusCode.Should().Be(401);
    }

    [Fact]
    public async Task DeleteQuote_SignedIn_SendsTheUsersTokenAndPassesStatusBack()
    {
        // Arrange
        var handler = new RecordingHandler(() => new HttpResponseMessage(HttpStatusCode.NoContent));
        var functions = Build(handler, _ => throw new InvalidOperationException("identity must not be used"));
        var request = Request("DELETE");
        request.Headers[QuotesApiForwarder.UserTokenHeader] = "user-token";

        // Act
        var result = await functions.DeleteQuote(request, 7, CancellationToken.None);

        // Assert
        handler.Method.Should().Be(HttpMethod.Delete);
        handler.Uri!.AbsolutePath.Should().Be("/api/quotes/7");
        handler.Authorization.Should().Be("Bearer user-token");
        result.Should().BeOfType<ContentResult>().Which.StatusCode.Should().Be(204);
    }

    [Fact]
    public async Task ListMyQuotes_SignedIn_SendsTheUsersTokenAndQuery()
    {
        // Arrange
        var handler = new RecordingHandler(() => new HttpResponseMessage(HttpStatusCode.OK));
        var functions = Build(handler, _ => throw new InvalidOperationException("identity must not be used"));
        var request = Request("GET");
        request.QueryString = new QueryString("?page=2&size=12");
        request.Headers[QuotesApiForwarder.UserTokenHeader] = "user-token";

        // Act
        await functions.ListMyQuotes(request, CancellationToken.None);

        // Assert
        handler.Authorization.Should().Be("Bearer user-token");
        handler.Uri!.PathAndQuery.Should().Be("/api/quotes/mine?page=2&size=12");
    }

    [Theory]
    [InlineData("list", "GET", null, "/api/collections")]
    [InlineData("create", "POST", """{"name":"Favourites"}""", "/api/collections")]
    [InlineData("get", "GET", null, "/api/collections/3")]
    [InlineData("delete", "DELETE", null, "/api/collections/3")]
    [InlineData("add", "POST", """{"quoteId":7}""", "/api/collections/3/items")]
    [InlineData("remove", "DELETE", null, "/api/collections/3/items/7")]
    public async Task CollectionCalls_SignedIn_SendTheUsersTokenAndBody(
        string action, string method, string? body, string path)
    {
        // Arrange
        var handler = new RecordingHandler(() => new HttpResponseMessage(HttpStatusCode.Conflict));
        var functions = Build(handler, _ => "identity-token");
        var request = Request(method, body: body);
        request.Headers[QuotesApiForwarder.UserTokenHeader] = "user-token";

        // Act
        var result = action switch
        {
            "list" => await functions.ListCollections(request, CancellationToken.None),
            "create" => await functions.CreateCollection(request, CancellationToken.None),
            "get" => await functions.GetCollection(request, 3, CancellationToken.None),
            "delete" => await functions.DeleteCollection(request, 3, CancellationToken.None),
            "add" => await functions.AddCollectionItem(request, 3, CancellationToken.None),
            _ => await functions.RemoveCollectionItem(request, 3, 7, CancellationToken.None),
        };

        // Assert
        handler.Authorization.Should().Be("Bearer user-token");
        handler.Method.Should().Be(new HttpMethod(method));
        handler.Uri!.AbsolutePath.Should().Be(path);
        handler.Body.Should().Be(body);
        result.Should().BeOfType<ContentResult>().Which.StatusCode.Should().Be(409);
    }

    [Theory]
    [InlineData("login")]
    [InlineData("refresh")]
    [InlineData("logout")]
    public async Task AuthCalls_AnyIncomingToken_SendNoToken(string action)
    {
        // Arrange
        var handler = new RecordingHandler(() => new HttpResponseMessage(HttpStatusCode.NoContent));
        var functions = Build(handler, _ => throw new InvalidOperationException("identity must not be used"));
        var request = Request("POST", body: "{}");
        request.Headers[QuotesApiForwarder.UserTokenHeader] = "user-token";

        // Act
        var result = action switch
        {
            "login" => await functions.Login(request, CancellationToken.None),
            "refresh" => await functions.Refresh(request, CancellationToken.None),
            _ => await functions.Logout(request, CancellationToken.None),
        };

        // Assert
        handler.Authorization.Should().BeNull();
        handler.Uri!.AbsolutePath.Should().Be($"/api/auth/{action}");
        handler.Body.Should().Be("{}");
        result.Should().BeOfType<ContentResult>().Which.StatusCode.Should().Be(204);
    }

    [Theory]
    [InlineData("login")]
    [InlineData("refresh")]
    [InlineData("logout")]
    public async Task AuthCalls_WithCookies_ForwardOnlyTheRefreshCookieAndCsrfHeader(string action)
    {
        // Arrange
        var handler = new RecordingHandler(() => new HttpResponseMessage(HttpStatusCode.NoContent));
        var functions = Build(handler, _ => throw new InvalidOperationException("identity must not be used"));
        var request = Request("POST", body: "{}");
        request.Headers.Cookie = "StaticWebAppsAuthCookie=swa; quotes_refresh=ab%2Bc%2F%3D";
        request.Headers["X-Quotes-Auth"] = "1";

        // Act
        _ = action switch
        {
            "login" => await functions.Login(request, CancellationToken.None),
            "refresh" => await functions.Refresh(request, CancellationToken.None),
            _ => await functions.Logout(request, CancellationToken.None),
        };

        // Assert
        handler.Cookie.Should().Be("quotes_refresh=ab%2Bc%2F%3D");
        handler.CsrfHeader.Should().Be("1");
    }

    [Fact]
    public async Task Refresh_ApiSetsCookie_ReturnsItToTheBrowser()
    {
        // Arrange
        const string cookie = "quotes_refresh=new; path=/api/auth; secure; samesite=strict; httponly";
        var handler = new RecordingHandler(() =>
        {
            var response = Json(HttpStatusCode.OK, "{}");
            response.Headers.Add("Set-Cookie", cookie);
            return response;
        });
        var functions = Build(handler, _ => throw new InvalidOperationException("identity must not be used"));
        var request = Request("POST", body: "{}");

        // Act
        await functions.Refresh(request, CancellationToken.None);

        // Assert
        request.HttpContext.Response.Headers.SetCookie.ToArray().Should().Equal(cookie);
    }

    [Fact]
    public async Task ListQuotes_WithCookies_ForwardsNeitherCookieNorCsrfHeader()
    {
        // Arrange
        var handler = new RecordingHandler(() => Json(HttpStatusCode.OK, "[]"));
        var functions = Build(handler, _ => "identity-token");
        var request = Request("GET");
        request.Headers.Cookie = "quotes_refresh=secret";
        request.Headers["X-Quotes-Auth"] = "1";

        // Act
        await functions.ListQuotes(request, CancellationToken.None);

        // Assert
        handler.Cookie.Should().BeNull();
        handler.CsrfHeader.Should().BeNull();
    }

    [Fact]
    public void AddQuotesApiClient_PrimaryHandler_DoesNotStoreCookies()
    {
        // Arrange
        using var services = new ServiceCollection().AddQuotesApiClient().BuildServiceProvider();

        // Act
        var handler = services.GetRequiredService<IHttpMessageHandlerFactory>()
            .CreateHandler(nameof(QuotesApiForwarder));
        while (handler is DelegatingHandler { InnerHandler: { } inner })
            handler = inner;

        // Assert
        var cookies = handler switch
        {
            SocketsHttpHandler sockets => sockets.UseCookies,
            HttpClientHandler client => client.UseCookies,
            _ => throw new InvalidOperationException($"Unexpected handler {handler.GetType()}"),
        };
        cookies.Should().BeFalse();
    }

    [Fact]
    public async Task ListQuotes_IdentityUnavailable_Returns502WithoutCallingTheApi()
    {
        // Arrange
        var handler = new RecordingHandler(() => Json(HttpStatusCode.OK, "[]"));
        var functions = Build(handler, _ => throw new CredentialUnavailableException("no identity"));

        // Act
        var result = await functions.ListQuotes(Request("GET"), CancellationToken.None);

        // Assert
        handler.Calls.Should().Be(0);
        result.Should().BeOfType<ObjectResult>().Which.StatusCode.Should().Be(502);
    }

    [Fact]
    public async Task ListQuotes_ApiUnreachable_Returns502()
    {
        // Arrange
        var handler = new RecordingHandler(() => throw new HttpRequestException("refused"));
        var functions = Build(handler, _ => "identity-token");

        // Act
        var result = await functions.ListQuotes(Request("GET"), CancellationToken.None);

        // Assert
        result.Should().BeOfType<ObjectResult>().Which.StatusCode.Should().Be(502);
    }

    [Fact]
    public async Task ListQuotes_ApiTimesOut_Returns504()
    {
        // Arrange
        var handler = new RecordingHandler(() => throw new TaskCanceledException("timeout"));
        var functions = Build(handler, _ => "identity-token");

        // Act
        var result = await functions.ListQuotes(Request("GET"), CancellationToken.None);

        // Assert
        result.Should().BeOfType<ObjectResult>().Which.StatusCode.Should().Be(504);
    }

    private static ProxyFunctions Build(HttpMessageHandler handler, Func<TokenRequestContext, string> getToken)
    {
        var credential = DelegatedTokenCredential.Create(
            (context, _) => new AccessToken(getToken(context), DateTimeOffset.MaxValue));
        var http = new HttpClient(handler) { BaseAddress = new Uri("https://api.example.test") };
        var options = Options.Create(new QuotesApiOptions { BaseUrl = http.BaseAddress, ClientId = _clientId });
        return new ProxyFunctions(new QuotesApiForwarder(
            http, credential, options, NullLogger<QuotesApiForwarder>.Instance));
    }

    // Every request carries an Authorization header, as Static Web Apps adds one; it must never reach the API.
    private static HttpRequest Request(string method, string query = "", string? body = null)
    {
        var request = new DefaultHttpContext().Request;
        request.Method = method;
        request.QueryString = new QueryString(query);
        request.Headers.Authorization = "Bearer static-web-apps-token";
        if (body is not null)
        {
            request.ContentType = "application/json";
            request.Body = new MemoryStream(Encoding.UTF8.GetBytes(body));
        }

        return request;
    }

    private static HttpResponseMessage Json(HttpStatusCode status, string body) =>
        new(status) { Content = new StringContent(body, Encoding.UTF8, "application/json") };
}
