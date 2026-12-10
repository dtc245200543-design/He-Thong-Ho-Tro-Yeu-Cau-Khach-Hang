using CustomerSupport.Contracts.Events;

namespace CustomerSupport.SupportApi.Messaging;

public interface ITicketCreatedPublisher
{
    Task PublishAsync(TicketCreatedEvent message, CancellationToken cancellationToken);
}
