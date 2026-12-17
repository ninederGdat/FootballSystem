import type { ReactNode } from "react";
import type { PlayerStatsDTO } from "../../types/player";

const CARD_CLASS = "bg-surface-container-low rounded-xl p-4 shadow-sm";
const LABEL_CLASS =
  "font-label-caps text-label-caps text-outline uppercase tracking-wider";
const VALUE_CLASS =
  "font-data-mono text-headline-md text-on-surface font-semibold";
const GRID_CLASS = "grid grid-cols-2 sm:grid-cols-3 lg:grid-cols-6 gap-4";

// Result number tones per the approved pill colors (RESULT_TONES in
// DashboardPage.tsx): W emerald, D amber, L rose.
const WIN_TONE = "text-emerald-400";
const DRAW_TONE = "text-amber-400";
const LOSS_TONE = "text-rose-400";

function StatCard({
  label,
  value,
  title,
  children,
}: {
  label: string;
  value: string;
  title?: string;
  children?: ReactNode;
}) {
  return (
    <div className={CARD_CLASS} title={title}>
      <span className={`${LABEL_CLASS} block`}>{label}</span>
      <span className={`${VALUE_CLASS} mt-1 block truncate`}>{value}</span>
      {children}
    </div>
  );
}

function SkeletonCard() {
  return (
    <div
      className={`${CARD_CLASS.replace(
        "bg-surface-container-low",
        "bg-surface-container-highest",
      )} animate-pulse h-24`}
      aria-hidden="true"
    />
  );
}

export function StatsCardRow({
  stats,
  isLoading,
  isError,
}: {
  stats?: PlayerStatsDTO;
  isLoading: boolean;
  isError: boolean;
}) {
  if (isError) {
    return (
      <div className={`${CARD_CLASS} flex min-h-24 items-center`}>
        <p className="font-body-sm text-body-sm text-error">
          Couldn't load player stats.
        </p>
      </div>
    );
  }

  // Also covers "not loading, not error, but no data yet" (e.g. the query is
  // disabled for an invalid player id): skeletons instead of empty/NaN values.
  if (isLoading || !stats) {
    return (
      <div className={GRID_CLASS}>
        {[0, 1, 2, 3, 4, 5].map((i) => (
          <SkeletonCard key={i} />
        ))}
      </div>
    );
  }

  const resultCount = stats.wins + stats.draws + stats.losses;

  return (
    <div className={GRID_CLASS}>
      <StatCard label="Apps" value={String(stats.apps)}>
        <span className="font-data-mono text-[12px] mt-1 block text-on-surface-variant">
          {resultCount === 0
            ? "—"
            : [
                <span key="w" className={WIN_TONE}>
                  {stats.wins}
                </span>,
                "W · ",
                <span key="d" className={DRAW_TONE}>
                  {stats.draws}
                </span>,
                "D · ",
                <span key="l" className={LOSS_TONE}>
                  {stats.losses}
                </span>,
                "L",
              ]}
        </span>
      </StatCard>
      <StatCard label="Starts" value={String(stats.starts)} />
      <StatCard
        label="Minutes"
        value={stats.minutes.toLocaleString()}
        title="Estimated: players with no exit minute are counted to full time (90, or 120 after a shootout)."
      />
      <StatCard label="Goals" value={String(stats.goals)} />
      <StatCard label="Assists" value={String(stats.assists)} />
      <StatCard label="Cards" value={`${stats.yellowCards} · ${stats.redCards}`}>
        <span className="font-data-mono text-[12px] mt-1 flex items-center gap-1 text-on-surface-variant">
          <span className="w-1.5 h-1.5 rounded-full bg-amber-400 inline-block" />
          Yellow ·
          <span className="w-1.5 h-1.5 rounded-full bg-error inline-block" />
          Red
        </span>
      </StatCard>
    </div>
  );
}
