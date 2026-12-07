using System.ComponentModel.DataAnnotations;

namespace AkahuMcp.Core.Configuration;

public sealed class AkahuOptions
{
    public const string SectionName = "Akahu";

    public string? AppToken { get; init; }

    public string? UserAccessToken { get; init; }

    [Url]
    public string BaseUrl { get; init; } = "https://api.akahu.io";

    public DateTimeOffset? DefaultStart { get; init; }

    public DateTimeOffset? DefaultEnd { get; init; }

    [Range(1, 365)]
    public int IncrementalLookbackDays { get; init; } = 7;

    public string LocalTimeZoneId { get; init; } = "Pacific/Auckland";

    public string SampleFilePath { get; init; } = "sample-transactions.json";
}
