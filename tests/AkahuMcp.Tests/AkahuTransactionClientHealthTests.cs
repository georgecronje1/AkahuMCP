using System.Net;
using AkahuMcp.Core.Configuration;
using AkahuMcp.Infrastructure.Akahu;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;

namespace AkahuMcp.Tests;

public sealed class AkahuTransactionClientHealthTests
{
    [Fact]
    public async Task CheckHealthAsync_ReturnsSuccessAndUserId_WhenAkahuAcceptsCredentials()
    {
        HttpRequestMessage? capturedRequest = null;
        using var httpClient = new HttpClient(new StubHttpMessageHandler(request =>
        {
            capturedRequest = request;

            return new HttpResponseMessage(HttpStatusCode.OK)
            {
                Content = new StringContent("""
                {
                  "success": true,
                  "item": {
                    "_id": "user_123"
                  }
                }
                """)
            };
        }))
        {
            BaseAddress = new Uri("https://api.akahu.io")
        };

        var client = new AkahuTransactionClient(
            httpClient,
            Options.Create(new AkahuOptions
            {
                AppToken = "app_token",
                UserAccessToken = "user_token",
                BaseUrl = "https://api.akahu.io"
            }),
            NullLogger<AkahuTransactionClient>.Instance);

        var result = await client.CheckHealthAsync(CancellationToken.None);

        Assert.True(result.Success);
        Assert.Equal(200, result.StatusCode);
        Assert.Equal("/v1/me", result.Endpoint);
        Assert.Equal("user_123", result.UserId);
        Assert.NotNull(capturedRequest);
        Assert.Equal(HttpMethod.Get, capturedRequest!.Method);
        Assert.Equal("Bearer", capturedRequest.Headers.Authorization?.Scheme);
        Assert.Equal("user_token", capturedRequest.Headers.Authorization?.Parameter);
        Assert.Equal("app_token", capturedRequest.Headers.GetValues("X-Akahu-Id").Single());
    }

    [Fact]
    public async Task CheckHealthAsync_ReturnsFailure_WhenAkahuRejectsCredentials()
    {
        using var httpClient = new HttpClient(new StubHttpMessageHandler(_ =>
            new HttpResponseMessage(HttpStatusCode.Unauthorized)
            {
                Content = new StringContent("{\"message\":\"invalid token\"}")
            }))
        {
            BaseAddress = new Uri("https://api.akahu.io")
        };

        var client = new AkahuTransactionClient(
            httpClient,
            Options.Create(new AkahuOptions
            {
                AppToken = "app_token",
                UserAccessToken = "user_token",
                BaseUrl = "https://api.akahu.io"
            }),
            NullLogger<AkahuTransactionClient>.Instance);

        var result = await client.CheckHealthAsync(CancellationToken.None);

        Assert.False(result.Success);
        Assert.Equal(401, result.StatusCode);
        Assert.Equal("invalid token", result.Message);
    }

    private sealed class StubHttpMessageHandler(Func<HttpRequestMessage, HttpResponseMessage> responseFactory) : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            return Task.FromResult(responseFactory(request));
        }
    }
}
