namespace AkahuMcp.Core.Contracts;

public sealed record SyncTransactionsRequest(
    DateTimeOffset? Start = null,
    DateTimeOffset? End = null,
    string? AccountId = null,
    bool FullResync = false,
    bool ReconcileWindow = true);

public sealed record SyncTransactionsResult(
    bool Success,
    string Source,
    DateTimeOffset Start,
    DateTimeOffset End,
    string? AccountId,
    int ImportedCount,
    int InsertedCount,
    int UpdatedCount,
    int DeletedCount,
    DateTimeOffset SyncedAt);

public sealed record ImportTransactionsRequest(
    string? FilePath = null,
    bool ReplaceExisting = true);

public sealed record ImportTransactionsResult(
    bool Success,
    string SourceFile,
    int ImportedCount,
    int InsertedCount,
    int UpdatedCount,
    int DeletedCount,
    DateTimeOffset ImportedAt);

public sealed record TransactionListQuery(
    DateTimeOffset? Start = null,
    DateTimeOffset? End = null,
    string? MerchantQuery = null,
    string? CategoryQuery = null,
    string? SearchText = null,
    string? AccountId = null,
    bool IncludeCredits = false,
    int Limit = 50,
    int Offset = 0);

public sealed record ListedTransaction(
    string Id,
    string AccountId,
    DateTimeOffset DateUtc,
    string LocalDate,
    decimal Amount,
    decimal? Balance,
    string Description,
    string? MerchantName,
    string? CategoryName,
    string? Type,
    string? CardSuffix);

public sealed record TransactionListResult(
    bool Success,
    int TotalMatches,
    int ReturnedCount,
    IReadOnlyList<ListedTransaction> Items);

public sealed record SpendSummaryQuery(
    DateTimeOffset? Start = null,
    DateTimeOffset? End = null,
    string? MerchantQuery = null,
    string? CategoryQuery = null,
    string? AccountId = null);

public sealed record SpendSummaryResult(
    bool Success,
    DateTimeOffset? Start,
    DateTimeOffset? End,
    string? MerchantQuery,
    string? CategoryQuery,
    string? AccountId,
    decimal TotalSpend,
    decimal TotalIncome,
    decimal Net,
    int DebitTransactionCount,
    int CreditTransactionCount);

public sealed record SpendComparisonQuery(
    string MerchantQuery,
    DateTimeOffset CurrentStart,
    DateTimeOffset CurrentEnd,
    DateTimeOffset PreviousStart,
    DateTimeOffset PreviousEnd,
    string? AccountId = null);

public sealed record MerchantSpendComparisonResult(
    bool Success,
    string MerchantQuery,
    DateTimeOffset CurrentStart,
    DateTimeOffset CurrentEnd,
    DateTimeOffset PreviousStart,
    DateTimeOffset PreviousEnd,
    string? AccountId,
    decimal CurrentSpend,
    decimal PreviousSpend,
    decimal Difference,
    decimal? PercentChange,
    int CurrentTransactionCount,
    int PreviousTransactionCount);

public sealed record TopMerchantsQuery(
    DateTimeOffset? Start = null,
    DateTimeOffset? End = null,
    string? AccountId = null,
    int Limit = 10);

public sealed record MerchantSpend(
    string Merchant,
    decimal TotalSpend,
    int TransactionCount);

public sealed record TopMerchantsResult(
    bool Success,
    DateTimeOffset? Start,
    DateTimeOffset? End,
    string? AccountId,
    IReadOnlyList<MerchantSpend> Items);

public sealed record CategoryBreakdownQuery(
    DateTimeOffset? Start = null,
    DateTimeOffset? End = null,
    string? AccountId = null,
    int Limit = 10);

public sealed record CategorySpend(
    string Category,
    decimal TotalSpend,
    int TransactionCount);

public sealed record CategoryBreakdownResult(
    bool Success,
    DateTimeOffset? Start,
    DateTimeOffset? End,
    string? AccountId,
    IReadOnlyList<CategorySpend> Items);

public sealed record SyncStatusResult(
    bool Success,
    string StateKey,
    DateTimeOffset? LastStart,
    DateTimeOffset? LastEnd,
    DateTimeOffset? LastSuccessfulRun,
    int LastImportedCount,
    int LastDeletedCount,
    string? LastSource);

public sealed record PingResult(
    bool Success,
    string Message,
    DateTimeOffset RespondedAt);

public sealed record AkahuHealthCheckResult(
    bool Success,
    string BaseUrl,
    string Endpoint,
    int StatusCode,
    string? UserId,
    string Message,
    DateTimeOffset CheckedAt);

public interface ITransactionSyncService
{
    Task<SyncTransactionsResult> SyncAsync(SyncTransactionsRequest request, CancellationToken cancellationToken = default);

    Task<SyncStatusResult> GetStatusAsync(string? accountId = null, CancellationToken cancellationToken = default);
}

public interface ITransactionImportService
{
    Task<ImportTransactionsResult> ImportAsync(ImportTransactionsRequest request, CancellationToken cancellationToken = default);
}

public interface ITransactionQueryService
{
    Task<TransactionListResult> ListAsync(TransactionListQuery query, CancellationToken cancellationToken = default);

    Task<SpendSummaryResult> SummarizeSpendAsync(SpendSummaryQuery query, CancellationToken cancellationToken = default);

    Task<MerchantSpendComparisonResult> CompareSpendByMerchantAsync(SpendComparisonQuery query, CancellationToken cancellationToken = default);

    Task<MerchantSpendComparisonResult> CompareSpendByMerchantByMonthAsync(string merchantQuery, string currentMonth, string previousMonth, string? accountId = null, CancellationToken cancellationToken = default);

    Task<TopMerchantsResult> GetTopMerchantsAsync(TopMerchantsQuery query, CancellationToken cancellationToken = default);

    Task<CategoryBreakdownResult> GetCategoryBreakdownAsync(CategoryBreakdownQuery query, CancellationToken cancellationToken = default);
}

public interface IAkahuHealthCheckService
{
    Task<AkahuHealthCheckResult> CheckHealthAsync(CancellationToken cancellationToken = default);
}
