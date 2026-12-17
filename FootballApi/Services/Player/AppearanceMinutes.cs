namespace FootballApi.Services.Player;

/// <summary>
/// Computed minutes for one appearance row.
/// </summary>
/// <param name="MinutesPlayed">Non-negative minutes between entry and exit point.</param>
/// <param name="MinuteOutEstimated">
/// True when the source row had no recorded exit minute and the exit point was assumed
/// (90 for a regular match, 120 for a match with a penalty shootout).
/// </param>
public readonly record struct AppearanceMinutesResult(int MinutesPlayed, bool MinuteOutEstimated);

/// <summary>
/// Shared minutes computation for player appearance rows (appearances list and
/// player stats must never drift, so both go through this helper).
///
/// Rules:
/// - start = minuteIn ?? 0 (a starter without a recorded entry is assumed on from kick-off).
/// - end = minuteOut ?? (matchHadShootout ? 120 : 90) — a missing exit minute means the
///   player stayed on until full time.
/// - minutesPlayed = max(0, end - start).
///
/// Known limits (intentional; see docs/business_logic.md):
/// - Stoppage time is ignored; minute values are the raw FotMob minutes.
/// - Extra time decided WITHOUT a shootout is undercounted: the end is capped at 90
///   because the shootout flag is the only signal available for a match that ran long.
/// </summary>
public static class AppearanceMinutes
{
    private const int RegularTimeEnd = 90;
    private const int ExtraTimeEndWithShootout = 120;

    /// <param name="isStarter">
    /// Kept in the signature for symmetry with the appearance row; unused today because
    /// entry is derived from minuteIn alone (the view excludes unused substitutes).
    /// </param>
    public static AppearanceMinutesResult Compute(
        bool? isStarter, int? minuteIn, int? minuteOut, bool matchHadShootout)
    {
        var start = minuteIn ?? 0;
        var end = minuteOut ?? (matchHadShootout ? ExtraTimeEndWithShootout : RegularTimeEnd);
        return new AppearanceMinutesResult(Math.Max(0, end - start), minuteOut is null);
    }
}
