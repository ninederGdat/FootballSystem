import type { PlayerAppearanceDTO } from "../../types/player";
import {
  formatAppearanceMinutes,
  formatAppearanceResult,
  formatMatchDate,
} from "../../lib/format";
import { RESULT_DOTS, RESULT_TONES } from "../../lib/resultTones";
import { EmptyState } from "../common/States";
import { ClubCell } from "./ClubCell";

// "vs X" at home, "at X" away, no prefix when home/away is unknown.
function opponentLabel(opponentName: string | null, homeOrAway: string | null) {
  const name = opponentName ?? "—";
  if (homeOrAway === "home") return `vs ${name}`;
  if (homeOrAway === "away") return `at ${name}`;
  return name;
}

export function AppearanceList({
  appearances,
}: {
  appearances: PlayerAppearanceDTO[];
}) {
  if (appearances.length === 0) {
    return (
      <EmptyState
        title="No appearances"
        description="No match appearances recorded for this player yet."
      />
    );
  }

  return (
    <div className="w-full overflow-x-auto rounded-lg">
      <table className="w-full text-left border-collapse">
        <thead className="bg-surface-container-highest text-outline font-label-caps text-label-caps uppercase tracking-wider h-9">
          <tr>
            <th className="px-4 text-left font-bold">Date</th>
            <th className="px-4 text-left font-bold">Competition</th>
            <th className="px-4 text-left font-bold">Club</th>
            <th className="px-4 text-left font-bold">Opponent</th>
            <th className="px-4 text-center font-bold">Result</th>
            <th className="px-4 text-left font-bold">Playing Time</th>
            <th className="px-4 text-right font-bold">Goals</th>
            <th className="px-4 text-right font-bold">Assists</th>
          </tr>
        </thead>
        <tbody className="text-body-sm font-body-sm">
          {appearances.map((a, i) => {
            return (
              <tr
                key={a.matchId}
                className={`group relative h-10 transition-colors hover:bg-surface-container ${
                  i % 2 === 1 ? "bg-surface-container-high/40" : ""
                }`}
              >
                <td className="px-4 font-data-mono text-data-mono text-on-surface-variant whitespace-nowrap">
                  <div className="absolute left-0 top-0 bottom-0 w-1 bg-primary opacity-0 group-hover:opacity-100 transition-opacity" />
                  {formatMatchDate(a.matchDate)}
                </td>
                <td className="px-4 whitespace-nowrap text-on-surface font-medium">
                  {a.competitionName ?? "—"}
                </td>
                <td className="px-4 whitespace-nowrap">
                  <ClubCell team={a.playedForTeam} />
                </td>
                <td className="px-4 whitespace-nowrap text-on-surface font-medium">
                  {opponentLabel(a.opponentName, a.homeOrAway)}
                </td>
                <td className="px-4 text-center whitespace-nowrap">
                  {a.result !== null ? (
                    <span
                      className={`inline-flex h-6 items-center gap-1.5 rounded border px-2 font-data-mono text-[12px] font-semibold ${
                        RESULT_TONES[a.result]
                      }`}
                    >
                      <span
                        className={`w-1.5 h-1.5 rounded-full ${
                          RESULT_DOTS[a.result]
                        }`}
                      />
                      {formatAppearanceResult(
                        a.result,
                        a.scoreFor,
                        a.scoreAgainst,
                        a.penaltyFor,
                        a.penaltyAgainst,
                      )}
                    </span>
                  ) : (
                    <span className="font-data-mono text-[12px] text-on-surface-variant">
                      —
                    </span>
                  )}
                </td>
                <td className="px-4 whitespace-nowrap font-data-mono text-data-mono text-on-surface-variant">
                  {a.isStarter ? (
                    <span className="text-primary font-medium">STARTER</span>
                  ) : (
                    <span className="text-secondary">SUB</span>
                  )}
                  {a.roleShort ? ` · ${a.roleShort}` : ""}
                  {" · "}
                  <span
                    title={
                      a.minuteOutEstimated ? "Estimated full time" : undefined
                    }
                  >
                    {formatAppearanceMinutes(
                      a.minuteIn,
                      a.minuteOut,
                      a.minuteOutEstimated,
                    )}
                  </span>
                  <span className="text-on-surface font-semibold">
                    {" "}
                    ({a.minutesPlayed}')
                  </span>
                </td>
                <td
                  className={`px-4 text-right font-data-mono text-data-mono tabular-nums whitespace-nowrap ${
                    a.goals > 0
                      ? "text-primary font-bold"
                      : "text-on-surface-variant"
                  }`}
                >
                  {a.goals > 0 ? a.goals : "—"}
                </td>
                <td
                  className={`px-4 text-right font-data-mono text-data-mono tabular-nums whitespace-nowrap ${
                    a.assists > 0
                      ? "text-primary font-bold"
                      : "text-on-surface-variant"
                  }`}
                >
                  {a.assists > 0 ? a.assists : "—"}
                </td>
              </tr>
            );
          })}
        </tbody>
      </table>
    </div>
  );
}
