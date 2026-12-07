using AkahuMcp.Core.Contracts;
using AkahuMcp.Infrastructure.Persistence;
using AkahuMcp.Infrastructure.Persistence.Entities;
using AkahuMcp.Infrastructure.Support;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace AkahuMcp.Infrastructure.Services;

internal sealed class TransactionMirrorStore
{
    private readonly IDbContextFactory<AkahuDbContext> _dbContextFactory;
    private readonly TimeZoneInfo _timeZoneInfo;
    private readonly TimeProvider _timeProvider;
    private readonly ILogger<TransactionMirrorStore> _logger;

    public TransactionMirrorStore(
        IDbContextFactory<AkahuDbContext> dbContextFactory,
        TimeZoneInfo timeZoneInfo,
        TimeProvider timeProvider,
        ILogger<TransactionMirrorStore> logger)
    {
        _dbContextFactory = dbContextFactory;
        _timeZoneInfo = timeZoneInfo;
        _timeProvider = timeProvider;
        _logger = logger;
    }

    public async Task<(int InsertedCount, int UpdatedCount, int DeletedCount)> ReplaceAllAsync(
        IReadOnlyCollection<AkahuTransactionSnapshot> snapshots,
        string stateKey,
        string source,
        CancellationToken cancellationToken)
    {
        await using var dbContext = await _dbContextFactory.CreateDbContextAsync(cancellationToken).ConfigureAwait(false);

        var existingCount = await dbContext.Transactions.CountAsync(cancellationToken).ConfigureAwait(false);
        await dbContext.Transactions.ExecuteDeleteAsync(cancellationToken).ConfigureAwait(false);

        var seenAtUtc = _timeProvider.GetUtcNow().UtcDateTime;
        foreach (var snapshot in snapshots)
        {
            dbContext.Transactions.Add(Map(snapshot, seenAtUtc));
        }

        await dbContext.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
        await UpsertSyncStateAsync(dbContext, stateKey, source, snapshots.Count, existingCount, cancellationToken).ConfigureAwait(false);
        return (snapshots.Count, 0, existingCount);
    }

    public async Task<(int InsertedCount, int UpdatedCount, int DeletedCount)> UpsertWindowAsync(
        IReadOnlyCollection<AkahuTransactionSnapshot> snapshots,
        DateTimeOffset start,
        DateTimeOffset end,
        string? accountId,
        bool reconcileWindow,
        string stateKey,
        string source,
        CancellationToken cancellationToken)
    {
        await using var dbContext = await _dbContextFactory.CreateDbContextAsync(cancellationToken).ConfigureAwait(false);
        var seenAtUtc = _timeProvider.GetUtcNow().UtcDateTime;
        var snapshotIds = snapshots.Select(static snapshot => snapshot.Transaction.Id).ToArray();
        var existingTransactions = await dbContext.Transactions
            .Where(transaction => snapshotIds.Contains(transaction.Id))
            .ToDictionaryAsync(transaction => transaction.Id, cancellationToken)
            .ConfigureAwait(false);

        var insertedCount = 0;
        var updatedCount = 0;
        foreach (var snapshot in snapshots)
        {
            if (existingTransactions.TryGetValue(snapshot.Transaction.Id, out var existing))
            {
                Apply(existing, snapshot, seenAtUtc);
                updatedCount++;
            }
            else
            {
                dbContext.Transactions.Add(Map(snapshot, seenAtUtc));
                insertedCount++;
            }
        }

        await dbContext.SaveChangesAsync(cancellationToken).ConfigureAwait(false);

        var deletedCount = 0;
        if (reconcileWindow)
        {
            var snapshotIdSet = snapshotIds.ToHashSet(StringComparer.Ordinal);
            var staleTransactions = await dbContext.Transactions
                .Where(transaction => transaction.DateUtc > start.UtcDateTime && transaction.DateUtc <= end.UtcDateTime)
                .Where(transaction => accountId == null || transaction.AccountId == accountId)
                .ToListAsync(cancellationToken)
                .ConfigureAwait(false);

            var toDelete = staleTransactions.Where(transaction => !snapshotIdSet.Contains(transaction.Id)).ToList();
            if (toDelete.Count > 0)
            {
                dbContext.Transactions.RemoveRange(toDelete);
                deletedCount = toDelete.Count;
                await dbContext.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
                _logger.LogInformation("Deleted {DeletedCount} stale transactions for window {Start} to {End}.", deletedCount, start, end);
            }
        }

        await UpsertSyncStateAsync(dbContext, stateKey, source, snapshots.Count, deletedCount, cancellationToken, start, end).ConfigureAwait(false);
        return (insertedCount, updatedCount, deletedCount);
    }

    private async Task UpsertSyncStateAsync(
        AkahuDbContext dbContext,
        string stateKey,
        string source,
        int importedCount,
        int deletedCount,
        CancellationToken cancellationToken,
        DateTimeOffset? start = null,
        DateTimeOffset? end = null)
    {
        var entity = await dbContext.SyncStates.SingleOrDefaultAsync(x => x.Key == stateKey, cancellationToken).ConfigureAwait(false);
        if (entity is null)
        {
            entity = new SyncStateEntity { Key = stateKey };
            dbContext.SyncStates.Add(entity);
        }

        entity.LastStartUtc = start?.UtcDateTime;
        entity.LastEndUtc = end?.UtcDateTime;
        entity.LastImportedCount = importedCount;
        entity.LastDeletedCount = deletedCount;
        entity.LastSource = source;
        entity.LastSuccessfulRunUtc = _timeProvider.GetUtcNow().UtcDateTime;
        await dbContext.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
    }

    private TransactionEntity Map(AkahuTransactionSnapshot snapshot, DateTime seenAtUtc)
    {
        var entity = new TransactionEntity { Id = snapshot.Transaction.Id };
        Apply(entity, snapshot, seenAtUtc);
        return entity;
    }

    private void Apply(TransactionEntity entity, AkahuTransactionSnapshot snapshot, DateTime seenAtUtc)
    {
        var transaction = snapshot.Transaction;
        var localDateTime = TimeZoneInfo.ConvertTime(transaction.Date, _timeZoneInfo);

        entity.AccountId = transaction.AccountId;
        entity.UserId = transaction.UserId;
        entity.ConnectionId = transaction.ConnectionId;
        entity.CreatedAtUtc = transaction.CreatedAt.UtcDateTime;
        entity.UpdatedAtUtc = transaction.UpdatedAt.UtcDateTime;
        entity.DateUtc = transaction.Date.UtcDateTime;
        entity.LocalDate = localDateTime.ToString("yyyy-MM-dd");
        entity.LocalYearMonth = localDateTime.ToString("yyyy-MM");
        entity.Description = transaction.Description;
        entity.AmountMinorUnits = MoneyConversions.ToMinorUnits(transaction.Amount);
        entity.BalanceMinorUnits = transaction.Balance is null ? null : MoneyConversions.ToMinorUnits(transaction.Balance.Value);
        entity.Type = transaction.Type;
        entity.Hash = transaction.Hash;
        entity.MerchantId = transaction.Merchant?.Id;
        entity.MerchantName = transaction.Merchant?.Name;
        entity.MerchantWebsite = transaction.Merchant?.Website;
        entity.MerchantNzbn = transaction.Merchant?.Nzbn;
        entity.CategoryId = transaction.Category?.Id;
        entity.CategoryName = transaction.Category?.Name;
        entity.CategoryGroupId = transaction.Category?.Groups?.PersonalFinance?.Id;
        entity.CategoryGroupName = transaction.Category?.Groups?.PersonalFinance?.Name;
        entity.CardSuffix = transaction.Meta?.CardSuffix;
        entity.LogoUrl = transaction.Meta?.Logo;
        entity.DescriptionNormalized = TransactionTextNormalizer.Normalize(transaction.Description);
        entity.MerchantNameNormalized = TransactionTextNormalizer.Normalize(transaction.Merchant?.Name);
        entity.CategoryNameNormalized = TransactionTextNormalizer.Normalize(transaction.Category?.Name);
        entity.SearchTextNormalized = TransactionTextNormalizer.BuildSearchText(transaction.Merchant?.Name, transaction.Description, transaction.Category?.Name);
        entity.RawJson = snapshot.RawJson;
        entity.LastSeenAtUtc = seenAtUtc;
    }
}
