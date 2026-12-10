using System.ComponentModel.DataAnnotations;

namespace CustomerSupport.SupportApi.Contracts;

/// <summary>Payload for creating a customer support ticket.</summary>
public sealed record CreateTicketRequest : IValidatableObject
{
    /// <summary>Identifier of the user submitting the ticket.</summary>
    [Required]
    public required Guid SubmittedByUserId { get; init; }

    /// <summary>Description of the customer's support request.</summary>
    [Required]
    public required string Content { get; init; }

    /// <summary>Priority assigned to the request.</summary>
    [Required]
    [MaxLength(32)]
    public required string Priority { get; init; }

    public IEnumerable<ValidationResult> Validate(ValidationContext validationContext)
    {
        if (SubmittedByUserId == Guid.Empty)
        {
            yield return new ValidationResult(
                "A non-empty submitter ID is required.",
                [nameof(SubmittedByUserId)]);
        }
    }
}
