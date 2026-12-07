using AkahuMcp.Core.Configuration;
using AkahuMcp.Core.Contracts;
using AkahuMcp.Infrastructure.Persistence;
using AkahuMcp.Infrastructure.Services;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;

namespace AkahuMcp.Tests;

public sealed class TransactionImportAndQueryTests : IAsyncLifetime
{
    private readonly SqliteConnection _connection = new("Data Source=:memory:");
    private DbContextOptions<AkahuDbContext> _dbContextOptions = default!;

    public async Task InitializeAsync()
    {
        await _connection.OpenAsync();
        _dbContextOptions = new DbContextOptionsBuilder<AkahuDbContext>()
            .UseSqlite(_connection)
            .Options;

        await using var dbContext = new AkahuDbContext(_dbContextOptions);
        await dbContext.Database.EnsureCreatedAsync();
    }

    public async Task DisposeAsync()
    {
        await _connection.DisposeAsync();
    }

    [Fact]
    public async Task ImportAsync_SeedsTransactionsAndSupportsMerchantMonthComparison()
    {
        var importer = CreateImporter();
        var queries = CreateQueries();
        var filePath = Path.Combine(AppContext.BaseDirectory, "sample-transactions.json");

        var importResult = await importer.ImportAsync(new ImportTransactionsRequest(filePath, ReplaceExisting: true));
        var comparison = await queries.CompareSpendByMerchantByMonthAsync("afterpay", "2025-05", "2025-04");

        Assert.True(importResult.Success);
        Assert.True(importResult.ImportedCount > 0);
        Assert.Equal(92.40m, comparison.CurrentSpend);
        Assert.Equal(320.50m, comparison.PreviousSpend);
        Assert.Equal(-228.10m, comparison.Difference);
    }

    [Fact]
    public async Task ListAsync_FallsBackToDescriptionWhenMerchantEnrichmentIsMissing()
    {
        var importer = CreateImporter();
        var queries = CreateQueries();
        var filePath = Path.Combine(AppContext.BaseDirectory, "sample-transactions.json");

        await importer.ImportAsync(new ImportTransactionsRequest(filePath, ReplaceExisting: true));
        var result = await queries.ListAsync(new TransactionListQuery(MerchantQuery: "demo repair shop", Limit: 10));

        Assert.True(result.Success);
        Assert.Single(result.Items);
        Assert.Equal("Demo Repair Shop", result.Items[0].Description);
        Assert.Null(result.Items[0].MerchantName);
    }

    private TransactionImportService CreateImporter()
    {
        var options = Options.Create(new AkahuOptions { SampleFilePath = "sample-transactions.json" });
        return new TransactionImportService(
            new TransactionMirrorStore(CreateFactory(), TimeZoneInfo.FindSystemTimeZoneById("Pacific/Auckland"), TimeProvider.System, NullLogger<TransactionMirrorStore>.Instance),
            options,
            TimeProvider.System,
            NullLogger<TransactionImportService>.Instance);
    }

    private TransactionQueryService CreateQueries()
    {
        return new TransactionQueryService(CreateFactory());
    }

    private IDbContextFactory<AkahuDbContext> CreateFactory()
    {
        return new TestDbContextFactory(_dbContextOptions);
    }

    private sealed class TestDbContextFactory(DbContextOptions<AkahuDbContext> options) : IDbContextFactory<AkahuDbContext>
    {
        public AkahuDbContext CreateDbContext()
        {
            return new AkahuDbContext(options);
        }

        public ValueTask<AkahuDbContext> CreateDbContextAsync(CancellationToken cancellationToken = default)
        {
            return ValueTask.FromResult(new AkahuDbContext(options));
        }
    }
}
