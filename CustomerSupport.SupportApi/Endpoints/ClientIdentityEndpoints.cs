using CustomerSupport.SupportApi.Contracts;
using CustomerSupport.SupportApi.Services;
using Microsoft.AspNetCore.Http.HttpResults;

namespace CustomerSupport.SupportApi.Endpoints;

public static class ClientIdentityEndpoints
{
    public static void MapClientIdentity(this WebApplication app)
    {
        app.MapPost("/auth/register", async Task<Results<Ok<ClientSessionResponse>, Conflict>> (
            ClientCredentialsRequest request,
            ClientIdentityService identity,
            CancellationToken cancellationToken) =>
        {
            var session = await identity.RegisterAsync(request, cancellationToken);
            return session is null
                ? TypedResults.Conflict()
                : TypedResults.Ok(session);
        })
        .WithName("RegisterClient")
        .WithSummary("Register a customer account")
        .ProducesProblem(StatusCodes.Status400BadRequest);

        app.MapPost("/auth/login", async Task<Results<Ok<ClientSessionResponse>, UnauthorizedHttpResult>> (
            ClientCredentialsRequest request,
            ClientIdentityService identity,
            CancellationToken cancellationToken) =>
        {
            var session = await identity.LoginAsync(request, cancellationToken);
            return session is null
                ? TypedResults.Unauthorized()
                : TypedResults.Ok(session);
        })
        .WithName("LoginClient")
        .WithSummary("Sign in to a customer account")
        .ProducesProblem(StatusCodes.Status400BadRequest);
    }
}
