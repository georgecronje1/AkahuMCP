using AkahuMcp.Core.Configuration;
using AkahuMcp.Core.Contracts;
using AkahuMcp.Infrastructure.Akahu;
using AkahuMcp.Infrastructure.Persistence;
using AkahuMcp.Infrastructure.Services;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;

namespace AkahuMcp.Infrastructure.DependencyInjection;

public static class AkahuServiceCollectionExtensions
{
    public static IServiceCollection AddAkahuMcp(this IServiceCollection services, IConfiguration configuration)
    {
        services
            .AddOptions<AkahuOptions>()
            .Bind(configuration.GetSection(AkahuOptions.SectionName))
            .ValidateDataAnnotations();

        services
            .AddOptions<StorageOptions>()
            .Bind(configuration.GetSection(StorageOptions.SectionName))
            .ValidateDataAnnotations()
            .ValidateOnStart();

        services.AddSingleton(TimeProvider.System);
        services.AddSingleton(serviceProvider =>
        {
            var options = serviceProvider.GetRequiredService<IOptions<AkahuOptions>>().Value;
            return TimeZoneInfo.FindSystemTimeZoneById(options.LocalTimeZoneId);
        });

        services.AddDbContextFactory<AkahuDbContext>((serviceProvider, optionsBuilder) =>
        {
            var storageOptions = serviceProvider.GetRequiredService<IOptions<StorageOptions>>().Value;
            var databasePath = ResolveDatabasePath(storageOptions.DatabasePath);
            var directory = Path.GetDirectoryName(databasePath);
            if (!string.IsNullOrWhiteSpace(directory))
            {
                Directory.CreateDirectory(directory);
            }

            optionsBuilder.UseSqlite($"Data Source={databasePath}");
        });

        services.AddHttpClient<AkahuTransactionClient>((serviceProvider, client) =>
        {
            var options = serviceProvider.GetRequiredService<IOptions<AkahuOptions>>().Value;
            client.BaseAddress = new Uri(options.BaseUrl);
            client.Timeout = TimeSpan.FromSeconds(60);
        });

        services.AddScoped<TransactionMirrorStore>();
        services.AddScoped<IAkahuHealthCheckService, AkahuHealthCheckService>();
        services.AddScoped<ITransactionImportService, TransactionImportService>();
        services.AddScoped<ITransactionQueryService, TransactionQueryService>();
        services.AddScoped<ITransactionSyncService, TransactionSyncService>();
        return services;
    }

    public static async Task InitializeAkahuDatabaseAsync(this IServiceProvider serviceProvider, CancellationToken cancellationToken = default)
    {
        await using var scope = serviceProvider.CreateAsyncScope();
        var factory = scope.ServiceProvider.GetRequiredService<IDbContextFactory<AkahuDbContext>>();
        await using var dbContext = await factory.CreateDbContextAsync(cancellationToken).ConfigureAwait(false);
        await dbContext.Database.EnsureCreatedAsync(cancellationToken).ConfigureAwait(false);
    }

    private static string ResolveDatabasePath(string databasePath)
    {
        return Path.IsPathRooted(databasePath)
            ? databasePath
            : Path.GetFullPath(Path.Combine(Directory.GetCurrentDirectory(), databasePath));
    }
}
