using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.DependencyInjection;

namespace Quotes.Tests.Integration.Auth;

// Fails when a MapPost/MapPut/MapDelete has no named policy or .AllowAnonymous().
public class EndpointPolicyGuardTests
{
    [Fact]
    public async Task EveryMutatingEndpoint_NamesAPolicy_OrIsExplicitlyPublic()
    {
        await using var factory = TestAuth.CreateFactory();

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
