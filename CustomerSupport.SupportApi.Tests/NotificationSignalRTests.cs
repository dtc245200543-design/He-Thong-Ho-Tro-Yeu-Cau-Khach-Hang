using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using CustomerSupport.Contracts.Security;
using CustomerSupport.NotificationService.Hubs;
using CustomerSupport.NotificationService.Notifications;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Http.Connections;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.SignalR.Client;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.IdentityModel.Tokens;

namespace CustomerSupport.SupportApi.Tests;

public sealed class NotificationSignalRTests(NotificationServiceFactory factory)
    : IClassFixture<NotificationServiceFactory>
{
    [Fact]
    public async Task RejectsAnonymousHubConnections()
    {
        using var client = factory.CreateClient();
        using var request = new HttpRequestMessage(
            HttpMethod.Post,
            "/hubs/ticket-notifications/negotiate?negotiateVersion=1");

        using var response = await client.SendAsync(request);

        Assert.Equal(System.Net.HttpStatusCode.Unauthorized, response.StatusCode);
    }

    [Fact]
    public async Task SendsTicketNotificationsOnlyToUserAndSupportGroupRecipients()
    {
        var submitterId = Guid.NewGuid();
        var assignedUserId = Guid.NewGuid();
        var supportGroupId = Guid.NewGuid();
        var unrelatedUserId = Guid.NewGuid();
        var submitter = CreateConnection(submitterId);
        var assignedUser = CreateConnection(assignedUserId);
        var supportGroupMember = CreateConnection(Guid.NewGuid(), supportGroupId);
        var unrelatedUser = CreateConnection(unrelatedUserId, Guid.NewGuid());

        var submitterNotification = CaptureNotification(submitter);
        var assignedUserNotification = CaptureNotification(assignedUser);
        var groupNotification = CaptureNotification(supportGroupMember);
        var unrelatedNotification = CaptureNotification(unrelatedUser);

        var connections = new[]
        {
            submitter,
            assignedUser,
            supportGroupMember,
            unrelatedUser
        };

        try
        {
            await Task.WhenAll(connections.Select(connection => connection.StartAsync()));

            var dispatcher = factory.Services.GetRequiredService<INotificationDispatcher>();
            var notification = new TicketNotification(
                Guid.NewGuid(),
                "Assigned",
                DateTimeOffset.UtcNow,
                [submitterId, assignedUserId],
                supportGroupId);
            await dispatcher.DispatchAsync(notification, CancellationToken.None);

            var received = await Task.WhenAll(
                submitterNotification.Task,
                assignedUserNotification.Task,
                groupNotification.Task).WaitAsync(TimeSpan.FromSeconds(5));
            Assert.All(received, item =>
            {
                Assert.Equal(notification.TicketId, item.TicketId);
                Assert.Equal(notification.Status, item.Status);
                Assert.Equal(notification.ChangedAt, item.ChangedAt);
                Assert.Equal(notification.RecipientUserIds, item.RecipientUserIds);
                Assert.Equal(notification.AssignedGroupId, item.AssignedGroupId);
            });

            var unrelatedResult = await Task.WhenAny(
                unrelatedNotification.Task,
                Task.Delay(TimeSpan.FromMilliseconds(300)));
            Assert.NotSame(unrelatedNotification.Task, unrelatedResult);
        }
        finally
        {
            await Task.WhenAll(connections.Select(StopConnectionAsync));
        }
    }

    private HubConnection CreateConnection(Guid userId, Guid? supportGroupId = null)
    {
        var connection = new HubConnectionBuilder()
            .WithUrl(
                new Uri(factory.Server.BaseAddress, "/hubs/ticket-notifications"),
                options =>
                {
                    options.Transports = HttpTransportType.LongPolling;
                    options.HttpMessageHandlerFactory = _ => factory.Server.CreateHandler();
                    options.AccessTokenProvider = () =>
                        Task.FromResult<string?>(CreateTestToken(userId, supportGroupId));
                })
            .Build();
        return connection;
    }

    private static string CreateTestToken(Guid userId, Guid? supportGroupId)
    {
        var claims = new List<Claim>
        {
            new(ClaimTypes.NameIdentifier, userId.ToString("D"))
        };
        if (supportGroupId is { } groupId)
        {
            claims.Add(new Claim(
                TicketNotificationsHub.SupportGroupClaimType,
                groupId.ToString("D")));
        }

        var jwtOptions = JwtOptions.FromValues(
            "CustomerSupport.Tests",
            "CustomerSupport.Tests.Client",
            "test-only-signing-key-that-is-long-enough");
        var token = new JwtSecurityToken(
            issuer: jwtOptions.Issuer,
            audience: jwtOptions.Audience,
            claims: claims,
            expires: DateTime.UtcNow.AddMinutes(5),
            signingCredentials: new SigningCredentials(
                new SymmetricSecurityKey(jwtOptions.GetSigningKeyBytes()),
                SecurityAlgorithms.HmacSha256));
        return new JwtSecurityTokenHandler().WriteToken(token);
    }

    private static TaskCompletionSource<TicketNotification> CaptureNotification(
        HubConnection connection)
    {
        var notification = new TaskCompletionSource<TicketNotification>(
            TaskCreationOptions.RunContinuationsAsynchronously);
        connection.On<TicketNotification>(
            SignalRNotificationDispatcher.TicketChangedMethod,
            message => notification.TrySetResult(message));
        return notification;
    }

    private static async Task StopConnectionAsync(HubConnection connection)
    {
        if (connection.State != HubConnectionState.Disconnected)
        {
            await connection.StopAsync();
        }

        await connection.DisposeAsync();
    }
}

public sealed class NotificationServiceFactory
    : WebApplicationFactory<CustomerSupport.NotificationService.Program>
{
    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.UseSetting("NotificationService:RunRabbitMqConsumer", "false");
        builder.UseSetting("Authentication:Issuer", "CustomerSupport.Tests");
        builder.UseSetting("Authentication:Audience", "CustomerSupport.Tests.Client");
        builder.UseSetting(
            "Authentication:SigningKey",
            "test-only-signing-key-that-is-long-enough");
    }
}
