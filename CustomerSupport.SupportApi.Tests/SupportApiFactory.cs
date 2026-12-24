using CustomerSupport.SupportApi.Persistence;
using CustomerSupport.SupportApi.Persistence.Entities;
using CustomerSupport.SupportApi.Messaging;
using CustomerSupport.Contracts.Events;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;

namespace CustomerSupport.SupportApi.Tests;

internal sealed class SupportApiFactory : WebApplicationFactory<Program>
{
    private readonly string databaseName = Guid.NewGuid().ToString();
    private readonly RecordingTicketCreatedPublisher publisher;

    public SupportApiFactory(bool publisherFails = false)
    {
        publisher = new RecordingTicketCreatedPublisher(publisherFails);
    }

    public RecordingTicketCreatedPublisher Publisher => publisher;

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.UseEnvironment("Development");
        builder.UseSetting(
            "ConnectionStrings:SupportDatabase",
            "Host=localhost;Database=customersupport_tests;Username=test");
        builder.UseSetting("Authentication:Issuer", "CustomerSupport.Tests");
        builder.UseSetting("Authentication:Audience", "CustomerSupport.Tests.Client");
        builder.UseSetting(
            "Authentication:SigningKey",
            "test-only-signing-key-that-is-long-enough");

        builder.ConfigureServices(services =>
        {
            services.RemoveAll<DbContextOptions<SupportDbContext>>();
            services.RemoveAll<IDbContextOptionsConfiguration<SupportDbContext>>();
            services.RemoveAll<SupportDbContext>();
            services.AddDbContext<SupportDbContext>(options =>
                options.UseInMemoryDatabase(databaseName));
            services.RemoveAll<ITicketCreatedPublisher>();
            services.RemoveAll<ITicketChangedPublisher>();
            services.AddSingleton(publisher);
            services.AddSingleton<ITicketCreatedPublisher>(publisher);
            services.AddSingleton<ITicketChangedPublisher>(publisher);
        });
    }

    public async Task SeedUsersAsync(params Guid[] userIds)
    {
        using var scope = Services.CreateScope();
        var dbContext = scope.ServiceProvider.GetRequiredService<SupportDbContext>();
        await dbContext.Database.EnsureCreatedAsync();
        dbContext.Users.AddRange(userIds.Select(userId => new User { UserId = userId }));
        await dbContext.SaveChangesAsync();
    }

    public async Task SeedAssignedTicketAsync(
        Guid ticketId,
        Guid submitterId,
        Guid assigneeId)
    {
        using var scope = Services.CreateScope();
        var dbContext = scope.ServiceProvider.GetRequiredService<SupportDbContext>();
        dbContext.Tickets.Add(new Ticket
        {
            TicketId = ticketId,
            SubmittedByUserId = submitterId,
            Content = "Existing assigned request",
            Priority = "Normal",
            Status = TicketStatus.Assigned,
            AssignedUserId = assigneeId,
            CreatedAt = DateTimeOffset.UtcNow,
            UpdatedAt = DateTimeOffset.UtcNow
        });
        await dbContext.SaveChangesAsync();
    }
}

internal sealed class RecordingTicketCreatedPublisher(bool fails)
    : ITicketCreatedPublisher, ITicketChangedPublisher
{
    private readonly List<TicketCreatedEvent> messages = [];
    private readonly List<TicketChangedEvent> changedMessages = [];

    public IReadOnlyList<TicketCreatedEvent> Messages => messages;

    public IReadOnlyList<TicketChangedEvent> ChangedMessages => changedMessages;

    public Task PublishAsync(TicketCreatedEvent message, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        if (fails)
        {
            throw new RabbitMqPublishException(
                "RabbitMQ did not confirm the ticket-created message.",
                new IOException("Broker is unavailable."));
        }

        messages.Add(message);
        return Task.CompletedTask;
    }

    public Task PublishAsync(TicketChangedEvent message, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        if (fails)
        {
            throw new RabbitMqPublishException(
                "RabbitMQ did not confirm the ticket-changed message.",
                new IOException("Broker is unavailable."));
        }

        changedMessages.Add(message);
        return Task.CompletedTask;
    }
}
