using CustomerSupport.AssignmentWorker.Persistence;
using CustomerSupport.AssignmentWorker.Persistence.Entities;
using CustomerSupport.Contracts.Events;
using Microsoft.EntityFrameworkCore;
using Npgsql;

namespace CustomerSupport.AssignmentWorker.Assignment;

public sealed class TicketAssignmentProcessor(
    IDbContextFactory<AssignmentDbContext> dbContextFactory,
    ITicketChangedPublisher ticketChangedPublisher,
    ILogger<TicketAssignmentProcessor> logger)
{
    public const string DefaultGroupName = "Nhóm hỗ trợ chung";
    public const string AssignmentChangeType = "AssignedByWorker";

    private static readonly Guid DefaultGroupId = new("dd396cd7-8cb7-44b3-bdad-5ba480969f8b");

    public async Task<AssignmentOutcome> ProcessAsync(
        TicketCreatedEvent message,
        CancellationToken cancellationToken)
    {
        if (!IsValid(message))
        {
            return AssignmentOutcome.InvalidMessage;
        }

        await using var dbContext =
            await dbContextFactory.CreateDbContextAsync(cancellationToken);
        var ticket = await dbContext.Tickets
            .SingleOrDefaultAsync(
                item => item.TicketId == message.TicketId,
                cancellationToken);

        if (ticket is null)
        {
            return AssignmentOutcome.TicketMissing;
        }

        if (ticket.Status != "New")
        {
            return await HandleDuplicateAsync(dbContext, ticket, cancellationToken);
        }

        if (ticket.AssignedUserId is not null || ticket.AssignedGroupId is not null)
        {
            throw new InvalidOperationException(
                $"New ticket {ticket.TicketId} already has an assignment target.");
        }

        var group = await GetOrCreateDefaultGroupAsync(dbContext, cancellationToken);
        var now = DateTimeOffset.UtcNow;
        ticket.Status = "Assigned";
        ticket.AssignedGroupId = group.SupportGroupId;
        ticket.UpdatedAt = now;

        dbContext.TicketHistory.Add(new TicketHistory
        {
            TicketHistoryId = Guid.NewGuid(),
            TicketId = ticket.TicketId,
            ChangedByUserId = null,
            ChangeType = AssignmentChangeType,
            OldStatus = "New",
            NewStatus = "Assigned",
            NewAssignedGroupId = group.SupportGroupId,
            ChangedAt = now
        });

        await dbContext.SaveChangesAsync(cancellationToken);
        await PublishChangedAsync(ticket, now, cancellationToken);

        logger.LogInformation(
            "Assigned ticket {TicketId} to support group {SupportGroupId}.",
            ticket.TicketId,
            group.SupportGroupId);

        return AssignmentOutcome.Assigned;
    }

    private async Task<AssignmentOutcome> HandleDuplicateAsync(
        AssignmentDbContext dbContext,
        Ticket ticket,
        CancellationToken cancellationToken)
    {
        var hasWorkerAssignment = await dbContext.TicketHistory
            .AsNoTracking()
            .AnyAsync(
                history => history.TicketId == ticket.TicketId
                    && history.ChangeType == AssignmentChangeType
                    && history.NewStatus == "Assigned"
                    && history.NewAssignedGroupId == ticket.AssignedGroupId,
                cancellationToken);

        if (!hasWorkerAssignment)
        {
            logger.LogInformation(
                "Ignoring duplicate ticket-created message for ticket {TicketId}; ticket is already {Status}.",
                ticket.TicketId,
                ticket.Status);
            return AssignmentOutcome.Ignored;
        }

        await PublishChangedAsync(ticket, ticket.UpdatedAt, cancellationToken);
        return AssignmentOutcome.Duplicate;
    }

    private static bool IsValid(TicketCreatedEvent message) =>
        message.TicketId != Guid.Empty
        && message.SubmittedByUserId != Guid.Empty
        && !string.IsNullOrWhiteSpace(message.Content)
        && !string.IsNullOrWhiteSpace(message.Priority)
        && message.Status == "New"
        && message.CreatedAt != default;

    private async Task<SupportGroup> GetOrCreateDefaultGroupAsync(
        AssignmentDbContext dbContext,
        CancellationToken cancellationToken)
    {
        var group = await dbContext.SupportGroups
            .SingleOrDefaultAsync(
                item => item.Name == DefaultGroupName,
                cancellationToken);
        if (group is not null)
        {
            return group;
        }

        group = new SupportGroup
        {
            SupportGroupId = DefaultGroupId,
            Name = DefaultGroupName
        };
        dbContext.SupportGroups.Add(group);

        try
        {
            await dbContext.SaveChangesAsync(cancellationToken);
            return group;
        }
        catch (DbUpdateException exception) when (IsUniqueViolation(exception))
        {
            dbContext.Entry(group).State = EntityState.Detached;
            group = await dbContext.SupportGroups
                .SingleOrDefaultAsync(
                    item => item.Name == DefaultGroupName,
                    cancellationToken);
            if (group is not null)
            {
                return group;
            }

            throw;
        }
    }

    private async Task PublishChangedAsync(
        Ticket ticket,
        DateTimeOffset changedAt,
        CancellationToken cancellationToken)
    {
        await ticketChangedPublisher.PublishAsync(
            new TicketChangedEvent(
                ticket.TicketId,
                ticket.SubmittedByUserId,
                ticket.Status,
                ticket.AssignedUserId,
                ticket.AssignedGroupId,
                changedAt),
            cancellationToken);
    }

    private static bool IsUniqueViolation(DbUpdateException exception) =>
        exception.GetBaseException() is PostgresException
        {
            SqlState: PostgresErrorCodes.UniqueViolation
        };
}
