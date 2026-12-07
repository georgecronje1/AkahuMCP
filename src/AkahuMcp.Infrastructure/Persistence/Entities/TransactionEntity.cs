namespace AkahuMcp.Infrastructure.Persistence.Entities;

public sealed class TransactionEntity
{
    public string Id { get; set; } = string.Empty;

    public string AccountId { get; set; } = string.Empty;

    public string? UserId { get; set; }

    public string? ConnectionId { get; set; }

    public DateTime CreatedAtUtc { get; set; }

    public DateTime UpdatedAtUtc { get; set; }

    public DateTime DateUtc { get; set; }

    public string LocalDate { get; set; } = string.Empty;

    public string LocalYearMonth { get; set; } = string.Empty;

    public string Description { get; set; } = string.Empty;

    public long AmountMinorUnits { get; set; }

    public long? BalanceMinorUnits { get; set; }

    public string? Type { get; set; }

    public string? Hash { get; set; }

    public string? MerchantId { get; set; }

    public string? MerchantName { get; set; }

    public string? MerchantWebsite { get; set; }

    public string? MerchantNzbn { get; set; }

    public string? CategoryId { get; set; }

    public string? CategoryName { get; set; }

    public string? CategoryGroupId { get; set; }

    public string? CategoryGroupName { get; set; }

    public string? CardSuffix { get; set; }

    public string? LogoUrl { get; set; }

    public string DescriptionNormalized { get; set; } = string.Empty;

    public string MerchantNameNormalized { get; set; } = string.Empty;

    public string CategoryNameNormalized { get; set; } = string.Empty;

    public string SearchTextNormalized { get; set; } = string.Empty;

    public string RawJson { get; set; } = string.Empty;

    public DateTime LastSeenAtUtc { get; set; }
}
