using System.ComponentModel.DataAnnotations;

namespace AkahuMcp.Core.Configuration;

public sealed class StorageOptions
{
    public const string SectionName = "Storage";

    [Required]
    public string DatabasePath { get; init; } = "data/akahu.db";
}
