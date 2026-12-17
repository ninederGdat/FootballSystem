import { useQuery } from "@tanstack/react-query";
import {
  getPlayer,
  getPlayerAppearances,
  getPlayerStats,
  searchPlayers,
} from "../../api/players";
import { ApiError } from "../../api/client";
import type { PlayerSearchQuery } from "../../types/player";

export function usePlayer(playerId: number) {
  return useQuery({
    queryKey: ["player", playerId],
    queryFn: ({ signal }) => getPlayer(playerId, signal),
    enabled: Number.isFinite(playerId),
  });
}

export function usePlayerAppearances(
  playerId: number,
  page: number,
  pageSize = 20,
) {
  return useQuery({
    queryKey: ["player", playerId, "appearances", page, pageSize],
    queryFn: ({ signal }) =>
      getPlayerAppearances(playerId, page, pageSize, signal),
    enabled: Number.isFinite(playerId),
    placeholderData: (previous) => previous, // keep old page while fetching next
  });
}

// Season is the raw select value; "all" (default) means all time and is
// resolved by getPlayerStats (param omitted). placeholderData keeps the
// previous season's cards visible until the new season arrives.
export function usePlayerStats(playerId: number, season: string) {
  return useQuery({
    queryKey: ["player", playerId, "stats", season ?? "all"],
    queryFn: ({ signal }) => getPlayerStats(playerId, season ?? "all", signal),
    enabled: Number.isFinite(playerId),
    placeholderData: (previous) => previous,
    retry: (failureCount, error) => {
      // 4xx will not fix itself: do not retry (matches the repo 429 rule).
      if (error instanceof ApiError && error.status >= 400 && error.status < 500) {
        return false;
      }
      return failureCount < 1; // mirror the global retry: 1 (src/main.tsx)
    },
  });
}

export function usePlayerSearch(query: PlayerSearchQuery) {
  return useQuery({
    queryKey: ["players", "search", query],
    queryFn: ({ signal }) => searchPlayers(query, signal),
    placeholderData: (previous) => previous,
  });
}
