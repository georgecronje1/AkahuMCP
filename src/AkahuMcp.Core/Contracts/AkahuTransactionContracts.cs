using System.Text.Json.Serialization;

namespace AkahuMcp.Core.Contracts;

public sealed class AkahuTransactionsPageDto
{
    [JsonPropertyName("success")]
    public bool Success { get; init; }

    [JsonPropertyName("cursor")]
    public AkahuCursorDto? Cursor { get; init; }
}

public sealed class AkahuCursorDto
{
    [JsonPropertyName("next")]
    public string? Next { get; init; }
}

public sealed class AkahuTransactionDto
{
    [JsonPropertyName("_id")]
    public string Id { get; init; } = string.Empty;

    [JsonPropertyName("_account")]
    public string AccountId { get; init; } = string.Empty;

    [JsonPropertyName("_user")]
    public string? UserId { get; init; }

    [JsonPropertyName("_connection")]
    public string? ConnectionId { get; init; }

    [JsonPropertyName("created_at")]
    public DateTimeOffset CreatedAt { get; init; }

    [JsonPropertyName("updated_at")]
    public DateTimeOffset UpdatedAt { get; init; }

    [JsonPropertyName("date")]
    public DateTimeOffset Date { get; init; }

    [JsonPropertyName("description")]
    public string Description { get; init; } = string.Empty;

    [JsonPropertyName("amount")]
    public decimal Amount { get; init; }

    [JsonPropertyName("balance")]
    public decimal? Balance { get; init; }

    [JsonPropertyName("type")]
    public string? Type { get; init; }

    [JsonPropertyName("hash")]
    public string? Hash { get; init; }

    [JsonPropertyName("meta")]
    public AkahuTransactionMetaDto? Meta { get; init; }

    [JsonPropertyName("merchant")]
    public AkahuMerchantDto? Merchant { get; init; }

    [JsonPropertyName("category")]
    public AkahuCategoryDto? Category { get; init; }
}

public sealed class AkahuTransactionMetaDto
{
    [JsonPropertyName("card_suffix")]
    public string? CardSuffix { get; init; }

    [JsonPropertyName("logo")]
    public string? Logo { get; init; }
}

public sealed class AkahuMerchantDto
{
    [JsonPropertyName("_id")]
    public string? Id { get; init; }

    [JsonPropertyName("name")]
    public string? Name { get; init; }

    [JsonPropertyName("website")]
    public string? Website { get; init; }

    [JsonPropertyName("nzbn")]
    public string? Nzbn { get; init; }
}

public sealed class AkahuCategoryDto
{
    [JsonPropertyName("_id")]
    public string? Id { get; init; }

    [JsonPropertyName("name")]
    public string? Name { get; init; }

    [JsonPropertyName("groups")]
    public AkahuCategoryGroupsDto? Groups { get; init; }
}

public sealed class AkahuCategoryGroupsDto
{
    [JsonPropertyName("personal_finance")]
    public AkahuCategoryGroupDto? PersonalFinance { get; init; }
}

public sealed class AkahuCategoryGroupDto
{
    [JsonPropertyName("_id")]
    public string? Id { get; init; }

    [JsonPropertyName("name")]
    public string? Name { get; init; }
}

public sealed record AkahuTransactionSnapshot(AkahuTransactionDto Transaction, string RawJson);
