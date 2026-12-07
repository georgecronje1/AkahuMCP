using AkahuMcp.Core.Contracts;
using AkahuMcp.Infrastructure.Akahu;

namespace AkahuMcp.Infrastructure.Services;

internal sealed class AkahuHealthCheckService(AkahuTransactionClient client) : IAkahuHealthCheckService
{
    public Task<AkahuHealthCheckResult> CheckHealthAsync(CancellationToken cancellationToken = default)
    {
        return client.CheckHealthAsync(cancellationToken);
    }
}