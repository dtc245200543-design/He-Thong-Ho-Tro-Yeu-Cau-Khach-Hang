using System.Net;
using System.Net.Http.Json;
using CustomerSupport.SupportApi.Contracts;
using CustomerSupport.SupportApi.Persistence;
using CustomerSupport.SupportApi.Persistence.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace CustomerSupport.SupportApi.Tests;

public sealed class ClientIdentityTests
{
    [Fact]
    public async Task RegistrationCreatesAccountAndLoginIssuesSession()
    {
        using var factory = new SupportApiFactory();
        using var client = factory.CreateClient();
        var credentials = new ClientCredentialsRequest
        {
            Email = "Customer@Example.com",
            Password = "long-enough-passphrase"
        };

        var registration = await client.PostAsJsonAsync("/auth/register", credentials);
        Assert.Equal(HttpStatusCode.OK, registration.StatusCode);
        var session = await registration.Content.ReadFromJsonAsync<ClientSessionResponse>();
        Assert.NotNull(session);
        Assert.NotEqual(Guid.Empty, session.UserId);
        Assert.False(string.IsNullOrWhiteSpace(session.AccessToken));

        using (var scope = factory.Services.CreateScope())
        {
            var dbContext = scope.ServiceProvider.GetRequiredService<SupportDbContext>();
            var user = await dbContext.Users.SingleAsync(item => item.UserId == session.UserId);
            Assert.Equal("customer@example.com", user.Email);
            Assert.NotEqual(credentials.Password, user.PasswordHash);
        }

        var login = await client.PostAsJsonAsync(
            "/auth/login",
            new ClientCredentialsRequest
            {
                Email = "CUSTOMER@example.com",
                Password = credentials.Password
            });
        Assert.Equal(HttpStatusCode.OK, login.StatusCode);
        Assert.Equal(
            session.UserId,
            (await login.Content.ReadFromJsonAsync<ClientSessionResponse>())?.UserId);
    }

    [Fact]
    public async Task RegistrationRejectsDuplicateEmailAndLoginRejectsInvalidPassword()
    {
        using var factory = new SupportApiFactory();
        using var client = factory.CreateClient();
        var credentials = new ClientCredentialsRequest
        {
            Email = $"customer-{Guid.NewGuid():N}@example.com",
            Password = "long-enough-passphrase"
        };

        Assert.Equal(
            HttpStatusCode.OK,
            (await client.PostAsJsonAsync("/auth/register", credentials)).StatusCode);
        Assert.Equal(
            HttpStatusCode.Conflict,
            (await client.PostAsJsonAsync(
                "/auth/register",
                credentials with { Email = credentials.Email.ToUpperInvariant() })).StatusCode);
        Assert.Equal(
            HttpStatusCode.Unauthorized,
            (await client.PostAsJsonAsync(
                "/auth/login",
                credentials with { Password = "incorrect-password" })).StatusCode);
    }
}
