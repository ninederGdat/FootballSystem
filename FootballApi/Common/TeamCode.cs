using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;

namespace FootballApi.Common;

public static class TeamCode
{
    private static readonly Dictionary<long, string> Overrides = new()
    {
        [8455] = "CFC",
        [9848] = "RCSA",
        [8456] = "MCI",
        [10203] = "NFO"
    };

    public static string For(long? teamId, string? name)
    {
        if (teamId is { } id && Overrides.TryGetValue(id, out var code))
            return code;

        if (string.IsNullOrWhiteSpace(name) || name.Trim().Equals("Unknown", StringComparison.OrdinalIgnoreCase))
            return "---";

        var tokens = Regex.Split(Normalize(name), "[^\\p{L}\\p{Nd}]+")
            .Where(token => token.Any(char.IsLetter))
            .ToList();

        if (tokens.Count == 0)
            return "---";

        var letters = tokens.Count == 1 ? tokens[0].Take(3) : tokens.Take(3).Select(token => token[0]);
        return string.Concat(letters).ToUpperInvariant();
    }

    private static string Normalize(string value) =>
        new(value.Normalize(NormalizationForm.FormD)
            .Where(ch => CharUnicodeInfo.GetUnicodeCategory(ch) != UnicodeCategory.NonSpacingMark)
            .ToArray());
}
