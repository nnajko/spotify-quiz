using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json.Serialization;

using Infrastructure.Options;

using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace Infrastructure.Services.Cdn;

/// <summary>
/// Calls Cloudflare's purge_cache endpoint. Never throws: failures are logged, and the page simply
/// stays cached until its normal expiry.
/// </summary>
internal sealed partial class CloudflarePurgeClient
{
    /// <summary>Cloudflare accepts at most 30 URLs per purge-by-URL request.</summary>
    internal const int MaxUrlsPerRequest = 30;

    private readonly HttpClient _httpClient;
    private readonly CloudflareOptions _options;
    private readonly ILogger<CloudflarePurgeClient> _logger;

    public CloudflarePurgeClient(HttpClient httpClient, IOptions<CloudflareOptions> options, ILogger<CloudflarePurgeClient> logger)
    {
        _httpClient = httpClient;
        _options = options.Value;
        _logger = logger;
        _httpClient.BaseAddress ??= new Uri("https://api.cloudflare.com/client/v4/");
    }

    /// <summary>Purges the whole zone.</summary>
    public Task<bool> PurgeEverythingAsync(CancellationToken cancellationToken) =>
        SendAsync(new PurgeRequest { PurgeEverything = true }, "everything", cancellationToken);

    /// <summary>Purges the given URLs, in chunks of <see cref="MaxUrlsPerRequest"/>.</summary>
    /// <returns>Whether every chunk succeeded.</returns>
    public async Task<bool> PurgeUrlsAsync(IReadOnlyCollection<string> urls, CancellationToken cancellationToken)
    {
        bool allSucceeded = true;
        foreach (string[] chunk in urls.Chunk(MaxUrlsPerRequest))
        {
            bool succeeded = await SendAsync(new PurgeRequest { Files = chunk }, $"{chunk.Length} URLs", cancellationToken)
                .ConfigureAwait(false);
            allSucceeded &= succeeded;
        }

        return allSucceeded;
    }

    private async Task<bool> SendAsync(PurgeRequest body, string description, CancellationToken cancellationToken)
    {
        try
        {
            using HttpRequestMessage request = new(HttpMethod.Post, $"zones/{_options.ZoneId}/purge_cache")
            {
                Content = JsonContent.Create(body)
            };
            request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", _options.ApiToken);

            using HttpResponseMessage response = await _httpClient.SendAsync(request, cancellationToken).ConfigureAwait(false);
            PurgeResponse? result = await ReadResponseAsync(response, cancellationToken).ConfigureAwait(false);

            if (response.IsSuccessStatusCode && result?.Success == true)
            {
                LogPurged(_logger, description);
                return true;
            }

            string errors = result?.Errors is { Length: > 0 } list
                ? string.Join("; ", list.Select(e => $"{e.Code}: {e.Message}"))
                : "no error details";
            LogPurgeFailed(_logger, description, (int)response.StatusCode, errors);
            return false;
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            throw;
        }
#pragma warning disable CA1031 // Catch general exception – a failed purge must never take the worker down.
        catch (Exception ex)
#pragma warning restore CA1031
        {
            LogPurgeError(_logger, description, ex);
            return false;
        }
    }

    private static async Task<PurgeResponse?> ReadResponseAsync(HttpResponseMessage response, CancellationToken cancellationToken)
    {
        try
        {
            return await response.Content.ReadFromJsonAsync<PurgeResponse>(cancellationToken).ConfigureAwait(false);
        }
        catch (System.Text.Json.JsonException)
        {
            return null;
        }
    }

    [LoggerMessage(Level = LogLevel.Information, Message = "Purged Cloudflare cache: {Description}")]
    private static partial void LogPurged(ILogger logger, string description);

    [LoggerMessage(Level = LogLevel.Warning, Message = "Cloudflare cache purge of {Description} failed with HTTP {StatusCode}: {Errors}")]
    private static partial void LogPurgeFailed(ILogger logger, string description, int statusCode, string errors);

    [LoggerMessage(Level = LogLevel.Warning, Message = "Cloudflare cache purge of {Description} failed")]
    private static partial void LogPurgeError(ILogger logger, string description, Exception exception);

    private sealed class PurgeRequest
    {
        [JsonPropertyName("files")]
        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
        public IReadOnlyCollection<string>? Files { get; init; }

        [JsonPropertyName("purge_everything")]
        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)]
        public bool PurgeEverything { get; init; }
    }

    private sealed class PurgeResponse
    {
        [JsonPropertyName("success")]
        public bool Success { get; init; }

        [JsonPropertyName("errors")]
        public PurgeError[]? Errors { get; init; }
    }

    private sealed class PurgeError
    {
        [JsonPropertyName("code")]
        public int Code { get; init; }

        [JsonPropertyName("message")]
        public string? Message { get; init; }
    }
}
