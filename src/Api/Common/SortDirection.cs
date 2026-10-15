using SharedKernel;

namespace Api.Common;

/// <summary>Parses the <c>dir</c> query parameter of sortable admin lists ("asc" or "desc").</summary>
internal static class SortDirection
{
    public static readonly ApplicationError InvalidDirection = new("Sort.InvalidDirection", "dir must be 'asc' or 'desc'.");

    /// <summary>Missing means descending (newest first), matching the lists' default order.</summary>
    public static bool TryParse(string? value, out bool descending)
    {
        if (string.IsNullOrEmpty(value) || string.Equals(value, "desc", StringComparison.OrdinalIgnoreCase))
        {
            descending = true;
            return true;
        }

        descending = false;
        return string.Equals(value, "asc", StringComparison.OrdinalIgnoreCase);
    }
}
