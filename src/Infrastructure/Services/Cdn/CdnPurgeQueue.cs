using System.Threading.Channels;

namespace Infrastructure.Services.Cdn;

/// <summary>One queued purge: page URLs, owners whose profile URL is looked up later, or the whole site.</summary>
/// <param name="Urls">Absolute URLs to purge.</param>
/// <param name="OwnerIds">Quiz owners whose profile page (/u/username) should be purged too.</param>
/// <param name="Everything">Purge the whole zone instead of single URLs.</param>
/// <param name="IsRepeat">The delayed second purge, which isn't repeated again.</param>
internal sealed record CdnPurgeRequest(
    IReadOnlyCollection<string> Urls,
    IReadOnlyCollection<Guid> OwnerIds,
    bool Everything,
    bool IsRepeat = false);

/// <summary>
/// In-memory queue between request handlers (writers) and <see cref="CloudflareCachePurgeWorker"/>
/// (the single reader). Writes never block: when the queue is full the oldest request is dropped,
/// which at worst leaves a page cached until its normal expiry.
/// </summary>
internal sealed class CdnPurgeQueue
{
    internal const int Capacity = 10_000;

    private readonly Channel<CdnPurgeRequest> _channel = Channel.CreateBounded<CdnPurgeRequest>(
        new BoundedChannelOptions(Capacity)
        {
            FullMode = BoundedChannelFullMode.DropOldest,
            SingleReader = true
        });

    public ChannelReader<CdnPurgeRequest> Reader => _channel.Reader;

    public void Enqueue(CdnPurgeRequest request) => _channel.Writer.TryWrite(request);
}
