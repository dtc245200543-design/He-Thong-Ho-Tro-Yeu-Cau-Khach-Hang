using CustomerSupport.Contracts.Events;
using CustomerSupport.SupportApi.Contracts;
using CustomerSupport.SupportApi.Messaging;
using CustomerSupport.SupportApi.Persistence;
using CustomerSupport.SupportApi.Persistence.Entities;
using Microsoft.EntityFrameworkCore;

namespace CustomerSupport.SupportApi.Services;

public sealed class TicketService(
    SupportDbContext dbContext,
    ITicketCreatedPublisher ticketCreatedPublisher,
    ITicketChangedPublisher ticketChangedPublisher) : ITicketService
{
    public async Task<TicketDetailResponse> CreateAsync(
        CreateTicketRequest request,
        CancellationToken cancellationToken)
    {
        var submitterExists = await dbContext.Users
            .AnyAsync(user => user.UserId == request.SubmittedByUserId, cancellationToken);
        if (!submitterExists)
        {
            throw new ArgumentException("The submitter does not exist.");
        }

        var now = DateTimeOffset.UtcNow;
        var ticket = new Ticket
        {
            TicketId = Guid.NewGuid(),
            SubmittedByUserId = request.SubmittedByUserId,
            Content = request.Content,
            Priority = request.Priority,
            Status = TicketStatus.New,
            CreatedAt = now,
            UpdatedAt = now
        };

        ticket.History.Add(new TicketHistory
        {
            TicketHistoryId = Guid.NewGuid(),
            ChangedByUserId = request.SubmittedByUserId,
            ChangeType = "Created",
            NewStatus = TicketStatus.New,
            ChangedAt = now
        });

        dbContext.Tickets.Add(ticket);
        await dbContext.SaveChangesAsync(cancellationToken);

        await ticketCreatedPublisher.PublishAsync(
            new TicketCreatedEvent(
                ticket.TicketId,
                ticket.SubmittedByUserId,
                ticket.Content,
                ticket.Priority,
                nameof(TicketStatus.New),
                ticket.CreatedAt),
            cancellationToken);

        return ToDetailResponse(ticket);
    }

    public async Task<IReadOnlyList<TicketSummaryResponse>> GetAllAsync(
        CancellationToken cancellationToken)
    {
        var tickets = await dbContext.Tickets
            .AsNoTracking()
            .OrderByDescending(ticket => ticket.CreatedAt)
            .ToListAsync(cancellationToken);

        return tickets.Select(ToSummaryResponse).ToArray();
    }

    public async Task<TicketDetailResponse?> GetByIdAsync(
        Guid id,
        CancellationToken cancellationToken)
    {
        var ticket = await dbContext.Tickets
            .AsNoTracking()
            .Include(item => item.History.OrderBy(history => history.ChangedAt))
            .SingleOrDefaultAsync(item => item.TicketId == id, cancellationToken);

        return ticket is null ? null : ToDetailResponse(ticket);
    }

    public async Task<TicketDetailResponse?> UpdateStatusAsync(
        Guid id,
        PatchTicketStatusRequest request,
        CancellationToken cancellationToken)
    {
        var status = request.Status switch
        {
            nameof(TicketStatus.New) => TicketStatus.New,
            nameof(TicketStatus.Assigned) => TicketStatus.Assigned,
            nameof(TicketStatus.InProgress) => TicketStatus.InProgress,
            nameof(TicketStatus.Resolved) => TicketStatus.Resolved,
            _ => (TicketStatus?)null
        } ?? throw new ArgumentException("The status is not supported.");

        var ticket = await dbContext.Tickets
            .Include(item => item.History)
            .SingleOrDefaultAsync(item => item.TicketId == id, cancellationToken);

        if (ticket is null)
        {
            return null;
        }

        if (ticket.Status != status)
        {
            if (status != TicketStatus.New
                && ticket.AssignedUserId is null
                && ticket.AssignedGroupId is null)
            {
                throw new TicketAssignmentConflictException();
            }

            var now = DateTimeOffset.UtcNow;
            var oldStatus = ticket.Status;
            var oldAssignedUserId = ticket.AssignedUserId;
            var oldAssignedGroupId = ticket.AssignedGroupId;

            if (status == TicketStatus.New)
            {
                ticket.AssignedUserId = null;
                ticket.AssignedGroupId = null;
            }

            ticket.Status = status;
            ticket.UpdatedAt = now;
            dbContext.TicketHistory.Add(new TicketHistory
            {
                TicketHistoryId = Guid.NewGuid(),
                TicketId = ticket.TicketId,
                Ticket = ticket,
                ChangeType = "StatusChanged",
                OldStatus = oldStatus,
                NewStatus = status,
                OldAssignedUserId = oldAssignedUserId,
                NewAssignedUserId = ticket.AssignedUserId,
                OldAssignedGroupId = oldAssignedGroupId,
                NewAssignedGroupId = ticket.AssignedGroupId,
                ChangedAt = now
            });

            await dbContext.SaveChangesAsync(cancellationToken);
            await ticketChangedPublisher.PublishAsync(
                new TicketChangedEvent(
                    ticket.TicketId,
                    ticket.SubmittedByUserId,
                    status.ToString(),
                    ticket.AssignedUserId,
                    ticket.AssignedGroupId,
                    now),
                cancellationToken);
        }

        return ToDetailResponse(ticket);
    }

    public async Task<IReadOnlyList<TicketSummaryResponse>> GetBySubmitterAsync(
        Guid userId,
        CancellationToken cancellationToken)
    {
        var tickets = await dbContext.Tickets
            .AsNoTracking()
            .Where(ticket => ticket.SubmittedByUserId == userId)
            .OrderByDescending(ticket => ticket.CreatedAt)
            .ToListAsync(cancellationToken);

        return tickets.Select(ToSummaryResponse).ToArray();
    }

    private static TicketSummaryResponse ToSummaryResponse(Ticket ticket) =>
        new(
            ticket.TicketId,
            ticket.SubmittedByUserId,
            ticket.Content,
            ticket.Priority,
            ticket.Status,
            ticket.AssignedUserId,
            ticket.AssignedGroupId,
            ticket.CreatedAt,
            ticket.UpdatedAt);

    private static TicketDetailResponse ToDetailResponse(Ticket ticket) =>
        new(
            ticket.TicketId,
            ticket.SubmittedByUserId,
            ticket.Content,
            ticket.Priority,
            ticket.Status,
            ticket.AssignedUserId,
            ticket.AssignedGroupId,
            ticket.CreatedAt,
            ticket.UpdatedAt,
            ticket.History
                .OrderBy(history => history.ChangedAt)
                .Select(history => new TicketHistoryResponse(
                    history.TicketHistoryId,
                    history.ChangedByUserId,
                    history.ChangeType,
                    history.OldStatus,
                    history.NewStatus,
                    history.OldAssignedUserId,
                    history.NewAssignedUserId,
                    history.OldAssignedGroupId,
                    history.NewAssignedGroupId,
                    history.ChangedAt))
                .ToArray());
}
