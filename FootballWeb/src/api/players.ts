import { apiGet } from "./client";
import type {
  PlayerAppearanceDTO,
  PlayerProfileDTO,
  PlayerSearchQuery,
  PlayerStatsDTO,
  PlayerSummaryDTO,
} from "../types/player";
import type { PagedResponse } from "../types/transfer";

export function getPlayer(playerId: number, signal?: AbortSignal) {
  return apiGet<PlayerProfileDTO>(`/api/players/${playerId}`, undefined, {
    signal,
  });
}

export function getPlayerAppearances(
  playerId: number,
  page: number,
  pageSize: number,
  signal?: AbortSignal,
) {
  return apiGet<PagedResponse<PlayerAppearanceDTO>>(
    `/api/players/${playerId}/appearances`,
    { page, pageSize },
    { signal },
  );
}

// GET /api/players/{playerId}/stats — PlayerStatsResponse (season null = all time).
// "all" (the dropdown sentinel) means all time: omit the param entirely.
export function getPlayerStats(
  playerId: number,
  season?: string,
  signal?: AbortSignal,
) {
  return apiGet<PlayerStatsDTO>(
    `/api/players/${playerId}/stats`,
    { season: season && season !== "all" ? season : undefined },
    { signal },
  );
}

export function searchPlayers(query: PlayerSearchQuery, signal?: AbortSignal) {
  return apiGet<PagedResponse<PlayerSummaryDTO>>(
    "/api/players",
    {
      search: query.search,
      teamId: query.teamId,
      positionCode: query.positionCode,
      nationality: query.nationality,
      status: query.status,
      transferStatus: query.transferStatus,
      page: query.page ?? 1,
      pageSize: query.pageSize ?? 8,
    },
    { signal },
  );
}
