using AkahuMcp.Core.Configuration;
using AkahuMcp.Core.Contracts;
using AkahuMcp.Infrastructure.Akahu;
using AkahuMcp.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace AkahuMcp.Infrastructure.Services;

internal sealed class TransactionSyncService : ITransactionSyncService
{
    private readonly AkahuTransactionClient _client;
    private readonly TransactionMirrorStore _mirrorStore;
    private readonly IDbContextFactory<AkahuDbContext> _dbContextFactory;
    private readonly AkahuOptions _options;
    private readonly TimeProvider _timeProvider;
    private readonly ILogger<TransactionSyncService> _logger;

    public TransactionSyncService(
        AkahuTransactionClient client,
        TransactionMirrorStore mirrorStore,
        IDbContextFactory<AkahuDbContext> dbContextFactory,
        IOptions<AkahuOptions> options,
        TimeProvider timeProvider,
        ILogger<TransactionSyncService> logger)
    {
        _client = client;
        _mirrorStore = mirrorStore;
        _dbContextFactory = dbContextFactory;
        _options = options.Value;
        _timeProvider = timeProvider;
        _logger = logger;
    }

    public async Task<SyncTransactionsResult> SyncAsync(SyncTransactionsRequest request, CancellationToken cancellationToken = default)
    {
        var stateKey = BuildStateKey(request.AccountId);
        var (start, end) = await ResolveWindowAsync(stateKey, request, cancellationToken).ConfigureAwait(false);

        if (start >= end)
        {
            throw new InvalidOperationException("The sync start must be before the sync end.");
        }

        _logger.LogInformation("Synchronising Akahu transactions from {Start} to {End} for account {AccountId}.", start, end, request.AccountId ?? "all");
        var snapshots = await _client.GetTransactionsAsync(start, end, request.AccountId, cancellationToken).ConfigureAwait(false);
        var (insertedCount, updatedCount, deletedCount) = await _mirrorStore.UpsertWindowAsync(
            snapshots,
            start,
            end,
            request.AccountId,
            request.ReconcileWindow,
            stateKey,
            "akahu-api",
            cancellationToken).ConfigureAwait(false);

        return new SyncTransactionsResult(
            Success: true,
            Source: "akahu-api",
            Start: start,
            End: end,
            AccountId: request.AccountId,
            ImportedCount: snapshots.Count,
            InsertedCount: insertedCount,
            UpdatedCount: updatedCount,
            DeletedCount: deletedCount,
            SyncedAt: _timeProvider.GetUtcNow());
    }

    public async Task<SyncStatusResult> GetStatusAsync(string? accountId = null, CancellationToken cancellationToken = default)
    {
        await using var dbContext = await _dbContextFactory.CreateDbContextAsync(cancellationToken).ConfigureAwait(false);
        var stateKey = BuildStateKey(accountId);
        var state = await dbContext.SyncStates.AsNoTracking().SingleOrDefaultAsync(x => x.Key == stateKey, cancellationToken).ConfigureAwait(false);

        return new SyncStatusResult(
            Success: true,
            StateKey: stateKey,
            LastStart: state?.LastStartUtc is null ? null : new DateTimeOffset(DateTime.SpecifyKind(state.LastStartUtc.Value, DateTimeKind.Utc)),
            LastEnd: state?.LastEndUtc is null ? null : new DateTimeOffset(DateTime.SpecifyKind(state.LastEndUtc.Value, DateTimeKind.Utc)),
            LastSuccessfulRun: state?.LastSuccessfulRunUtc is null ? null : new DateTimeOffset(DateTime.SpecifyKind(state.LastSuccessfulRunUtc.Value, DateTimeKind.Utc)),
            LastImportedCount: state?.LastImportedCount ?? 0,
            LastDeletedCount: state?.LastDeletedCount ?? 0,
            LastSource: state?.LastSource);
    }

    private async Task<(DateTimeOffset Start, DateTimeOffset End)> ResolveWindowAsync(string stateKey, SyncTransactionsRequest request, CancellationToken cancellationToken)
    {
        if (request.Start is not null && request.End is not null)
        {
            return (request.Start.Value, request.End.Value);
        }

        var now = _options.DefaultEnd ?? _timeProvider.GetUtcNow();
        var end = request.End ?? now;
        if (request.FullResync)
        {
            var fullStart = request.Start ?? _options.DefaultStart ?? end.AddDays(-90);
            return (fullStart, end);
        }

        await using var dbContext = await _dbContextFactory.CreateDbContextAsync(cancellationToken).ConfigureAwait(false);
        var state = await dbContext.SyncStates.AsNoTracking().SingleOrDefaultAsync(x => x.Key == stateKey, cancellationToken).ConfigureAwait(false);
        var start = request.Start
            ?? (state?.LastEndUtc is not null
                ? new DateTimeOffset(DateTime.SpecifyKind(state.LastEndUtc.Value, DateTimeKind.Utc)).AddDays(-_options.IncrementalLookbackDays)
                : _options.DefaultStart)
            ?? end.AddDays(-90);

        return (start, end);
    }

    private static string BuildStateKey(string? accountId)
    {
        return string.IsNullOrWhiteSpace(accountId) ? "transactions:all" : $"transactions:{accountId}";
    }
}
