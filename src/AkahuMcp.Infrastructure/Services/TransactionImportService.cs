using System.Text.Json;
using AkahuMcp.Core.Configuration;
using AkahuMcp.Core.Contracts;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace AkahuMcp.Infrastructure.Services;

internal sealed class TransactionImportService : ITransactionImportService
{
    private static readonly JsonSerializerOptions SerializerOptions = new(JsonSerializerDefaults.Web);

    private readonly TransactionMirrorStore _mirrorStore;
    private readonly AkahuOptions _options;
    private readonly TimeProvider _timeProvider;
    private readonly ILogger<TransactionImportService> _logger;

    public TransactionImportService(
        TransactionMirrorStore mirrorStore,
        IOptions<AkahuOptions> options,
        TimeProvider timeProvider,
        ILogger<TransactionImportService> logger)
    {
        _mirrorStore = mirrorStore;
        _options = options.Value;
        _timeProvider = timeProvider;
        _logger = logger;
    }

    public async Task<ImportTransactionsResult> ImportAsync(ImportTransactionsRequest request, CancellationToken cancellationToken = default)
    {
        var filePath = ResolveFilePath(request.FilePath ?? _options.SampleFilePath);
        if (!File.Exists(filePath))
        {
            throw new FileNotFoundException("The transaction import file was not found.", filePath);
        }

        await using var stream = File.OpenRead(filePath);
        using var document = await JsonDocument.ParseAsync(stream, cancellationToken: cancellationToken).ConfigureAwait(false);
        var snapshots = ExtractSnapshots(document.RootElement);

        _logger.LogInformation("Importing {TransactionCount} transactions from {FilePath}.", snapshots.Count, filePath);

        var (insertedCount, updatedCount, deletedCount) = request.ReplaceExisting
            ? await _mirrorStore.ReplaceAllAsync(snapshots, "transactions:import", "file-import", cancellationToken).ConfigureAwait(false)
            : await _mirrorStore.UpsertWindowAsync(
                snapshots,
                snapshots.Min(static snapshot => snapshot.Transaction.Date),
                snapshots.Max(static snapshot => snapshot.Transaction.Date),
                accountId: null,
                reconcileWindow: false,
                stateKey: "transactions:import",
                source: "file-import",
                cancellationToken).ConfigureAwait(false);

        return new ImportTransactionsResult(
            Success: true,
            SourceFile: filePath,
            ImportedCount: snapshots.Count,
            InsertedCount: insertedCount,
            UpdatedCount: updatedCount,
            DeletedCount: deletedCount,
            ImportedAt: _timeProvider.GetUtcNow());
    }

    private static IReadOnlyList<AkahuTransactionSnapshot> ExtractSnapshots(JsonElement root)
    {
        var items = root.ValueKind switch
        {
            JsonValueKind.Array => root,
            JsonValueKind.Object when root.TryGetProperty("items", out var itemsProperty) => itemsProperty,
            _ => throw new InvalidOperationException("Expected either a transaction array or an object with an items property.")
        };

        if (items.ValueKind != JsonValueKind.Array)
        {
            throw new InvalidOperationException("The items payload must be an array.");
        }

        var snapshots = new List<AkahuTransactionSnapshot>();
        foreach (var item in items.EnumerateArray())
        {
            var rawJson = item.GetRawText();
            var transaction = JsonSerializer.Deserialize<AkahuTransactionDto>(rawJson, SerializerOptions)
                ?? throw new InvalidOperationException("Failed to deserialize an imported transaction.");
            if (string.IsNullOrWhiteSpace(transaction.Id))
            {
                continue;
            }

            snapshots.Add(new AkahuTransactionSnapshot(transaction, rawJson));
        }

        return snapshots;
    }

    private static string ResolveFilePath(string filePath)
    {
        return Path.IsPathRooted(filePath)
            ? filePath
            : Path.GetFullPath(Path.Combine(Directory.GetCurrentDirectory(), filePath));
    }
}
