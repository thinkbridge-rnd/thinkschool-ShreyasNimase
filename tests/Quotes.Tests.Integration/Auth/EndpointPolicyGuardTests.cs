using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.DependencyInjection;

namespace Quotes.Tests.Integration.Auth;

// "Policies on every mutating endpoint", checked by a test instead of by memory.
// The fallback policy already makes a forgotten endpoint safe at runtime (401); this test makes
// it visible in review: a new MapPost/MapPut/MapDelete without a named policy or an explicit
// .AllowAnonymous() fails the build and names the route.
public class EndpointPolicyGuardTests
{
    [Fact]
    public async Task EveryMutatingEndpoint_NamesAPolicy_OrIsExplicitlyPublic()
    {
        await using var factory = TestAuth.CreateFactory();

        // Every endpoint the app mapped (Services starts the host, so mapping has run).
        var endpoints = factory.Services.GetRequiredService<EndpointDataSource>()
            .Endpoints.OfType<RouteEndpoint>().ToList();

        var mutating = endpoints
            .Select(e => (Endpoint: e, Methods: e.Metadata.GetMetadata<IHttpMethodMetadata>()?.HttpMethods ?? []))
            .Where(x => x.Methods.Any(m => m != HttpMethods.Get && m != HttpMethods.Head))
            .ToList();

        // Guard the guard: if discovery silently found nothing, the test would pass for nothing.
        Assert.NotEmpty(mutating);

        var unguarded = mutating
            .Where(x =>
            {
                var md = x.Endpoint.Metadata;
                var namesPolicy = md.GetOrderedMetadata<IAuthorizeData>().Any(a => !string.IsNullOrEmpty(a.Policy));
                var isPublic = md.GetMetadata<IAllowAnonymous>() is not null;
                return !namesPolicy && !isPublic;
            })
            .Select(x => $"{string.Join(",", x.Methods)} /{x.Endpoint.RoutePattern.RawText?.TrimStart('/')}")
            .ToList();

        Assert.True(unguarded.Count == 0,
            "Mutating endpoints with no policy and no .AllowAnonymous():\n  " + string.Join("\n  ", unguarded));
    }
}
