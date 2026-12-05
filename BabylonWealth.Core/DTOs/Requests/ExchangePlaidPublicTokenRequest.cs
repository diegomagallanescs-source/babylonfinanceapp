using System.ComponentModel.DataAnnotations;

namespace BabylonWealth.Core.DTOs.Requests;

public record ExchangePlaidPublicTokenRequest
{
    [Required]
    [MaxLength(500)]
    public string PublicToken { get; init; } = string.Empty;

    /// <summary>Institution label from Plaid Link's onSuccess metadata — display only.</summary>
    [MaxLength(200)]
    public string? InstitutionName { get; init; }

    [MaxLength(100)]
    public string? InstitutionId { get; init; }
}
