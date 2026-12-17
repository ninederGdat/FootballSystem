// Shared result tone classes for W/D/L pills (DashboardPage and the player
// appearances table must use the SAME classes). Moved verbatim from
// DashboardPage.tsx where it lived as a local const.

// Result tones per the approved pill colors: W green, D amber, L rose.
export type ResultCode = "W" | "D" | "L";

export const RESULT_TONES: Record<ResultCode, string> = {
  W: "border-emerald-500/20 bg-emerald-500/10 text-emerald-400",
  D: "border-amber-500/20 bg-amber-500/10 text-amber-400",
  L: "border-rose-500/20 bg-rose-500/10 text-rose-400",
};

// Dot colour classes matching each tone's hue (appearance result pill legend).
export const RESULT_DOTS: Record<ResultCode, string> = {
  W: "bg-emerald-400",
  D: "bg-amber-400",
  L: "bg-rose-400",
};
