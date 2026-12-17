using FootballApi.Repositories.Common;
using FootballApi.Repositories.Lineup;
using FootballApi.Repositories.Match;
using FootballApi.Repositories.MatchEvent;
using FootballApi.Services.Player;
using FootballSystem.Shared.Infrastructure;
using FootballSystem.Shared.Models.Clean;

public class LineupRepository : ILineupRepository
{
    private readonly Supabase.Client _client;
    private readonly IMatchEventRepository _matchEventRepository;
    private readonly IMatchRepository _matchRepository;

    public LineupRepository(
        SupabaseClientFactory factory,
        IMatchEventRepository matchEventRepository,
        IMatchRepository matchRepository)
    {
        _client = factory.CreateAnonClient();
        _matchEventRepository = matchEventRepository;
        _matchRepository = matchRepository;
    }

    public async Task<LineupClean?> GetLineupByMatchIdAsync(long matchId, CancellationToken ct = default)
    {
        var result = await _client.From<LineupClean>()
            .Where(x => x.MatchId == matchId)
            .Get(ct);
        return result.Models.FirstOrDefault();
    }

    public async Task<FormationClean?> GetFormationByIdAsync(long formationId, CancellationToken ct = default)
    {
        var result = await _client.From<FormationClean>()
            .Where(x => x.Id == formationId)
            .Get(ct);
        return result.Models.FirstOrDefault();
    }

    public async Task<List<LineupPlayerClean>> GetLineupPlayersAsync(long lineupId, CancellationToken ct = default)
    {
        var result = await _client.From<LineupPlayerClean>()
            .Where(x => x.LineupId == lineupId)
            .Get(ct);
        return result.Models;
    }

    public async Task<List<PlayerClean>> GetPlayersByIdsAsync(List<long> playerIds, CancellationToken ct = default)
    {
        var result = await _client.From<PlayerClean>()
            .Filter("player_id", Supabase.Postgrest.Constants.Operator.In, playerIds)
            .Get(ct);
        return result.Models;
    }



    public async Task<List<LineupClean>> GetByIdsAsync(List<long> lineupIds, CancellationToken ct = default)
    {
        if (lineupIds.Count == 0) return [];
        var result = await _client.From<LineupClean>()
            .Filter("id", Supabase.Postgrest.Constants.Operator.In, lineupIds)
            .Get(ct);
        return result.Models;
    }

    // ---------------------------------------------------------------
    // Đóng gói việc "đi theo FK": lineup_players -> lineups -> matches.
    // Service gọi 1 method duy nhất, không cần biết cấu trúc join bên trong.
    // ---------------------------------------------------------------
    public async Task<(List<PlayerAppearanceRecord> Items, int TotalCount)> GetPlayerAppearancesAsync(
        long playerId, int page, int pageSize, CancellationToken ct = default)
    {
        var offset = (page - 1) * pageSize;

        // Đếm và lấy trang trên CÙNG view => sort theo match_date đúng trên toàn bộ dữ liệu, không chỉ trong 1 trang.
        var totalCount = await _client.From<PlayerAppearanceViewClean>()
            .Where(x => x.PlayerId == playerId)
            .Count(Supabase.Postgrest.Constants.CountType.Exact, ct);

        if (totalCount == 0 || offset >= totalCount)
            return (new List<PlayerAppearanceRecord>(), totalCount);

        var page_ = await _client.From<PlayerAppearanceViewClean>()
            .Where(x => x.PlayerId == playerId)
            // Thứ tự xác định: ngày trận, rồi match_id, rồi id dòng làm tie-break => paging không trùng/sót.
            .Order(x => x.MatchDate, Supabase.Postgrest.Constants.Ordering.Descending)
            .Order(x => x.MatchId, Supabase.Postgrest.Constants.Ordering.Descending)
            .Order(x => x.LineupPlayerId, Supabase.Postgrest.Constants.Ordering.Descending)
            .Range(offset, offset + pageSize - 1)
            .Get(ct);

        var rows = page_.Models;
        if (rows.Count == 0)
            return (new List<PlayerAppearanceRecord>(), totalCount);

        var matchIds = rows.Select(r => r.MatchId).Distinct().ToList();

        var events = await GetEventsChunkedAsync(matchIds, ct);
        var matches = await GetMatchesChunkedAsync(matchIds, ct);
        var items = PlayerAppearanceMapper.ToRecords(rows, events, matches, playerId);

        return (items, totalCount);
    }

    // ---------------------------------------------------------------
    // Stats bundle: toàn bộ appearance rows của cầu thủ trong khoảng ngày
    // (không phân trang), kèm matches (W/D/L + shootout) và events (cards).
    // FK joins nằm ở repository layer theo convention.
    // ---------------------------------------------------------------
    public async Task<PlayerStatsData> GetPlayerStatsDataAsync(
        long playerId, DateTime? fromDate, DateTime? toDate, CancellationToken ct = default)
    {
        var query = _client.From<PlayerAppearanceViewClean>()
            .Where(x => x.PlayerId == playerId);

        if (fromDate is not null)
            query = query.Filter("match_date", Supabase.Postgrest.Constants.Operator.GreaterThanOrEqual,
                fromDate.Value.ToString("yyyy-MM-dd"));
        if (toDate is not null)
            query = query.Filter("match_date", Supabase.Postgrest.Constants.Operator.LessThan,
                toDate.Value.ToString("yyyy-MM-dd"));

        // Không .Count() trước .Get(); thứ tự xác định để kết quả ổn định.
        var rows = (await query
            .Order(x => x.MatchDate, Supabase.Postgrest.Constants.Ordering.Descending)
            .Order(x => x.MatchId, Supabase.Postgrest.Constants.Ordering.Descending)
            .Order(x => x.LineupPlayerId, Supabase.Postgrest.Constants.Ordering.Descending)
            .Get(ct)).Models;

        var matchIds = rows.Select(r => r.MatchId).Distinct().ToList();

        var events = await GetEventsChunkedAsync(matchIds, ct);
        var matches = await GetMatchesChunkedAsync(matchIds, ct);
        var items = PlayerAppearanceMapper.ToRecords(rows, events, matches, playerId);

        return new PlayerStatsData(items, matches, events);
    }

    /// <summary>Events cho nhiều trận, fetch theo chunk 50 id để URL không quá dài.</summary>
    private async Task<List<MatchEventClean>> GetEventsChunkedAsync(List<long> matchIds, CancellationToken ct)
    {
        var events = new List<MatchEventClean>();
        foreach (var chunk in IdChunks.Split(matchIds))
            events.AddRange(await _matchEventRepository.GetEventsByMatchIdsAsync(chunk, ct));
        return events;
    }

    /// <summary>Matches cho nhiều trận, fetch theo chunk 50 id để URL không quá dài.</summary>
    private async Task<List<MatchClean>> GetMatchesChunkedAsync(List<long> matchIds, CancellationToken ct)
    {
        var matches = new List<MatchClean>();
        foreach (var chunk in IdChunks.Split(matchIds))
            matches.AddRange(await _matchRepository.GetByMatchIdsAsync(chunk, ct));
        return matches;
    }

}