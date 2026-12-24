using CustomerSupport.Contracts.Events;

namespace CustomerSupport.SupportApi.Messaging;

public interface ITicketChangedPublisher
{
    Task PublishAsync(TicketChangedEvent message, CancellationToken cancellationToken);
}
