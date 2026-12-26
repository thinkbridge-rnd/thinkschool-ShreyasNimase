using System.Net;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json;
using Quotes.Tests.Integration.Infrastructure;
using QuotesApi.Dtos;

namespace Quotes.Tests.Integration;

public abstract class AuthEndpointsTests
{
    protected abstract QuotesApiFactory CreateFactory();

    private const string _email = "ada@test.local";
    private const string _password = "right-pw";

    [Fact]
    public async Task Login_ValidCredentials_ReturnsAccessTokenAndRefreshCookie()
    {
        await using var factory = CreateFactory();
        await factory.CreateUserAsync(_email, _password);
        var client = factory.CreateClient();

        var response = await QuotesApiFactory.LoginAsync(client, _email, _password);

        response.StatusCode.Should().Be(HttpStatusCode.OK);
        using var json = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        json.RootElement.GetProperty("access_token").GetString().Should().NotBeNullOrWhiteSpace();
        json.RootElement.TryGetProperty("refresh_token", out _).Should().BeFalse();
        AuthCookie.ReadToken(response).Should().NotBeNullOrWhiteSpace();
        AuthCookie.SetCookie(response).ToLowerInvariant().Split("; ").Should()
            .Contain(["httponly", "secure", "samesite=strict", "path=/api/auth", "max-age=604800"]);
    }

    [Fact]
    public async Task Login_WrongPassword_Returns401()
    {
        await using var factory = CreateFactory();
        await factory.CreateUserAsync(_email, _password);
        var client = factory.CreateClient();

        var response = await QuotesApiFactory.LoginAsync(client, _email, "wrong-pw");

        response.StatusCode.Should().Be(HttpStatusCode.Unauthorized);
    }

    [Fact]
    public async Task Login_EmptyBody_Returns400ValidationProblem()
    {
        await using var factory = CreateFactory();
        var client = factory.CreateClient();

        var response = await client.PostAsync("/api/auth/login",
            new StringContent("{}", Encoding.UTF8, "application/json"));

        response.StatusCode.Should().Be(HttpStatusCode.BadRequest);
        response.Content.Headers.ContentType!.MediaType.Should().Be("application/problem+json");

        using var json = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        var errors = json.RootElement.GetProperty("errors");
        errors.TryGetProperty("email", out _).Should().BeTrue();
        errors.TryGetProperty("password", out _).Should().BeTrue();
    }

    [Fact]
    public async Task RefreshThenLogout_ValidChain_RotatesThenRevokes()
    {
        await using var factory = CreateFactory();
        await factory.CreateUserAsync(_email, _password);
        var client = factory.CreateClient();
        var r1 = AuthCookie.ReadToken(await QuotesApiFactory.LoginAsync(client, _email, _password));

        var refresh = await AuthCookie.RefreshAsync(client, r1);
        refresh.StatusCode.Should().Be(HttpStatusCode.OK);
        var r2 = AuthCookie.ReadToken(refresh);
        r2.Should().NotBe(r1);

        var logout = await AuthCookie.LogoutAsync(client, r2);
        logout.StatusCode.Should().Be(HttpStatusCode.NoContent);
        AuthCookie.ReadToken(logout).Should().BeEmpty();

        var afterLogout = await AuthCookie.RefreshAsync(client, r2);
        afterLogout.StatusCode.Should().Be(HttpStatusCode.Unauthorized);
    }

    [Theory]
    [InlineData("refresh")]
    [InlineData("logout")]
    public async Task CookieEndpoint_MissingCsrfHeader_Returns400AndKeepsTokenActive(string action)
    {
        await using var factory = CreateFactory();
        await factory.CreateUserAsync(_email, _password);
        var client = factory.CreateClient();
        var r1 = AuthCookie.ReadToken(await QuotesApiFactory.LoginAsync(client, _email, _password));

        var response = await client.SendAsync(AuthCookie.Request(action, r1, csrfHeader: false));

        response.StatusCode.Should().Be(HttpStatusCode.BadRequest);
        response.Content.Headers.ContentType!.MediaType.Should().Be("application/problem+json");
        (await AuthCookie.RefreshAsync(client, r1)).StatusCode.Should().Be(HttpStatusCode.OK);
    }
}
