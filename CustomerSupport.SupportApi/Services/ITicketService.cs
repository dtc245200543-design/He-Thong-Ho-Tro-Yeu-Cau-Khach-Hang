using CustomerSupport.SupportApi.Contracts;

namespace CustomerSupport.SupportApi.Services;

public interface ITicketService
{
    Task<TicketDetailResponse> CreateAsync(
        CreateTicketRequest request,
        CancellationToken cancellationToken);

    Task<IReadOnlyList<TicketSummaryResponse>> GetAllAsync(CancellationToken cancellationToken);

    Task<TicketDetailResponse?> GetByIdAsync(Guid id, CancellationToken cancellationToken);

    Task<TicketDetailResponse?> UpdateStatusAsync(
        Guid id,
        PatchTicketStatusRequest request,
        CancellationToken cancellationToken);

    Task<IReadOnlyList<TicketSummaryResponse>> GetBySubmitterAsync(
        Guid userId,
        CancellationToken cancellationToken);
}
