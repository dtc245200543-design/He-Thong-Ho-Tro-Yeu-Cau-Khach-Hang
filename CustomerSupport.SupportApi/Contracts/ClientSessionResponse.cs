namespace CustomerSupport.SupportApi.Contracts;

public sealed record ClientSessionResponse(
    Guid UserId,
    string AccessToken,
    DateTimeOffset ExpiresAt);
