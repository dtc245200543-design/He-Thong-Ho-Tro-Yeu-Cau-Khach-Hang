using System.ComponentModel.DataAnnotations;

namespace CustomerSupport.SupportApi.Contracts;

public sealed record ClientCredentialsRequest
{
    [Required]
    [EmailAddress]
    [MaxLength(254)]
    public required string Email { get; init; }

    [Required]
    [MinLength(12)]
    [MaxLength(256)]
    public required string Password { get; init; }
}
