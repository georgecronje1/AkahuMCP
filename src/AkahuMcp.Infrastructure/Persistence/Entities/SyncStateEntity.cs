namespace AkahuMcp.Infrastructure.Persistence.Entities;

public sealed class SyncStateEntity
{
    public string Key { get; set; } = string.Empty;

    public DateTime? LastStartUtc { get; set; }

    public DateTime? LastEndUtc { get; set; }

    public DateTime? LastSuccessfulRunUtc { get; set; }

    public int LastImportedCount { get; set; }

    public int LastDeletedCount { get; set; }

    public string? LastSource { get; set; }
}
