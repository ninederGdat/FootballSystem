namespace FootballApi.Repositories.Common;

/// <summary>
/// Splits id lists into fixed-size chunks for postgrest <c>IN (...)</c> filters so the
/// request URL stays short when a player has many matches (AGENTS.md postgrest notes).
/// </summary>
public static class IdChunks
{
    public const int DefaultSize = 50;

    /// <summary>Returns consecutive chunks of at most <paramref name="size"/> ids,
    /// preserving order; empty input yields no chunks.</summary>
    public static IEnumerable<List<long>> Split(IReadOnlyCollection<long> ids, int size = DefaultSize)
    {
        if (size < 1)
            throw new ArgumentOutOfRangeException(nameof(size), size, "Chunk size must be at least 1.");

        for (var offset = 0; offset < ids.Count; offset += size)
        {
            yield return ids.Skip(offset).Take(size).ToList();
        }
    }
}
