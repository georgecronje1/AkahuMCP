using AkahuMcp.Core.Contracts;
using AkahuMcp.Infrastructure.Persistence;
using AkahuMcp.Infrastructure.Persistence.Entities;
using AkahuMcp.Infrastructure.Support;
using Microsoft.EntityFrameworkCore;

namespace AkahuMcp.Infrastructure.Services;

internal sealed class TransactionQueryService(IDbContextFactory<AkahuDbContext> dbContextFactory) : ITransactionQueryService
{
    public async Task<TransactionListResult> ListAsync(TransactionListQuery query, CancellationToken cancellationToken = default)
    {
        await using var dbContext = await dbContextFactory.CreateDbContextAsync(cancellationToken).ConfigureAwait(false);
        var filtered = ApplyFilters(dbContext.Transactions.AsNoTracking(), query.Start, query.End, query.AccountId, query.MerchantQuery, query.CategoryQuery, query.SearchText, query.IncludeCredits);

        var totalMatches = await filtered.CountAsync(cancellationToken).ConfigureAwait(false);
        var items = await filtered
            .OrderByDescending(transaction => transaction.DateUtc)
            .ThenByDescending(transaction => transaction.Id)
            .Skip(query.Offset)
            .Take(Math.Clamp(query.Limit, 1, 250))
            .ToListAsync(cancellationToken)
            .ConfigureAwait(false);

        return new TransactionListResult(
            true,
            totalMatches,
            items.Count,
            items.Select(transaction => new ListedTransaction(
                transaction.Id,
                transaction.AccountId,
                new DateTimeOffset(DateTime.SpecifyKind(transaction.DateUtc, DateTimeKind.Utc)),
                transaction.LocalDate,
                MoneyConversions.ToDecimal(transaction.AmountMinorUnits),
                MoneyConversions.ToDecimal(transaction.BalanceMinorUnits),
                transaction.Description,
                transaction.MerchantName,
                transaction.CategoryName,
                transaction.Type,
                transaction.CardSuffix)).ToList());
    }

    public async Task<SpendSummaryResult> SummarizeSpendAsync(SpendSummaryQuery query, CancellationToken cancellationToken = default)
    {
        await using var dbContext = await dbContextFactory.CreateDbContextAsync(cancellationToken).ConfigureAwait(false);
        var filtered = ApplyFilters(dbContext.Transactions.AsNoTracking(), query.Start, query.End, query.AccountId, query.MerchantQuery, query.CategoryQuery, searchText: null, includeCredits: true);

        var amounts = await filtered.Select(transaction => transaction.AmountMinorUnits).ToListAsync(cancellationToken).ConfigureAwait(false);
        var debitMinorUnits = amounts.Where(amount => amount < 0).Sum(amount => -amount);
        var incomeMinorUnits = amounts.Where(amount => amount > 0).Sum();

        return new SpendSummaryResult(
            Success: true,
            Start: query.Start,
            End: query.End,
            MerchantQuery: query.MerchantQuery,
            CategoryQuery: query.CategoryQuery,
            AccountId: query.AccountId,
            TotalSpend: MoneyConversions.ToDecimal(debitMinorUnits),
            TotalIncome: MoneyConversions.ToDecimal(incomeMinorUnits),
            Net: MoneyConversions.ToDecimal(incomeMinorUnits - debitMinorUnits),
            DebitTransactionCount: amounts.Count(amount => amount < 0),
            CreditTransactionCount: amounts.Count(amount => amount > 0));
    }

    public async Task<MerchantSpendComparisonResult> CompareSpendByMerchantAsync(SpendComparisonQuery query, CancellationToken cancellationToken = default)
    {
        await using var dbContext = await dbContextFactory.CreateDbContextAsync(cancellationToken).ConfigureAwait(false);

        var current = await CalculateSpendAsync(dbContext, query.CurrentStart, query.CurrentEnd, query.MerchantQuery, query.AccountId, cancellationToken).ConfigureAwait(false);
        var previous = await CalculateSpendAsync(dbContext, query.PreviousStart, query.PreviousEnd, query.MerchantQuery, query.AccountId, cancellationToken).ConfigureAwait(false);

        var difference = current.TotalSpend - previous.TotalSpend;
        decimal? percentChange = previous.TotalSpend == 0m ? null : difference / previous.TotalSpend;

        return new MerchantSpendComparisonResult(
            Success: true,
            MerchantQuery: query.MerchantQuery,
            CurrentStart: query.CurrentStart,
            CurrentEnd: query.CurrentEnd,
            PreviousStart: query.PreviousStart,
            PreviousEnd: query.PreviousEnd,
            AccountId: query.AccountId,
            CurrentSpend: current.TotalSpend,
            PreviousSpend: previous.TotalSpend,
            Difference: difference,
            PercentChange: percentChange,
            CurrentTransactionCount: current.TransactionCount,
            PreviousTransactionCount: previous.TransactionCount);
    }

    public Task<MerchantSpendComparisonResult> CompareSpendByMerchantByMonthAsync(string merchantQuery, string currentMonth, string previousMonth, string? accountId = null, CancellationToken cancellationToken = default)
    {
        ValidateYearMonth(currentMonth);
        ValidateYearMonth(previousMonth);

        return CompareSpendByMerchantByLocalMonthAsync(merchantQuery, currentMonth, previousMonth, accountId, cancellationToken);
    }

    public async Task<TopMerchantsResult> GetTopMerchantsAsync(TopMerchantsQuery query, CancellationToken cancellationToken = default)
    {
        await using var dbContext = await dbContextFactory.CreateDbContextAsync(cancellationToken).ConfigureAwait(false);
        var filtered = ApplyFilters(dbContext.Transactions.AsNoTracking(), query.Start, query.End, query.AccountId, merchantQuery: null, categoryQuery: null, searchText: null, includeCredits: false);

        var rawItems = await filtered
            .GroupBy(transaction => transaction.MerchantName ?? transaction.Description)
            .Select(group => new { Merchant = group.Key, TotalMinorUnits = group.Sum(transaction => -transaction.AmountMinorUnits), Count = group.Count() })
            .OrderByDescending(item => item.TotalMinorUnits)
            .ThenBy(item => item.Merchant)
            .Take(Math.Clamp(query.Limit, 1, 50))
            .ToListAsync(cancellationToken)
            .ConfigureAwait(false);

        var items = rawItems.Select(item => new MerchantSpend(item.Merchant, MoneyConversions.ToDecimal(item.TotalMinorUnits), item.Count)).ToList();
        return new TopMerchantsResult(true, query.Start, query.End, query.AccountId, items);
    }

    public async Task<CategoryBreakdownResult> GetCategoryBreakdownAsync(CategoryBreakdownQuery query, CancellationToken cancellationToken = default)
    {
        await using var dbContext = await dbContextFactory.CreateDbContextAsync(cancellationToken).ConfigureAwait(false);
        var filtered = ApplyFilters(dbContext.Transactions.AsNoTracking(), query.Start, query.End, query.AccountId, merchantQuery: null, categoryQuery: null, searchText: null, includeCredits: false);

        var rawItems = await filtered
            .GroupBy(transaction => transaction.CategoryName ?? "Uncategorised")
            .Select(group => new { Category = group.Key, TotalMinorUnits = group.Sum(transaction => -transaction.AmountMinorUnits), Count = group.Count() })
            .OrderByDescending(item => item.TotalMinorUnits)
            .ThenBy(item => item.Category)
            .Take(Math.Clamp(query.Limit, 1, 50))
            .ToListAsync(cancellationToken)
            .ConfigureAwait(false);

        var items = rawItems.Select(item => new CategorySpend(item.Category, MoneyConversions.ToDecimal(item.TotalMinorUnits), item.Count)).ToList();
        return new CategoryBreakdownResult(true, query.Start, query.End, query.AccountId, items);
    }

    private static IQueryable<TransactionEntity> ApplyFilters(
        IQueryable<TransactionEntity> query,
        DateTimeOffset? start,
        DateTimeOffset? end,
        string? accountId,
        string? merchantQuery,
        string? categoryQuery,
        string? searchText,
        bool includeCredits)
    {
        if (start is not null)
        {
            query = query.Where(transaction => transaction.DateUtc > start.Value.UtcDateTime);
        }

        if (end is not null)
        {
            query = query.Where(transaction => transaction.DateUtc <= end.Value.UtcDateTime);
        }

        if (!string.IsNullOrWhiteSpace(accountId))
        {
            query = query.Where(transaction => transaction.AccountId == accountId);
        }

        if (!includeCredits)
        {
            query = query.Where(transaction => transaction.AmountMinorUnits < 0);
        }

        var normalizedMerchant = TransactionTextNormalizer.Normalize(merchantQuery);
        if (!string.IsNullOrWhiteSpace(normalizedMerchant))
        {
            query = query.Where(transaction => transaction.MerchantNameNormalized.Contains(normalizedMerchant) || transaction.SearchTextNormalized.Contains(normalizedMerchant));
        }

        var normalizedCategory = TransactionTextNormalizer.Normalize(categoryQuery);
        if (!string.IsNullOrWhiteSpace(normalizedCategory))
        {
            query = query.Where(transaction => transaction.CategoryNameNormalized.Contains(normalizedCategory));
        }

        var normalizedSearch = TransactionTextNormalizer.Normalize(searchText);
        if (!string.IsNullOrWhiteSpace(normalizedSearch))
        {
            query = query.Where(transaction => transaction.SearchTextNormalized.Contains(normalizedSearch));
        }

        return query;
    }

    private static async Task<(decimal TotalSpend, int TransactionCount)> CalculateSpendAsync(
        AkahuDbContext dbContext,
        DateTimeOffset start,
        DateTimeOffset end,
        string merchantQuery,
        string? accountId,
        CancellationToken cancellationToken)
    {
        var filtered = ApplyFilters(dbContext.Transactions.AsNoTracking(), start, end, accountId, merchantQuery, categoryQuery: null, searchText: null, includeCredits: false);
        var amounts = await filtered.Select(transaction => transaction.AmountMinorUnits).ToListAsync(cancellationToken).ConfigureAwait(false);
        return (MoneyConversions.ToDecimal(amounts.Sum(amount => -amount)), amounts.Count);
    }

    private async Task<MerchantSpendComparisonResult> CompareSpendByMerchantByLocalMonthAsync(
        string merchantQuery,
        string currentMonth,
        string previousMonth,
        string? accountId,
        CancellationToken cancellationToken)
    {
        await using var dbContext = await dbContextFactory.CreateDbContextAsync(cancellationToken).ConfigureAwait(false);

        var current = await CalculateSpendForLocalMonthAsync(dbContext, currentMonth, merchantQuery, accountId, cancellationToken).ConfigureAwait(false);
        var previous = await CalculateSpendForLocalMonthAsync(dbContext, previousMonth, merchantQuery, accountId, cancellationToken).ConfigureAwait(false);

        var difference = current.TotalSpend - previous.TotalSpend;
        decimal? percentChange = previous.TotalSpend == 0m ? null : difference / previous.TotalSpend;

        return new MerchantSpendComparisonResult(
            Success: true,
            MerchantQuery: merchantQuery,
            CurrentStart: MonthStart(currentMonth),
            CurrentEnd: MonthEnd(currentMonth),
            PreviousStart: MonthStart(previousMonth),
            PreviousEnd: MonthEnd(previousMonth),
            AccountId: accountId,
            CurrentSpend: current.TotalSpend,
            PreviousSpend: previous.TotalSpend,
            Difference: difference,
            PercentChange: percentChange,
            CurrentTransactionCount: current.TransactionCount,
            PreviousTransactionCount: previous.TransactionCount);
    }

    private static async Task<(decimal TotalSpend, int TransactionCount)> CalculateSpendForLocalMonthAsync(
        AkahuDbContext dbContext,
        string yearMonth,
        string merchantQuery,
        string? accountId,
        CancellationToken cancellationToken)
    {
        var filtered = ApplyFilters(dbContext.Transactions.AsNoTracking(), start: null, end: null, accountId, merchantQuery, categoryQuery: null, searchText: null, includeCredits: false)
            .Where(transaction => transaction.LocalYearMonth == yearMonth);
        var amounts = await filtered.Select(transaction => transaction.AmountMinorUnits).ToListAsync(cancellationToken).ConfigureAwait(false);
        return (MoneyConversions.ToDecimal(amounts.Sum(amount => -amount)), amounts.Count);
    }

    private static void ValidateYearMonth(string value)
    {
        if (!DateOnly.TryParseExact($"{value}-01", "yyyy-MM-dd", out _))
        {
            throw new InvalidOperationException("Month values must use the yyyy-MM format.");
        }
    }

    private static DateTimeOffset MonthStart(string value)
    {
        var date = DateOnly.ParseExact($"{value}-01", "yyyy-MM-dd");
        return new DateTimeOffset(date.ToDateTime(TimeOnly.MinValue, DateTimeKind.Utc));
    }

    private static DateTimeOffset MonthEnd(string value)
    {
        return MonthStart(value).AddMonths(1).AddMilliseconds(-1);
    }
}
