using CustomerSupport.AssignmentWorker.Assignment;
using CustomerSupport.AssignmentWorker.Persistence;
using CustomerSupport.AssignmentWorker.Persistence.Entities;
using CustomerSupport.Contracts.Events;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.Extensions.Logging.Abstractions;

namespace CustomerSupport.SupportApi.Tests;

public sealed class TicketAssignmentProcessorTests
{
    [Fact]
    public async Task AssignsNewTicketToDefaultGroupAndPublishesChange()
    {
        var ticketId = Guid.NewGuid();
        var factory = await CreateContextFactoryAsync(ticketId);
        var publisher = new RecordingTicketChangedPublisher();
        var processor = CreateProcessor(factory, publisher);

        var outcome = await processor.ProcessAsync(CreateMessage(ticketId), CancellationToken.None);

        Assert.Equal(AssignmentOutcome.Assigned, outcome);
        await using var dbContext = await factory.CreateDbContextAsync();
        var ticket = await dbContext.Tickets.SingleAsync();
        var group = await dbContext.SupportGroups.SingleAsync();
        var history = await dbContext.TicketHistory.SingleAsync();
        Assert.Equal("Assigned", ticket.Status);
        Assert.Equal(group.SupportGroupId, ticket.AssignedGroupId);
        Assert.Equal(TicketAssignmentProcessor.DefaultGroupName, group.Name);
        Assert.Equal("New", history.OldStatus);
        Assert.Equal("Assigned", history.NewStatus);
        Assert.Equal(group.SupportGroupId, history.NewAssignedGroupId);
        Assert.Equal(TicketAssignmentProcessor.AssignmentChangeType, history.ChangeType);
        Assert.Single(publisher.Messages);
        Assert.Equal(group.SupportGroupId, publisher.Messages[0].AssignedGroupId);
        Assert.Equal("Assigned", publisher.Messages[0].Status);
    }

    [Fact]
    public async Task ReusesExistingDefaultGroup()
    {
        var ticketId = Guid.NewGuid();
        var groupId = Guid.NewGuid();
        var factory = await CreateContextFactoryAsync(ticketId);
        await using (var dbContext = await factory.CreateDbContextAsync())
        {
            dbContext.SupportGroups.Add(new SupportGroup
            {
                SupportGroupId = groupId,
                Name = TicketAssignmentProcessor.DefaultGroupName
            });
            await dbContext.SaveChangesAsync();
        }

        var processor = CreateProcessor(factory, new RecordingTicketChangedPublisher());
        var outcome = await processor.ProcessAsync(CreateMessage(ticketId), CancellationToken.None);

        Assert.Equal(AssignmentOutcome.Assigned, outcome);
        await using var verifyContext = await factory.CreateDbContextAsync();
        Assert.Equal(groupId, (await verifyContext.Tickets.SingleAsync()).AssignedGroupId);
        Assert.Equal(1, await verifyContext.SupportGroups.CountAsync());
    }

    [Fact]
    public async Task DuplicateMessageDoesNotCreateAnotherHistoryEntry()
    {
        var ticketId = Guid.NewGuid();
        var factory = await CreateContextFactoryAsync(ticketId);
        var publisher = new RecordingTicketChangedPublisher();
        var processor = CreateProcessor(factory, publisher);
        var message = CreateMessage(ticketId);

        Assert.Equal(
            AssignmentOutcome.Assigned,
            await processor.ProcessAsync(message, CancellationToken.None));
        Assert.Equal(
            AssignmentOutcome.Duplicate,
            await processor.ProcessAsync(message, CancellationToken.None));

        await using var dbContext = await factory.CreateDbContextAsync();
        Assert.Equal(1, await dbContext.TicketHistory.CountAsync());
        Assert.Equal(2, publisher.Messages.Count);
    }

    [Fact]
    public async Task FailedChangePublishCanBeRetriedWithoutRepeatingAssignment()
    {
        var ticketId = Guid.NewGuid();
        var factory = await CreateContextFactoryAsync(ticketId);
        var publisher = new RecordingTicketChangedPublisher
        {
            Failure = new InvalidOperationException("Simulated broker outage.")
        };
        var processor = CreateProcessor(factory, publisher);
        var message = CreateMessage(ticketId);

        await Assert.ThrowsAsync<InvalidOperationException>(
            () => processor.ProcessAsync(message, CancellationToken.None));

        publisher.Failure = null;
        Assert.Equal(
            AssignmentOutcome.Duplicate,
            await processor.ProcessAsync(message, CancellationToken.None));

        await using var dbContext = await factory.CreateDbContextAsync();
        Assert.Equal("Assigned", (await dbContext.Tickets.SingleAsync()).Status);
        Assert.Equal(1, await dbContext.TicketHistory.CountAsync());
        Assert.Single(publisher.Messages);
    }

    [Fact]
    public async Task RejectsInvalidAndUnknownTicketMessages()
    {
        var factory = await CreateContextFactoryAsync();
        var publisher = new RecordingTicketChangedPublisher();
        var processor = CreateProcessor(factory, publisher);

        Assert.Equal(
            AssignmentOutcome.InvalidMessage,
            await processor.ProcessAsync(
                CreateMessage(Guid.Empty),
                CancellationToken.None));
        Assert.Equal(
            AssignmentOutcome.TicketMissing,
            await processor.ProcessAsync(
                CreateMessage(Guid.NewGuid()),
                CancellationToken.None));

        await using var dbContext = await factory.CreateDbContextAsync();
        Assert.Empty(await dbContext.SupportGroups.ToListAsync());
        Assert.Empty(await dbContext.TicketHistory.ToListAsync());
        Assert.Empty(publisher.Messages);
    }

    private static TicketAssignmentProcessor CreateProcessor(
        IDbContextFactory<AssignmentDbContext> factory,
        RecordingTicketChangedPublisher publisher) =>
        new(factory, publisher, NullLogger<TicketAssignmentProcessor>.Instance);

    private static async Task<IDbContextFactory<AssignmentDbContext>> CreateContextFactoryAsync(
        Guid? ticketId = null)
    {
        var options = new DbContextOptionsBuilder<AssignmentDbContext>()
            .UseInMemoryDatabase(Guid.NewGuid().ToString())
            .Options;
        var factory = new TestAssignmentDbContextFactory(options);

        if (ticketId is not null && ticketId != Guid.Empty)
        {
            var submitterId = Guid.NewGuid();
            await using var dbContext = await factory.CreateDbContextAsync();
            dbContext.Users.Add(new User { UserId = submitterId });
            dbContext.Tickets.Add(new Ticket
            {
                TicketId = ticketId.Value,
                SubmittedByUserId = submitterId,
                Status = "New",
                UpdatedAt = DateTimeOffset.UtcNow
            });
            await dbContext.SaveChangesAsync();
        }

        return factory;
    }

    private static TicketCreatedEvent CreateMessage(Guid ticketId) =>
        new(
            ticketId,
            Guid.NewGuid(),
            "Unable to access the customer portal.",
            "Normal",
            "New",
            DateTimeOffset.UtcNow);

    private sealed class TestAssignmentDbContextFactory(
        DbContextOptions<AssignmentDbContext> options)
        : IDbContextFactory<AssignmentDbContext>
    {
        public AssignmentDbContext CreateDbContext() => new(options);

        public Task<AssignmentDbContext> CreateDbContextAsync(
            CancellationToken cancellationToken = default) =>
            Task.FromResult(CreateDbContext());
    }

    private sealed class RecordingTicketChangedPublisher : ITicketChangedPublisher
    {
        public List<TicketChangedEvent> Messages { get; } = [];

        public Exception? Failure { get; set; }

        public Task PublishAsync(
            TicketChangedEvent message,
            CancellationToken cancellationToken)
        {
            if (Failure is not null)
            {
                throw Failure;
            }

            Messages.Add(message);
            return Task.CompletedTask;
        }
    }
}
