export function formatMatchDate(iso: string): string {
  const date = new Date(iso);
  return date.toLocaleDateString(undefined, {
    day: "2-digit",
    month: "short",
    year: "numeric",
  });
}

export function formatMinute(
  minute: number,
  stoppageTime: number | null,
): string {
  return stoppageTime ? `${minute}+${stoppageTime}'` : `${minute}'`;
}

// minuteOut = null means "played to full time" per the backend rule
// (FootballApi AppearanceMinutes: end = 90, or 120 after a shootout). The
// backend flags such rows with minuteOutEstimated = true; the raw wire value
// is never coerced here - the estimate only surfaces as "FT" in the range
// and in the backend-computed total minutes.
export function formatAppearanceMinutes(
  minuteIn: number | null,
  minuteOut: number | null,
  minuteOutEstimated: boolean,
): string {
  const inStr = `${minuteIn ?? 0}'`;
  if (minuteOutEstimated || minuteOut === null) return `${inStr} – FT`;
  return `${inStr} – ${minuteOut}'`;
}

export function formatLoanDate(iso: string): string {
  return new Date(iso).toLocaleDateString(undefined, {
    month: "short",
    day: "numeric",
    year: "numeric",
    timeZone: "UTC",
  });
}

export function formatStatus(status: string): string {
  const map: Record<string, string> = {
    FINISHED: "FT",
    NOT_STARTED: "Upcoming",
    IN_PLAY: "Live",
    POSTPONED: "Postponed",
    CANCELLED: "Cancelled",
  };
  return map[status] ?? status;
}

export function formatMarketValue(value: number | null | undefined): string {
  if (value == null) return "—";

  const abs = Math.abs(value);

  if (abs >= 1_000_000) {
    return `€${(value / 1_000_000).toFixed(2)}M`;
  }
  if (abs >= 1_000) {
    return `€${(value / 1_000).toFixed(0)}K`;
  }
  return `€${value.toLocaleString()}`;
}

// Derives age from a DateOnly ISO string ("YYYY-MM-DD"). No year is
// stored on PlayerProfileDTO, so this mirrors the backend PlayerSummary
// age without adding an API field.
export function formatAge(dobIso: string | null): string {
  if (!dobIso) return "—";
  const dob = new Date(dobIso);
  if (Number.isNaN(dob.getTime())) return "—";
  const now = new Date();
  let age = now.getUTCFullYear() - dob.getUTCFullYear();
  const beforeBirthday =
    now.getUTCMonth() < dob.getUTCMonth() ||
    (now.getUTCMonth() === dob.getUTCMonth() &&
      now.getUTCDate() < dob.getUTCDate());
  if (beforeBirthday) age -= 1;
  return age > 0 ? String(age) : "—";
}

// Outcome of the tracked team, derived purely from the wire's score fields
// plus homeOrAway. A level score is decided by the shootout when its score is
// known and not level. Returns null when the side cannot be determined so the
// caller can omit the verdict instead of guessing.
export function matchOutcome(
  scoreHome: number,
  scoreAway: number,
  homeOrAway: string | null,
  penaltyHome: number | null = null,
  penaltyAway: number | null = null,
): "WIN" | "DRAW" | "LOSS" | null {
  if (homeOrAway !== "home" && homeOrAway !== "away") return null;
  const isHome = homeOrAway === "home";
  const our = isHome ? scoreHome : scoreAway;
  const opp = isHome ? scoreAway : scoreHome;
  if (our !== opp) return our > opp ? "WIN" : "LOSS";

  if (
    penaltyHome !== null &&
    penaltyAway !== null &&
    penaltyHome !== penaltyAway
  ) {
    const ourPen = isHome ? penaltyHome : penaltyAway;
    const oppPen = isHome ? penaltyAway : penaltyHome;
    return ourPen > oppPen ? "WIN" : "LOSS";
  }
  return "DRAW";
}

// Shootout score as "home – away"; null when the match had no shootout.
export function formatShootout(
  penaltyHome: number | null | undefined,
  penaltyAway: number | null | undefined,
): string | null {
  if (penaltyHome == null || penaltyAway == null) return null;
  return `${penaltyHome} – ${penaltyAway}`;
}

// Score line from the player's team perspective (scoreFor – scoreAgainst),
// with the shootout score appended when the match was decided on penalties.
export function formatAppearanceResult(
  result: "W" | "D" | "L",
  scoreFor: number | null,
  scoreAgainst: number | null,
  penaltyFor: number | null = null,
  penaltyAgainst: number | null = null,
): string {
  if (scoreFor === null || scoreAgainst === null) return result;
  const score = `${scoreFor}–${scoreAgainst}`;
  if (penaltyFor !== null && penaltyAgainst !== null) {
    return `${score} (${penaltyFor}–${penaltyAgainst} pens)`;
  }
  return score;
}
