using System.Net.Http.Headers;
using System.Text.Json;
using AkahuMcp.Core.Configuration;
using AkahuMcp.Core.Contracts;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace AkahuMcp.Infrastructure.Akahu;

internal sealed class AkahuTransactionClient
{
    private static readonly JsonSerializerOptions SerializerOptions = new(JsonSerializerDefaults.Web);

    private readonly HttpClient _httpClient;
    private readonly AkahuOptions _options;
    private readonly ILogger<AkahuTransactionClient> _logger;

    public AkahuTransactionClient(HttpClient httpClient, IOptions<AkahuOptions> options, ILogger<AkahuTransactionClient> logger)
    {
        _httpClient = httpClient;
        _options = options.Value;
        _logger = logger;
    }

    public async Task<IReadOnlyList<AkahuTransactionSnapshot>> GetTransactionsAsync(DateTimeOffset start, DateTimeOffset end, string? accountId, CancellationToken cancellationToken)
    {
        ValidateCredentials();

        var items = new List<AkahuTransactionSnapshot>();
        string? cursor = null;

        do
        {
            using var request = CreateRequest(start, end, accountId, cursor);
            using var response = await _httpClient.SendAsync(request, cancellationToken).ConfigureAwait(false);
            var responseContent = await response.Content.ReadAsStringAsync(cancellationToken).ConfigureAwait(false);

            if (!response.IsSuccessStatusCode)
            {
                throw new InvalidOperationException($"Akahu returned {(int)response.StatusCode}: {responseContent}");
            }

            using var document = JsonDocument.Parse(responseContent);
            var root = document.RootElement;
            if (!root.TryGetProperty("items", out var itemsProperty) || itemsProperty.ValueKind != JsonValueKind.Array)
            {
                throw new InvalidOperationException("Akahu response did not contain an items array.");
            }

            foreach (var item in itemsProperty.EnumerateArray())
            {
                var rawJson = item.GetRawText();
                var transaction = JsonSerializer.Deserialize<AkahuTransactionDto>(rawJson, SerializerOptions)
                    ?? throw new InvalidOperationException("Failed to deserialize an Akahu transaction.");
                if (string.IsNullOrWhiteSpace(transaction.Id))
                {
                    _logger.LogWarning("Skipping transaction without an id in Akahu response.");
                    continue;
                }

                items.Add(new AkahuTransactionSnapshot(transaction, rawJson));
            }

            cursor = null;
            if (root.TryGetProperty("cursor", out var cursorProperty)
                && cursorProperty.ValueKind == JsonValueKind.Object
                && cursorProperty.TryGetProperty("next", out var nextProperty)
                && nextProperty.ValueKind != JsonValueKind.Null)
            {
                cursor = nextProperty.GetString();
            }
        }
        while (!string.IsNullOrWhiteSpace(cursor));

        return items;
    }

    public async Task<AkahuHealthCheckResult> CheckHealthAsync(CancellationToken cancellationToken)
    {
        const string endpoint = "/v1/me";

        try
        {
            ValidateCredentials();

            using var request = CreateAuthenticatedRequest(endpoint);
            using var response = await _httpClient.SendAsync(request, cancellationToken).ConfigureAwait(false);
            var responseContent = await response.Content.ReadAsStringAsync(cancellationToken).ConfigureAwait(false);

            string? userId = null;
            var apiSuccess = response.IsSuccessStatusCode;
            var message = response.ReasonPhrase ?? "Akahu health check completed.";

            if (!string.IsNullOrWhiteSpace(responseContent))
            {
                using var document = JsonDocument.Parse(responseContent);
                var root = document.RootElement;

                if (root.TryGetProperty("success", out var successProperty) && successProperty.ValueKind is JsonValueKind.True or JsonValueKind.False)
                {
                    apiSuccess &= successProperty.GetBoolean();
                }

                if (root.TryGetProperty("item", out var itemProperty) && itemProperty.ValueKind == JsonValueKind.Object)
                {
                    if (itemProperty.TryGetProperty("_id", out var idProperty) && idProperty.ValueKind == JsonValueKind.String)
                    {
                        userId = idProperty.GetString();
                    }
                }

                if (root.TryGetProperty("message", out var messageProperty) && messageProperty.ValueKind == JsonValueKind.String)
                {
                    message = messageProperty.GetString() ?? message;
                }
                else if (!response.IsSuccessStatusCode)
                {
                    message = responseContent;
                }
            }

            return new AkahuHealthCheckResult(
                Success: apiSuccess,
                BaseUrl: _httpClient.BaseAddress?.ToString() ?? _options.BaseUrl,
                Endpoint: endpoint,
                StatusCode: (int)response.StatusCode,
                UserId: userId,
                Message: apiSuccess ? "Akahu API reachable and credentials accepted." : message,
                CheckedAt: DateTimeOffset.UtcNow);
        }
        catch (Exception exception)
        {
            _logger.LogWarning(exception, "Akahu health check failed.");
            return new AkahuHealthCheckResult(
                Success: false,
                BaseUrl: _httpClient.BaseAddress?.ToString() ?? _options.BaseUrl,
                Endpoint: endpoint,
                StatusCode: 0,
                UserId: null,
                Message: exception.Message,
                CheckedAt: DateTimeOffset.UtcNow);
        }
    }

    private HttpRequestMessage CreateRequest(DateTimeOffset start, DateTimeOffset end, string? accountId, string? cursor)
    {
        var path = string.IsNullOrWhiteSpace(accountId)
            ? "/v1/transactions"
            : $"/v1/accounts/{Uri.EscapeDataString(accountId)}/transactions";

        var queryValues = new List<string>
        {
            $"start={Uri.EscapeDataString(start.ToString("O"))}",
            $"end={Uri.EscapeDataString(end.ToString("O"))}"
        };

        if (!string.IsNullOrWhiteSpace(cursor))
        {
            queryValues.Add($"cursor={Uri.EscapeDataString(cursor)}");
        }

        return CreateAuthenticatedRequest($"{path}?{string.Join('&', queryValues)}");
    }

    private HttpRequestMessage CreateAuthenticatedRequest(string relativeUri)
    {
        var request = new HttpRequestMessage(HttpMethod.Get, relativeUri);
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", _options.UserAccessToken);
        request.Headers.Add("X-Akahu-Id", _options.AppToken);
        return request;
    }

    private void ValidateCredentials()
    {
        if (string.IsNullOrWhiteSpace(_options.AppToken) || string.IsNullOrWhiteSpace(_options.UserAccessToken))
        {
            throw new InvalidOperationException("Akahu credentials are missing. Set Akahu__AppToken and Akahu__UserAccessToken, or load them from .env.");
        }
    }
}
