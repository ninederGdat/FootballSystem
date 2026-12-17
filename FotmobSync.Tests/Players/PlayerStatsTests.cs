using FootballApi.Common.Exceptions;
using FootballApi.Configuration;
using FootballApi.DTOs.Common;
using FootballApi.DTOs.Players;
using FootballApi.DTOs.Transfers;
using FootballApi.Repositories.Lineup;
using FootballApi.Repositories.Player;
using FootballApi.Repositories.Position;
using FootballApi.Repositories.PositionRole;
using FootballApi.Repositories.Team;
using FootballApi.Repositories.Transfer;
using FootballApi.Services.Match;
using FootballApi.Services.Player;
using FootballApi.Services.Season;
using FootballApi.Services.Transfer;
using FootballApi.Repositories.Common;
using FootballSystem.Shared.Models.Clean;
using FootballSystem.Shared.Players;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using Xunit;

namespace FotmobSync.Tests.Players;

public class PlayerStatsTests
{
    private const long PlayerId = 5001;

    // ---------------------------------------------------------------
    // Aggregation
    // ---------------------------------------------------------------

    [Fact]
    public async Task GetPlayerStatsAsync_MixedRows_AggregatesAllFields()
    {
        // Rows: 3 appearances (2 starter + 1 sub). Matches: W (home 2-1),
        // D (away 1-1), L (home 0-3). Events: 2 goals, 1 own goal (excluded),
        // 1 assist, 2 yellow, 1 red for the player; opponent noise events.
        var rows = new List<PlayerAppearanceViewClean>
        {
            Row(matchId: 101, isStarter: true, minuteIn: 0, minuteOut: 90),
            Row(matchId: 102, isStarter: true, minuteIn: 0, minuteOut: null),
            Row(matchId: 103, isStarter: false, minuteIn: 60, minuteOut: 90),
        };
        var matches = new List<MatchClean>
        {
            Match(matchId: 101, homeOrAway: "home", scoreHome: 2, scoreAway: 1),
            Match(matchId: 102, homeOrAway: "away", scoreHome: 1, scoreAway: 1),
            Match(matchId: 103, homeOrAway: "home", scoreHome: 0, scoreAway: 3),
        };
        var events = new List<MatchEventClean>
        {
            GoalEvent(101, PlayerId),
            GoalEvent(102, PlayerId),
            OwnGoalEvent(103, PlayerId),
            AssistEvent(102, PlayerId),
            CardEvent(103, "yellow", PlayerId),
            CardEvent(101, "yellow", PlayerId),
            CardEvent(102, "red", PlayerId),
            GoalEvent(103, 9999),
            CardEvent(101, "yellow", 9999),
        };

        var records = PlayerAppearanceMapper.ToRecords(rows, events, matches, PlayerId);
        var stats = await CreateService(
                new FakePlayerRepository(existing: true),
                new FakeLineupRepository(new PlayerStatsData(records, matches, events)))
            .GetPlayerStatsAsync(PlayerId, season: null, default);

        Assert.Equal(PlayerId, stats.PlayerId);
        Assert.Null(stats.Season);
        Assert.Equal(3, stats.Apps);
        Assert.Equal(2, stats.Starts);
        Assert.Equal(2, stats.Goals);      // own_goal excluded
        Assert.Equal(1, stats.Assists);
        Assert.Equal(210, stats.Minutes);  // 90 + 90 (estimated) + 30
        Assert.Equal(2, stats.YellowCards);
        Assert.Equal(1, stats.RedCards);
    }

    [Fact]
    public async Task GetPlayerStatsAsync_GoalsAssistParity_ListSumsEqualStatsTotals()
    {
        var rows = new List<PlayerAppearanceViewClean>
        {
            Row(matchId: 201, isStarter: true, minuteIn: 0, minuteOut: 90),
            Row(matchId: 202, isStarter: false, minuteIn: 55, minuteOut: null),
        };
        var matches = new List<MatchClean>
        {
            Match(matchId: 201, homeOrAway: "home", scoreHome: 3, scoreAway: 0),
            Match(matchId: 202, homeOrAway: "away", scoreHome: 2, scoreAway: 2),
        };
        var events = new List<MatchEventClean>
        {
            GoalEvent(201, PlayerId),
            GoalEvent(201, PlayerId),
            GoalEvent(201, PlayerId),
            OwnGoalEvent(202, PlayerId),
            AssistEvent(201, PlayerId),
            AssistEvent(202, PlayerId),
        };

        // The appearances list path builds its records with the same shared mapper;
        // summing its per-match values must equal the stats totals AND the direct event counts.
        var listRecords = PlayerAppearanceMapper.ToRecords(rows, events, matches, PlayerId);
        var directGoals = events.Count(e => e.EventType == "goal" && e.PlayerId == PlayerId);
        var directAssists = events.Count(e => e.AssistPlayerId == PlayerId);

        var stats = await CreateService(
                new FakePlayerRepository(existing: true),
                new FakeLineupRepository(new PlayerStatsData(listRecords, matches, events)))
            .GetPlayerStatsAsync(PlayerId, season: null, default);

        Assert.Equal(directGoals, listRecords.Sum(r => r.Goals));
        Assert.Equal(directAssists, listRecords.Sum(r => r.Assists));
        Assert.Equal(directGoals, stats.Goals);
        Assert.Equal(directAssists, stats.Assists);
    }

    [Fact]
    public async Task GetPlayerStatsAsync_ResultsAndCards_CountedFromOwnerPerspective()
    {
        var rows = new List<PlayerAppearanceViewClean>
        {
            Row(matchId: 301, isStarter: true, minuteIn: 0, minuteOut: 90),   // W (owner home 2-1)
            Row(matchId: 302, isStarter: true, minuteIn: 0, minuteOut: 90),   // D (owner away 1-1)
            Row(matchId: 303, isStarter: true, minuteIn: 0, minuteOut: 90),   // L (owner home 0-3)
            Row(matchId: 304, isStarter: false, minuteIn: 80, minuteOut: null), // ONGOING -> not counted
            Row(matchId: 305, isStarter: false, minuteIn: 70, minuteOut: null), // missing match row -> not counted
        };
        var matches = new List<MatchClean>
        {
            Match(matchId: 301, homeOrAway: "home", scoreHome: 2, scoreAway: 1),
            Match(matchId: 302, homeOrAway: "away", scoreHome: 1, scoreAway: 1),
            Match(matchId: 303, homeOrAway: "home", scoreHome: 0, scoreAway: 3),
            Match(matchId: 304, homeOrAway: "home", scoreHome: 1, scoreAway: 1, status: "ONGOING"),
        };
        var events = new List<MatchEventClean>
        {
            CardEvent(301, "yellow", PlayerId),
            CardEvent(301, "yellow", PlayerId),
            CardEvent(302, "yellow_red", PlayerId),
            CardEvent(303, "red", PlayerId),
        };

        var records = PlayerAppearanceMapper.ToRecords(rows, events, matches, PlayerId);
        var stats = await CreateService(
                new FakePlayerRepository(existing: true),
                new FakeLineupRepository(new PlayerStatsData(records, matches, events)))
            .GetPlayerStatsAsync(PlayerId, season: null, default);

        Assert.Equal(5, stats.Apps);
        Assert.Equal(1, stats.Wins);
        Assert.Equal(1, stats.Draws);
        Assert.Equal(1, stats.Losses);
        Assert.Equal(2, stats.YellowCards);
        Assert.Equal(2, stats.RedCards); // red + yellow_red
        Assert.True(stats.Wins + stats.Draws + stats.Losses < stats.Apps);
    }

    [Fact]
    public async Task GetPlayerStatsAsync_ResultParity_CountingRowsEqualsStatsTotals()
    {
        // Rows: W (home 2-1), D (away 1-1), shootout W (home 7-6, 6-5),
        // ongoing (not counted), missing match row (not counted).
        var rows = new List<PlayerAppearanceViewClean>
        {
            Row(matchId: 401, isStarter: true, minuteIn: 0, minuteOut: 90),
            Row(matchId: 402, isStarter: true, minuteIn: 0, minuteOut: 90),
            Row(matchId: 403, isStarter: true, minuteIn: 0, minuteOut: 90),
            Row(matchId: 404, isStarter: false, minuteIn: 75, minuteOut: null),
            Row(matchId: 405, isStarter: false, minuteIn: 60, minuteOut: 80),
        };
        var matches = new List<MatchClean>
        {
            Match(matchId: 401, homeOrAway: "home", scoreHome: 2, scoreAway: 1),
            Match(matchId: 402, homeOrAway: "away", scoreHome: 1, scoreAway: 1),
            Match(matchId: 403, homeOrAway: "home", scoreHome: 7, scoreAway: 6, penaltyHome: 6, penaltyAway: 5),
            Match(matchId: 404, homeOrAway: "home", scoreHome: 1, scoreAway: 1, status: "ONGOING"),
        };
        var events = new List<MatchEventClean>();

        var records = PlayerAppearanceMapper.ToRecords(rows, events, matches, PlayerId);
        var stats = await CreateService(
                new FakePlayerRepository(existing: true),
                new FakeLineupRepository(new PlayerStatsData(records, matches, events)))
            .GetPlayerStatsAsync(PlayerId, season: null, default);

        Assert.Equal(5, stats.Apps);
        Assert.Equal(records.Count(r => r.Result == "W"), stats.Wins);
        Assert.Equal(records.Count(r => r.Result == "D"), stats.Draws);
        Assert.Equal(records.Count(r => r.Result == "L"), stats.Losses);
        Assert.Equal(stats.Apps - (stats.Wins + stats.Draws + stats.Losses),
            records.Count(r => r.Result == null));
        Assert.Equal(2, stats.Wins);
        Assert.Equal(1, stats.Draws);
        Assert.Equal(0, stats.Losses);
    }

    // ---------------------------------------------------------------
    // Season handling
    // ---------------------------------------------------------------

    [Fact]
    public async Task GetPlayerStatsAsync_NoSeason_PassesNoRangeAndReturnsNullSeason()
    {
        var repository = new FakeLineupRepository(EmptyData());
        await CreateService(new FakePlayerRepository(existing: true), repository)
            .GetPlayerStatsAsync(PlayerId, season: null, default);

        Assert.Null(repository.RecordedFrom);
        Assert.Null(repository.RecordedTo);
    }

    [Theory]
    [InlineData("all")]
    [InlineData("ALL")]
    [InlineData(" All ")]
    public async Task GetPlayerStatsAsync_AllKeyword_PassesNoRangeAndReturnsNullSeason(string season)
    {
        var repository = new FakeLineupRepository(EmptyData());
        await CreateService(new FakePlayerRepository(existing: true), repository)
            .GetPlayerStatsAsync(PlayerId, season, default);

        Assert.Null(repository.RecordedFrom);
        Assert.Null(repository.RecordedTo);
    }

    [Fact]
    public async Task GetPlayerStatsAsync_KnownSeason_ConstrainsRangeAndReturnsCode()
    {
        var repository = new FakeLineupRepository(EmptyData());
        var stats = await CreateService(new FakePlayerRepository(existing: true), repository)
            .GetPlayerStatsAsync(PlayerId, "2026-27", default);

        Assert.Equal(new DateTime(2026, 7, 1), repository.RecordedFrom);
        Assert.Equal(new DateTime(2027, 6, 30), repository.RecordedTo);
        Assert.Equal("2026-27", stats.Season);
    }

    [Fact]
    public async Task GetPlayerStatsAsync_UnknownSeason_ThrowsBadRequest()
    {
        var service = CreateService(
            new FakePlayerRepository(existing: true),
            new FakeLineupRepository(EmptyData()));

        await Assert.ThrowsAsync<BadRequestException>(
            () => service.GetPlayerStatsAsync(PlayerId, "1999-00", default));
    }

    [Fact]
    public async Task GetPlayerStatsAsync_UnknownPlayer_ThrowsNotFound()
    {
        var service = CreateService(
            new FakePlayerRepository(existing: false),
            new FakeLineupRepository(EmptyData()));

        await Assert.ThrowsAsync<PlayerNotFoundException>(
            () => service.GetPlayerStatsAsync(PlayerId, season: null, default));
    }

    // ---------------------------------------------------------------
    // IdChunks
    // ---------------------------------------------------------------

    [Fact]
    public void Split_ExactMultiple_ProducesFullChunks()
    {
        var ids = Enumerable.Range(1, 100).Select(i => (long)i).ToList();

        var chunks = IdChunks.Split(ids).ToList();

        Assert.Equal(2, chunks.Count);
        Assert.All(chunks, c => Assert.Equal(50, c.Count));
        Assert.Equal(1, chunks[0][0]);
        Assert.Equal(100, chunks[1][49]);
    }

    [Fact]
    public void Split_PartialLastChunk_KeepsRemainderAndOrder()
    {
        var ids = Enumerable.Range(1, 53).Select(i => (long)i).ToList();

        var chunks = IdChunks.Split(ids).ToList();

        Assert.Equal(2, chunks.Count);
        Assert.Equal(50, chunks[0].Count);
        Assert.Equal(3, chunks[1].Count);
        Assert.Equal(51, chunks[1][0]);
        Assert.Equal(53, chunks[1][2]);
    }

    [Fact]
    public void Split_EmptyList_YieldsNoChunks()
    {
        Assert.Empty(IdChunks.Split([]));
    }

    // ---------------------------------------------------------------
    // Helpers and fakes
    // ---------------------------------------------------------------

    private static PlayerStatsData EmptyData() =>
        new([], [], []);

    private static PlayerAppearanceViewClean Row(
        long matchId, bool isStarter, int? minuteIn, int? minuteOut) => new()
    {
        LineupPlayerId = matchId * 10,
        PlayerId = PlayerId,
        LineupId = matchId,
        MatchId = matchId,
        MatchDate = new DateTime(2026, 11, 8, 15, 0, 0, DateTimeKind.Utc),
        OpponentName = "Liverpool",
        CompetitionName = "Premier League",
        PlayedForTeamId = 8455,
        IsStarter = isStarter,
        PositionCode = "CM",
        MinuteIn = minuteIn,
        MinuteOut = minuteOut
    };

    private static MatchClean Match(
        long matchId, string homeOrAway, int? scoreHome, int? scoreAway,
        int? penaltyHome = null, int? penaltyAway = null, string status = "FINISHED") => new()
    {
        MatchId = matchId,
        TeamId = 8455,
        OpponentName = "Liverpool",
        MatchDate = new DateTime(2026, 11, 8, 15, 0, 0, DateTimeKind.Utc),
        HomeOrAway = homeOrAway,
        ScoreHome = scoreHome,
        ScoreAway = scoreAway,
        PenaltyHome = penaltyHome,
        PenaltyAway = penaltyAway,
        Status = status
    };

    private static MatchEventClean GoalEvent(long matchId, long player) => new()
    {
        Id = matchId * 100 + player % 97,
        MatchId = matchId,
        FotmobEventId = matchId * 1000 + player % 997,
        EventType = "goal",
        EventOrder = 1,
        Minute = 10,
        PlayerId = player,
        RawPayload = "{}",
        CreatedAt = DateTime.UtcNow,
        LastUpdated = DateTime.UtcNow
    };

    private static MatchEventClean OwnGoalEvent(long matchId, long player) => new()
    {
        Id = matchId * 100 + 1,
        MatchId = matchId,
        FotmobEventId = matchId * 1000 + 1,
        EventType = "own_goal",
        EventOrder = 2,
        Minute = 20,
        PlayerId = player,
        RawPayload = "{}",
        CreatedAt = DateTime.UtcNow,
        LastUpdated = DateTime.UtcNow
    };

    private static MatchEventClean AssistEvent(long matchId, long assistPlayer) => new()
    {
        Id = matchId * 100 + 2,
        MatchId = matchId,
        FotmobEventId = matchId * 1000 + 2,
        EventType = "goal",
        EventOrder = 3,
        Minute = 30,
        PlayerId = 8888,
        AssistPlayerId = assistPlayer,
        RawPayload = "{}",
        CreatedAt = DateTime.UtcNow,
        LastUpdated = DateTime.UtcNow
    };

    private static MatchEventClean CardEvent(long matchId, string eventType, long player) => new()
    {
        Id = matchId * 100 + 3,
        MatchId = matchId,
        FotmobEventId = matchId * 1000 + 3,
        EventType = eventType,
        EventOrder = 4,
        Minute = 40,
        PlayerId = player,
        RawPayload = "{}",
        CreatedAt = DateTime.UtcNow,
        LastUpdated = DateTime.UtcNow
    };

    private static PlayerService CreateService(
        FakePlayerRepository playerRepository, FakeLineupRepository lineupRepository) =>
        new(
            playerRepository,
            new StubTeamRepository(),
            new StubPositionRepository(),
            new StubPositionRoleRepository(),
            lineupRepository,
            new StubTransferService(),
            new StubTransferRepository(),
            new SeasonService(Microsoft.Extensions.Options.Options.Create(new SeasonOptions
            {
                Seasons =
                [
                    new SeasonDefinition("2026-27", "2026/27", new DateTime(2026, 7, 1), new DateTime(2027, 6, 30)),
                    new SeasonDefinition("2025-26", "2025/26", new DateTime(2025, 7, 1), new DateTime(2026, 6, 30))
                ]
            })),
            NullLogger<PlayerService>.Instance);

    private sealed class FakePlayerRepository(bool existing) : IPlayerRepository
    {
        public Task<PlayerClean?> GetByIdAsync(long playerId, CancellationToken ct) =>
            Task.FromResult<PlayerClean?>(existing
                ? new PlayerClean { PlayerId = playerId, TeamId = 8455, CurrentTeamId = 8455, Name = "Stats Player", TransferStatus = "current", IsStub = false }
                : null);

        public Task<List<PlayerClean>> GetByIdsAsync(IEnumerable<long> playerIds, CancellationToken ct) =>
            Task.FromResult(new List<PlayerClean>());

        public Task<(List<PlayerClean> Items, int TotalCount)> SearchAsync(
            string? search, long teamId, string? positionCode, string? nationality,
            string? status, PlayerRelation? relation, int page, int pageSize, CancellationToken ct) =>
            Task.FromResult((new List<PlayerClean>(), 0));
    }

    private sealed class FakeLineupRepository(PlayerStatsData data) : ILineupRepository
    {
        public DateTime? RecordedFrom { get; private set; }
        public DateTime? RecordedTo { get; private set; }

        public Task<LineupClean?> GetLineupByMatchIdAsync(long matchId, CancellationToken ct = default) =>
            throw new NotSupportedException();

        public Task<FormationClean?> GetFormationByIdAsync(long formationId, CancellationToken ct = default) =>
            throw new NotSupportedException();

        public Task<List<LineupPlayerClean>> GetLineupPlayersAsync(long lineupId, CancellationToken ct = default) =>
            throw new NotSupportedException();

        public Task<List<PlayerClean>> GetPlayersByIdsAsync(List<long> playerIds, CancellationToken ct = default) =>
            throw new NotSupportedException();

        public Task<(List<PlayerAppearanceRecord> Items, int TotalCount)> GetPlayerAppearancesAsync(
            long playerId, int page, int pageSize, CancellationToken ct = default) =>
            throw new NotSupportedException();

        public Task<PlayerStatsData> GetPlayerStatsDataAsync(
            long playerId, DateTime? fromDate, DateTime? toDate, CancellationToken ct = default)
        {
            RecordedFrom = fromDate;
            RecordedTo = toDate;
            return Task.FromResult(data);
        }

        public Task<List<LineupClean>> GetByIdsAsync(List<long> lineupIds, CancellationToken ct = default) =>
            throw new NotSupportedException();
    }

    private sealed class StubTeamRepository : ITeamRepository
    {
        public Task<TeamClean?> GetByIdAsync(long teamId, CancellationToken ct) =>
            Task.FromResult<TeamClean?>(null);

        public Task<List<TeamClean>> GetByIdsAsync(List<long> teamIds, CancellationToken ct = default) =>
            Task.FromResult(new List<TeamClean>());

        public Task<List<TeamClean>> GetAllAsync(CancellationToken ct = default) =>
            Task.FromResult(new List<TeamClean>());
    }

    private sealed class StubPositionRepository : IPositionRepository
    {
        public Task<List<PositionClean>> GetAllAsync(CancellationToken ct = default) =>
            Task.FromResult(new List<PositionClean>());

        public Task<List<PositionClean>> GetByCodesAsync(List<string> positionCodes, CancellationToken ct = default) =>
            Task.FromResult(new List<PositionClean>());
    }

    private sealed class StubPositionRoleRepository : IPositionRoleRepository
    {
        public Task<List<PositionRoleClean>> GetAllAsync(CancellationToken ct = default) =>
            Task.FromResult(new List<PositionRoleClean>());

        public Task<List<PositionRoleClean>> GetByIdsAsync(List<int> roleIds, CancellationToken ct = default) =>
            Task.FromResult(new List<PositionRoleClean>());
    }

    private sealed class StubTransferService : ITransferService
    {
        public Task<List<TransferClean>> GetTransfersByPlayerIdAsync(long playerId, CancellationToken ct) =>
            throw new NotSupportedException();

        public Task<PlayerTransferStatusResponse> GetPlayerTransferStatusAsync(
            long playerId, long teamId, CancellationToken ct) =>
            throw new NotSupportedException();

        public Task<(PagedResponse<TransferResponse> Items, int TotalCount)> SearchTransfersAsync(
            TransferQuery query, CancellationToken ct) =>
            throw new NotSupportedException();

        public Task<TransferStatisticsResponse> GetTransferStatisticsAsync(
            TransferStatisticsQuery query, CancellationToken ct) =>
            throw new NotSupportedException();
    }

    private sealed class StubTransferRepository : ITransferRepository
    {
        public Task<List<TransferClean>> GetTransfersByPlayerIdAsync(long playerId, CancellationToken ct = default) =>
            Task.FromResult(new List<TransferClean>());

        public Task<IReadOnlyList<TransferClean>> GetTransfersByDateRangeAsync(
            long teamId, DateTime from, DateTime toExclusive, bool? onLoan, CancellationToken ct = default) =>
            Task.FromResult<IReadOnlyList<TransferClean>>([]);

        public Task<(IReadOnlyList<TransferClean> Items, int TotalCount)> SearchAsync(
            string playerName, long? playerId, long? fromClubId, long? toClubId, long? teamId,
            string? direction, IReadOnlyCollection<long>? internalClubIds, bool? onLoan,
            bool? contractExtension, string transferType, DateTime? dateFrom, DateTime? dateTo,
            int page, int pageSize, CancellationToken ct) =>
            throw new NotSupportedException();

        public Task<Dictionary<long, TransferClean>> GetLatestByPlayerIdsAsync(
            IEnumerable<long> playerIds, CancellationToken ct = default) =>
            Task.FromResult(new Dictionary<long, TransferClean>());
    }
}
