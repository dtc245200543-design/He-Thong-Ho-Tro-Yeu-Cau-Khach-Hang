using System.Security.Claims;
using System.Text.Encodings.Web;
using CustomerSupport.NotificationService.Hubs;
using CustomerSupport.NotificationService.Notifications;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http.Connections;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.SignalR.Client;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace CustomerSupport.SupportApi.Tests;

public sealed class NotificationSignalRTests(NotificationServiceFactory factory)
    : IClassFixture<NotificationServiceFactory>
{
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
                    options.Headers["X-Test-User"] = userId.ToString("D");
                    if (supportGroupId is not null)
                    {
                        options.Headers["X-Test-Support-Group"] =
                            supportGroupId.Value.ToString("D");
                    }
                })
            .Build();
        return connection;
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
        builder.ConfigureTestServices(services =>
        {
            services.AddAuthentication(options =>
            {
                options.DefaultAuthenticateScheme = TestAuthenticationHandler.SchemeName;
                options.DefaultChallengeScheme = TestAuthenticationHandler.SchemeName;
            }).AddScheme<AuthenticationSchemeOptions, TestAuthenticationHandler>(
                TestAuthenticationHandler.SchemeName,
                _ => { });
        });
    }
}

public sealed class TestAuthenticationHandler(
    IOptionsMonitor<AuthenticationSchemeOptions> options,
    ILoggerFactory logger,
    UrlEncoder encoder)
    : AuthenticationHandler<AuthenticationSchemeOptions>(options, logger, encoder)
{
    public const string SchemeName = "NotificationTest";

    protected override Task<AuthenticateResult> HandleAuthenticateAsync()
    {
        var userId = Request.Headers["X-Test-User"].ToString();
        if (!Guid.TryParse(userId, out var parsedUserId))
        {
            return Task.FromResult(AuthenticateResult.NoResult());
        }

        var claims = new List<Claim>
        {
            new(ClaimTypes.NameIdentifier, parsedUserId.ToString("D"))
        };
        var supportGroupId = Request.Headers["X-Test-Support-Group"].ToString();
        if (Guid.TryParse(supportGroupId, out var parsedGroupId))
        {
            claims.Add(new Claim(
                TicketNotificationsHub.SupportGroupClaimType,
                parsedGroupId.ToString("D")));
        }

        var identity = new ClaimsIdentity(claims, SchemeName);
        var principal = new ClaimsPrincipal(identity);
        var ticket = new AuthenticationTicket(principal, SchemeName);
        return Task.FromResult(AuthenticateResult.Success(ticket));
    }
}
