using System.ComponentModel;
using AkahuMcp.Core.Contracts;
using AkahuMcp.Server.Support;
using ModelContextProtocol.Server;

namespace AkahuMcp.Server.Tools;

[McpServerToolType]
public sealed class TransactionTools(
    IAkahuHealthCheckService healthCheckService,
    ITransactionImportService importService,
    ITransactionSyncService syncService,
    ITransactionQueryService queryService)
{
    [McpServerTool, Description("Returns a simple liveness response so you can verify the MCP server is responding.")]
    public string Ping()
    {
        return ToolResponseSerializer.Serialize(new PingResult(
            Success: true,
            Message: "pong",
            RespondedAt: DateTimeOffset.UtcNow));
    }

    [McpServerTool, Description("Performs a lightweight authenticated Akahu API request to verify the API is reachable and the configured credentials are valid.")]
    public async Task<string> HealthCheck()
    {
        try
        {
            var result = await healthCheckService.CheckHealthAsync().ConfigureAwait(false);
            return ToolResponseSerializer.Serialize(result);
        }
        catch (Exception exception)
        {
            return ToolResponseSerializer.SerializeError(exception.Message);
        }
    }

    [McpServerTool, Description("Imports transactions from a local JSON file into SQLite. Defaults to the synthetic sample-transactions.json fixture for offline use.")]
    public async Task<string> ImportTransactionsFromFile(
        [Description("Optional absolute or relative path to a JSON file. Defaults to the configured sample file.")] string? filePath = null,
        [Description("When true, clears existing transactions before importing the file.")] bool replaceExisting = true)
    {
        try
        {
            var result = await importService.ImportAsync(new ImportTransactionsRequest(filePath, replaceExisting)).ConfigureAwait(false);
            return ToolResponseSerializer.Serialize(result);
        }
        catch (Exception exception)
        {
            return ToolResponseSerializer.SerializeError(exception.Message);
        }
    }

    [McpServerTool, Description("Synchronises settled transactions from Akahu into the local SQLite mirror.")]
    public async Task<string> SyncTransactions(
        [Description("Optional ISO 8601 start timestamp. Akahu treats start as exclusive.")] string? start = null,
        [Description("Optional ISO 8601 end timestamp. Akahu treats end as inclusive.")] string? end = null,
        [Description("Optional Akahu account id to limit sync to one account.")] string? accountId = null,
        [Description("When true, uses the configured default start date or a 90 day fallback instead of the incremental lookback window.")] bool fullResync = false,
        [Description("When true, removes local rows in the refreshed window that no longer exist in Akahu.")] bool reconcileWindow = true)
    {
        try
        {
            var request = new SyncTransactionsRequest(ParseDate(start), ParseDate(end), accountId, fullResync, reconcileWindow);
            var result = await syncService.SyncAsync(request).ConfigureAwait(false);
            return ToolResponseSerializer.Serialize(result);
        }
        catch (Exception exception)
        {
            return ToolResponseSerializer.SerializeError(exception.Message);
        }
    }

    [McpServerTool, Description("Returns the last sync status for the full account set or a specific Akahu account.")]
    public async Task<string> GetSyncStatus([Description("Optional Akahu account id to inspect a per-account sync state.")] string? accountId = null)
    {
        try
        {
            var result = await syncService.GetStatusAsync(accountId).ConfigureAwait(false);
            return ToolResponseSerializer.Serialize(result);
        }
        catch (Exception exception)
        {
            return ToolResponseSerializer.SerializeError(exception.Message);
        }
    }

    [McpServerTool, Description("Lists locally stored transactions with optional merchant, category, text, account, and date filters.")]
    public async Task<string> ListTransactions(
        [Description("Optional ISO 8601 start timestamp. The local filter uses start as exclusive.")] string? start = null,
        [Description("Optional ISO 8601 end timestamp. The local filter uses end as inclusive.")] string? end = null,
        [Description("Optional merchant name filter. This also falls back to description text when enrichment is missing.")] string? merchantQuery = null,
        [Description("Optional category name filter.")] string? categoryQuery = null,
        [Description("Optional broader free-text search against merchant, description, and category.")] string? searchText = null,
        [Description("Optional Akahu account id filter.")] string? accountId = null,
        [Description("When true, includes positive-credit rows as well as spend rows.")] bool includeCredits = false,
        [Description("Maximum rows to return, between 1 and 250.")] int limit = 50,
        [Description("Number of matching rows to skip before returning results.")] int offset = 0)
    {
        try
        {
            var result = await queryService.ListAsync(new TransactionListQuery(ParseDate(start), ParseDate(end), merchantQuery, categoryQuery, searchText, accountId, includeCredits, limit, offset)).ConfigureAwait(false);
            return ToolResponseSerializer.Serialize(result);
        }
        catch (Exception exception)
        {
            return ToolResponseSerializer.SerializeError(exception.Message);
        }
    }

    [McpServerTool, Description("Summarises total spend, income, and net cashflow over a period, with optional merchant and category filters.")]
    public async Task<string> SummarizeSpend(
        [Description("Optional ISO 8601 start timestamp.")] string? start = null,
        [Description("Optional ISO 8601 end timestamp.")] string? end = null,
        [Description("Optional merchant name filter.")] string? merchantQuery = null,
        [Description("Optional category name filter.")] string? categoryQuery = null,
        [Description("Optional Akahu account id filter.")] string? accountId = null)
    {
        try
        {
            var result = await queryService.SummarizeSpendAsync(new SpendSummaryQuery(ParseDate(start), ParseDate(end), merchantQuery, categoryQuery, accountId)).ConfigureAwait(false);
            return ToolResponseSerializer.Serialize(result);
        }
        catch (Exception exception)
        {
            return ToolResponseSerializer.SerializeError(exception.Message);
        }
    }

    [McpServerTool, Description("Compares spending for a merchant across two explicit periods.")]
    public async Task<string> CompareSpendByMerchant(
        [Description("Merchant search term, such as 'uber eats'.")] string merchantQuery,
        [Description("ISO 8601 start timestamp for the current period.")] string currentStart,
        [Description("ISO 8601 end timestamp for the current period.")] string currentEnd,
        [Description("ISO 8601 start timestamp for the previous period.")] string previousStart,
        [Description("ISO 8601 end timestamp for the previous period.")] string previousEnd,
        [Description("Optional Akahu account id filter.")] string? accountId = null)
    {
        try
        {
            var result = await queryService.CompareSpendByMerchantAsync(
                new SpendComparisonQuery(
                    merchantQuery,
                    ParseRequiredDate(currentStart),
                    ParseRequiredDate(currentEnd),
                    ParseRequiredDate(previousStart),
                    ParseRequiredDate(previousEnd),
                    accountId)).ConfigureAwait(false);
            return ToolResponseSerializer.Serialize(result);
        }
        catch (Exception exception)
        {
            return ToolResponseSerializer.SerializeError(exception.Message);
        }
    }

    [McpServerTool, Description("Compares spending for a merchant across two local NZ month buckets using yyyy-MM values, for example currentMonth='2026-05' and previousMonth='2026-04'.")]
    public async Task<string> CompareSpendByMerchantByMonth(
        [Description("Merchant search term, such as 'uber eats'.")] string merchantQuery,
        [Description("Current month in yyyy-MM format.")] string currentMonth,
        [Description("Previous month in yyyy-MM format.")] string previousMonth,
        [Description("Optional Akahu account id filter.")] string? accountId = null)
    {
        try
        {
            var result = await queryService.CompareSpendByMerchantByMonthAsync(merchantQuery, currentMonth, previousMonth, accountId).ConfigureAwait(false);
            return ToolResponseSerializer.Serialize(result);
        }
        catch (Exception exception)
        {
            return ToolResponseSerializer.SerializeError(exception.Message);
        }
    }

    [McpServerTool, Description("Returns the highest-spend merchants over a period.")]
    public async Task<string> TopMerchants(
        [Description("Optional ISO 8601 start timestamp.")] string? start = null,
        [Description("Optional ISO 8601 end timestamp.")] string? end = null,
        [Description("Optional Akahu account id filter.")] string? accountId = null,
        [Description("Maximum merchant rows to return, between 1 and 50.")] int limit = 10)
    {
        try
        {
            var result = await queryService.GetTopMerchantsAsync(new TopMerchantsQuery(ParseDate(start), ParseDate(end), accountId, limit)).ConfigureAwait(false);
            return ToolResponseSerializer.Serialize(result);
        }
        catch (Exception exception)
        {
            return ToolResponseSerializer.SerializeError(exception.Message);
        }
    }

    [McpServerTool, Description("Breaks spending down by category over a period.")]
    public async Task<string> SpendingByCategory(
        [Description("Optional ISO 8601 start timestamp.")] string? start = null,
        [Description("Optional ISO 8601 end timestamp.")] string? end = null,
        [Description("Optional Akahu account id filter.")] string? accountId = null,
        [Description("Maximum category rows to return, between 1 and 50.")] int limit = 10)
    {
        try
        {
            var result = await queryService.GetCategoryBreakdownAsync(new CategoryBreakdownQuery(ParseDate(start), ParseDate(end), accountId, limit)).ConfigureAwait(false);
            return ToolResponseSerializer.Serialize(result);
        }
        catch (Exception exception)
        {
            return ToolResponseSerializer.SerializeError(exception.Message);
        }
    }

    private static DateTimeOffset? ParseDate(string? value)
    {
        if (string.IsNullOrWhiteSpace(value))
        {
            return null;
        }

        if (DateTimeOffset.TryParse(value, out var result))
        {
            return result;
        }

        throw new InvalidOperationException($"Unable to parse '{value}' as an ISO 8601 date/time value.");
    }

    private static DateTimeOffset ParseRequiredDate(string value)
    {
        return ParseDate(value) ?? throw new InvalidOperationException("A required date parameter was missing.");
    }
}
