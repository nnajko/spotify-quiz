using SharedKernel;

namespace Application.Common.Interfaces;

public interface IPreviewLookupService
{
    Task<Result<string?>> LookupPreviewUrlAsync(string? isrc, string artist, string title, CancellationToken cancellationToken = default);
}
