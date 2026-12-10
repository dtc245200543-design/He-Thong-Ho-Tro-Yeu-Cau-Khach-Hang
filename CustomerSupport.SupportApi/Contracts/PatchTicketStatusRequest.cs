using System.ComponentModel.DataAnnotations;

namespace CustomerSupport.SupportApi.Contracts;

/// <summary>Payload for changing a ticket's status.</summary>
public sealed record PatchTicketStatusRequest
{
    /// <summary>One of New, Assigned, InProgress, or Resolved.</summary>
    [Required]
    [MaxLength(32)]
    public required string Status { get; init; }
}
