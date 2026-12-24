using System.Text.Json;
using CustomerSupport.AssignmentWorker.Assignment;
using CustomerSupport.AssignmentWorker.Consumers;
using CustomerSupport.AssignmentWorker.Messaging;
using CustomerSupport.AssignmentWorker.Persistence;
using CustomerSupport.Contracts.Events;
using CustomerSupport.SupportApi.Contracts;
using CustomerSupport.SupportApi.Messaging;
using CustomerSupport.SupportApi.Persistence;
using CustomerSupport.SupportApi.Persistence.Entities;
using CustomerSupport.SupportApi.Services;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging.Abstractions;
using RabbitMQ.Client;
using WorkerRabbitMqTopology = CustomerSupport.AssignmentWorker.Messaging.RabbitMqTopology;
using WorkerTicketChangedPublisher = CustomerSupport.AssignmentWorker.Assignment.ITicketChangedPublisher;

namespace CustomerSupport.SupportApi.Tests;

public sealed class AssignmentWorkerIntegrationTests
{
    [AssignmentWorkerIntegrationFact]
    public async Task ApiTicketCreationIsAssignedByWorkerUsingPostgresAndRabbitMq()
    {
        var databaseConnectionString =
            Environment.GetEnvironmentVariable(
                "ConnectionStrings__AssignmentIntegrationTestDatabase")!;
        var rabbitMqUri =
            Environment.GetEnvironmentVariable(
                "ConnectionStrings__AssignmentIntegrationTestRabbitMq")!;
        var ticketId = Guid.Empty;
        var userId = Guid.NewGuid();
        var databaseOptions = new DbContextOptionsBuilder<SupportDbContext>()
            .UseNpgsql(databaseConnectionString)
            .Options;

        await using var apiDbContext = new SupportDbContext(databaseOptions);
        await apiDbContext.Database.MigrateAsync();
        apiDbContext.Users.Add(new User { UserId = userId });
        await apiDbContext.SaveChangesAsync();

        var configuration = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["ConnectionStrings:RabbitMq"] = rabbitMqUri
            })
            .Build();
        await using var ticketCreatedPublisher = new RabbitMqTicketEventPublisher(
            configuration,
            NullLogger<RabbitMqTicketEventPublisher>.Instance);
        var rabbitMqFactory = new ConnectionFactory { Uri = new Uri(rabbitMqUri) };
        await using var rabbitMqConnection = await rabbitMqFactory.CreateConnectionAsync();
        await using var changedEventChannel = await rabbitMqConnection.CreateChannelAsync();
        await changedEventChannel.ExchangeDeclareAsync(
            exchange: WorkerRabbitMqTopology.Exchange,
            type: ExchangeType.Topic,
            durable: true,
            autoDelete: false);
        var changedEventQueue = await changedEventChannel.QueueDeclareAsync(
            queue: string.Empty,
            durable: false,
            exclusive: true,
            autoDelete: true);
        await changedEventChannel.QueueBindAsync(
            queue: changedEventQueue.QueueName,
            exchange: WorkerRabbitMqTopology.Exchange,
            routingKey: WorkerRabbitMqTopology.TicketChangedRoutingKey);

        var workerBuilder = Host.CreateApplicationBuilder();
        workerBuilder.Configuration.AddInMemoryCollection(new Dictionary<string, string?>
        {
            ["ConnectionStrings:RabbitMq"] = rabbitMqUri
        });
        workerBuilder.Services.AddDbContextFactory<AssignmentDbContext>(
            options => options.UseNpgsql(databaseConnectionString));
        workerBuilder.Services.AddSingleton<
            WorkerTicketChangedPublisher,
            RabbitMqTicketChangedPublisher>();
        workerBuilder.Services.AddSingleton<TicketAssignmentProcessor>();
        workerBuilder.Services.AddHostedService<RabbitMqTicketCreatedConsumer>();

        using var workerHost = workerBuilder.Build();
        try
        {
            await workerHost.StartAsync();
            var ticketService = new TicketService(
                apiDbContext,
                ticketCreatedPublisher,
                new RecordingTicketCreatedPublisher(fails: false));
            var createdTicket = await ticketService.CreateAsync(
                new CreateTicketRequest
                {
                    SubmittedByUserId = userId,
                    Content = "Assignment worker integration test",
                    Priority = "Normal"
                },
                CancellationToken.None);
            ticketId = createdTicket.TicketId;

            var deadline = DateTimeOffset.UtcNow.AddSeconds(30);
            while (DateTimeOffset.UtcNow < deadline)
            {
                apiDbContext.ChangeTracker.Clear();
                var ticket = await apiDbContext.Tickets
                    .AsNoTracking()
                    .SingleOrDefaultAsync(item => item.TicketId == ticketId);
                if (ticket?.Status == TicketStatus.Assigned)
                {
                    Assert.NotNull(ticket.AssignedGroupId);
                    var group = await apiDbContext.SupportGroups
                        .AsNoTracking()
                        .SingleAsync(item => item.SupportGroupId == ticket.AssignedGroupId!.Value);
                    Assert.Equal(TicketAssignmentProcessor.DefaultGroupName, group.Name);

                    var history = await apiDbContext.TicketHistory
                        .AsNoTracking()
                        .Where(item => item.TicketId == ticket.TicketId)
                        .ToListAsync();
                    Assert.Contains(
                        history,
                        item => item.ChangeType == TicketAssignmentProcessor.AssignmentChangeType
                            && item.NewStatus == TicketStatus.Assigned
                            && item.NewAssignedGroupId == group.SupportGroupId);

                    var changedEventDeadline = DateTimeOffset.UtcNow.AddSeconds(5);
                    var changedMessage = await changedEventChannel.BasicGetAsync(
                        changedEventQueue.QueueName,
                        autoAck: false);
                    while (changedMessage is null && DateTimeOffset.UtcNow < changedEventDeadline)
                    {
                        await Task.Delay(TimeSpan.FromMilliseconds(100));
                        changedMessage = await changedEventChannel.BasicGetAsync(
                            changedEventQueue.QueueName,
                            autoAck: false);
                    }

                    Assert.NotNull(changedMessage);
                    var changedEvent = JsonSerializer.Deserialize<TicketChangedEvent>(
                        changedMessage.Body.Span,
                        new JsonSerializerOptions(JsonSerializerDefaults.Web));
                    Assert.NotNull(changedEvent);
                    Assert.Equal(ticketId, changedEvent.TicketId);
                    Assert.Equal("Assigned", changedEvent.Status);
                    Assert.Equal(group.SupportGroupId, changedEvent.AssignedGroupId);
                    await changedEventChannel.BasicAckAsync(
                        changedMessage.DeliveryTag,
                        multiple: false);
                    return;
                }

                await Task.Delay(TimeSpan.FromMilliseconds(250));
            }

            throw new TimeoutException(
                "The assignment worker did not update the ticket before the integration test timed out.");
        }
        finally
        {
            await workerHost.StopAsync();
            await using var cleanupContext = new SupportDbContext(databaseOptions);
            var ticketIds = await cleanupContext.Tickets
                .Where(item => item.SubmittedByUserId == userId)
                .Select(item => item.TicketId)
                .ToListAsync();
            var history = await cleanupContext.TicketHistory
                .Where(item => ticketIds.Contains(item.TicketId))
                .ToListAsync();
            cleanupContext.TicketHistory.RemoveRange(history);
            var tickets = await cleanupContext.Tickets
                .Where(item => ticketIds.Contains(item.TicketId))
                .ToListAsync();
            cleanupContext.Tickets.RemoveRange(tickets);

            var user = await cleanupContext.Users
                .SingleOrDefaultAsync(item => item.UserId == userId);
            if (user is not null)
            {
                cleanupContext.Users.Remove(user);
            }

            await cleanupContext.SaveChangesAsync();
        }
    }

}

public sealed class AssignmentWorkerIntegrationFactAttribute : FactAttribute
{
    public AssignmentWorkerIntegrationFactAttribute()
    {
        if (string.IsNullOrWhiteSpace(
                Environment.GetEnvironmentVariable(
                    "ConnectionStrings__AssignmentIntegrationTestDatabase"))
            || string.IsNullOrWhiteSpace(
                Environment.GetEnvironmentVariable(
                    "ConnectionStrings__AssignmentIntegrationTestRabbitMq")))
        {
            Skip =
                "Set dedicated AssignmentIntegrationTestDatabase and AssignmentIntegrationTestRabbitMq connection strings to run the PostgreSQL/RabbitMQ end-to-end test.";
        }
    }
}
