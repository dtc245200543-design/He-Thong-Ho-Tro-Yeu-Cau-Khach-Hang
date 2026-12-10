using CustomerSupport.Contracts.Events;

namespace CustomerSupport.AssignmentWorker.Assignment;

public interface ITicketChangedPublisher
{
    Task PublishAsync(
        TicketChangedEvent message,
        CancellationToken cancellationToken);
}
