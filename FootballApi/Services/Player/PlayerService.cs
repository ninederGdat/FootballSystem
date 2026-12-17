using FootballApi.Common;
using FootballApi.DTOs.Common;
using FootballApi.DTOs.Players;
using FootballApi.Repositories.Player;
using FootballApi.Repositories.Position;
using FootballApi.Repositories.PositionRole;
using FootballApi.Repositories.Team;
using FootballApi.Repositories.Transfer;
using FootballApi.Services.Match;
using FootballApi.Services.Season;
using FootballApi.Services.Transfer;
using FootballSystem.Shared.Models.Clean;
using FootballSystem.Shared.Players;

namespace FootballApi.Services.Player
{
    /// <summary>
    /// Business exception used when a player does not exist.
    /// The controller translates this exception into HTTP 404.
    /// </summary>
    public class PlayerNotFoundException : Exception
    {
        public PlayerNotFoundException(long playerId) : base($"Player {playerId} not found.") { }
    }

    public class PlayerService : IPlayerService
    {
        private readonly IPlayerRepository _playerRepository;
        private readonly ITeamRepository _teamRepository;
        private readonly IPositionRepository _positionRepository;
        private readonly IPositionRoleRepository _positionRoleRepository;
        private readonly ILineupRepository _lineupRepository;
        private readonly ITransferService _transferService;
        private readonly ITransferRepository _transferRepository;
        private readonly ISeasonService _seasonService;
        private readonly ILogger<PlayerService> _logger;

        public PlayerService(
            IPlayerRepository playerRepository,
            ITeamRepository teamRepository,
            IPositionRepository positionRepository,
            IPositionRoleRepository positionRoleRepository,
            ILineupRepository lineupRepository,
            ITransferService transferService,
            ITransferRepository transferRepository,
            ISeasonService seasonService,
            ILogger<PlayerService> logger)
        {
            _playerRepository = playerRepository;
            _teamRepository = teamRepository;
            _positionRepository = positionRepository;
            _positionRoleRepository = positionRoleRepository;
            _lineupRepository = lineupRepository;
            _transferService = transferService;
            _transferRepository = transferRepository;
            _seasonService = seasonService;
            _logger = logger;
        }

        // ---------------------------------------------------------------
        // GET /api/players/{playerId}
        // ---------------------------------------------------------------

        public async Task<PlayerProfileResponse> GetPlayerProfileAsync(int playerId, CancellationToken ct)
        {
            long id = playerId;
            var player = await _playerRepository.GetByIdAsync(id, ct);
            if (player is null)
            {
                _logger.LogWarning("Player {PlayerId} not found.", id);
                throw new PlayerNotFoundException(id);
            }

            var teamIds = new List<long> { player.TeamId, player.CurrentTeamId }.Distinct().ToList();
            var teamsTask = _teamRepository.GetByIdsAsync(teamIds, ct);

            // Skip database access if the player has no preferred position.
            var positionTask = player.PreferredPositionCode is not null
                ? _positionRepository.GetByCodesAsync(new List<string> { player.PreferredPositionCode }, ct)
                : Task.FromResult(new List<PositionClean>());

            var transfersTask = _transferRepository.GetLatestByPlayerIdsAsync(new[] { id }, ct);

            // Fire both independent database queries in parallel.
            // This reduces total latency compared to awaiting them sequentially.
            await Task.WhenAll(teamsTask, positionTask, transfersTask);

            var teamsById = teamsTask.Result.ToDictionary(t => t.TeamId);
            var position = positionTask.Result.FirstOrDefault();
            transfersTask.Result.TryGetValue(id, out var latestTransfer);

            return MapToProfileDto(player, teamsById, position, latestTransfer);
        }

        /// <summary>
        /// Converts domain models into the API response DTO.
        /// No business logic should be added here.
        /// </summary>
        private static PlayerProfileResponse MapToProfileDto(PlayerClean player, IReadOnlyDictionary<long, TeamClean> teamsById,
                                                            PositionClean? position, TransferClean? latestTransfer)
        {
            var isOnLoan = PlayerRelationResolver.IsOnLoan(
       player.TeamId, player.CurrentTeamId, player.TransferStatus);

            var currentTeam = ResolveTeam(player.CurrentTeamId, teamsById, latestTransfer);
            var parentTeam = isOnLoan ? ResolveTeam(player.TeamId, teamsById, null) : null;
            var loanEnd = isOnLoan ? GetLoanEnd(latestTransfer) : null;


            return new PlayerProfileResponse
            {
                PlayerId = player.PlayerId,
                Name = player.Name,
                ShirtNumber = player.ShirtNumber,
                DateOfBirth = player.DateOfBirth,
                Nationality = player.Nationality,
                Status = new PlayerStatusResponse
                {
                    Status = player.Status,
                    InjuryDescription = player.InjuryDescription
                },

                CurrentTeam = currentTeam,
                CurrentTeamCode = TeamCode.For(player.CurrentTeamId, currentTeam?.TeamName),
                ParentTeam = parentTeam,
                LoanEndDate = loanEnd,
                PreferredPosition = position is null ? null : new PlayerPositionResponse
                {
                    PositionCode = position.PositionCode,
                    PositionName = position.PositionName
                },
                Contract = new PlayerContractResponse
                {
                    ContractUntil = player.ContractUntil,
                    MarketValue = player.MarketValue
                },
                TransferStatus = new PlayerTransferStatusResponse
                {
                    Status = player.TransferStatus,
                    CurrentTeam = currentTeam?.TeamName ?? string.Empty,
                    PeriodEnd = loanEnd
                }
            };
        }

        // ---------------------------------------------------------------
        // GET /api/players/{playerId}/appearances
        // ---------------------------------------------------------------
        // RoleId, MinuteIn, MinuteOut, plus a TotalCount for paging.
        public async Task<PagedResponse<PlayerAppearanceResponse>> GetPlayerAppearancesAsync(
        long playerId, int page, int pageSize, CancellationToken ct)
        {
            var raw = await _lineupRepository.GetPlayerAppearancesAsync(playerId, page, pageSize, ct);

            if (raw.Items.Count == 0)
            {
                return CreatePagedResponse(Array.Empty<PlayerAppearanceResponse>(), page, pageSize, raw.TotalCount);
            }

            // Collect unique position codes so each position is loaded only once.
            var positionCodes = raw.Items.Select(i => i.PositionCode)
                                         .Where(c => c is not null).Select(c => c!).Distinct().ToList();

            var roleIds = raw.Items.Select(i => i.RoleId)
                                   .Where(r => r.HasValue).Select(r => r!.Value).Distinct().ToList();

            var positionsTask = positionCodes.Count > 0
                ? _positionRepository.GetByCodesAsync(positionCodes, ct)
                : Task.FromResult(new List<PositionClean>());

            var rolesTask = roleIds.Count > 0
                ? _positionRoleRepository.GetByIdsAsync(roleIds, ct)
                : Task.FromResult(new List<PositionRoleClean>());

            var playedForTeamIds = raw.Items
                .Where(i => i.PlayedForTeamId.HasValue)
                .Select(i => i.PlayedForTeamId!.Value)
                .Distinct()
                .ToList();

            var teamsTask = playedForTeamIds.Count > 0
                            ? _teamRepository.GetByIdsAsync(playedForTeamIds, ct)
                            : Task.FromResult(new List<TeamClean>());

            await Task.WhenAll(positionsTask, rolesTask, teamsTask);

            // Convert lookup data into dictionaries for O(1) access during mapping.
            var positionsByCode = positionsTask.Result.ToDictionary(p => p.PositionCode, p => p);
            var rolesById = rolesTask.Result.ToDictionary(r => r.Id, r => r);
            var teamsById = teamsTask.Result.ToDictionary(t => t.TeamId, t => t);

            var appearances = raw.Items.Select(item =>
            {
                var position = item.PositionCode is not null
                    ? positionsByCode.GetValueOrDefault(item.PositionCode)
                    : null;

                return new PlayerAppearanceResponse
                {
                    MatchId = item.MatchId,
                    MatchDate = item.MatchDate,
                    OpponentName = item.OpponentName,
                    CompetitionName = item.CompetitionName,
                    IsStarter = item.IsStarter,
                    PlayedForTeam = item.PlayedForTeamId.HasValue && teamsById.TryGetValue(item.PlayedForTeamId.Value, out var playedFor)
                                                                                ? ToTeamDto(playedFor)
                                                                                : null,
                    PositionPlayed = new PlayerPositionResponse
                    {
                        PositionCode = position?.PositionCode
                            ?? item.PositionCode
                            ?? string.Empty,
                        PositionName = position?.PositionName
                            ?? string.Empty
                    },

                    RoleId = item.RoleId,
                    RoleName = item.RoleId.HasValue ? rolesById.GetValueOrDefault(item.RoleId.Value)?.RoleName : null,
                    RoleShort = item.RoleId.HasValue ? rolesById.GetValueOrDefault(item.RoleId.Value)?.RoleShort : null,
                    MinuteIn = item.MinuteIn,
                    MinuteOut = item.MinuteOut,
                    MinutesPlayed = item.MinutesPlayed,
                    MinuteOutEstimated = item.MinuteOutEstimated,
                    Goals = item.Goals,
                    Assists = item.Assists,
                    HomeOrAway = item.HomeOrAway,
                    Result = item.Result,
                    ScoreFor = item.ScoreFor,
                    ScoreAgainst = item.ScoreAgainst,
                    PenaltyFor = item.PenaltyFor,
                    PenaltyAgainst = item.PenaltyAgainst
                };
            }).ToList();

            return CreatePagedResponse(appearances, page, pageSize, raw.TotalCount);
        }

        // ---------------------------------------------------------------
        // GET /api/players/{playerId}/stats?season=
        // ---------------------------------------------------------------
        // Aggregates from the repository bundle; no per-match N+1 queries.
        // W/D/L uses the match owner perspective (matches.team_id) which equals
        // played_for_team_id for every player_appearances_v row.
        public async Task<PlayerStatsResponse> GetPlayerStatsAsync(
            long playerId, string? season, CancellationToken ct)
        {
            var player = await _playerRepository.GetByIdAsync(playerId, ct);
            if (player is null)
            {
                _logger.LogWarning("Player {PlayerId} not found.", playerId);
                throw new PlayerNotFoundException(playerId);
            }

            DateTime? fromDate = null;
            DateTime? toDate = null;
            string? seasonCode = null;
            var requestedSeason = season?.Trim();
            if (!string.IsNullOrEmpty(requestedSeason) &&
                !string.Equals(requestedSeason, "all", StringComparison.OrdinalIgnoreCase))
            {
                // Unknown code -> BadRequestException -> HTTP 400 (SeasonResolver).
                var definition = _seasonService.Resolve(requestedSeason);
                var range = SeasonDateRange.Constrain(definition);
                fromDate = range.FromDate;
                toDate = range.ToDateExclusive;
                seasonCode = definition.Code;
            }

            var data = await _lineupRepository.GetPlayerStatsDataAsync(playerId, fromDate, toDate, ct);

            var matchesById = data.Matches
                .GroupBy(m => m.MatchId)
                .ToDictionary(g => g.Key, g => g.First());

            var stats = new PlayerStatsResponse
            {
                PlayerId = playerId,
                Season = seasonCode,
                Apps = data.Items.Count,
                Minutes = data.Items.Sum(i => i.MinutesPlayed),
                Goals = data.Items.Sum(i => i.Goals),
                Assists = data.Items.Sum(i => i.Assists)
            };

            foreach (var item in data.Items)
            {
                if (item.IsStarter)
                    stats.Starts++;

                // Missing match row or unfinished/scoreless match -> not counted
                // (Wins + Draws + Losses may be less than Apps by design).
                var result = matchesById.TryGetValue(item.MatchId, out var match)
                    ? MatchResultResolver.Resolve(match)
                    : null;
                switch (result)
                {
                    case MatchResultKind.Win: stats.Wins++; break;
                    case MatchResultKind.Draw: stats.Draws++; break;
                    case MatchResultKind.Loss: stats.Losses++; break;
                }
            }

            foreach (var e in data.Events)
            {
                if (e.PlayerId != playerId)
                    continue;
                switch (e.EventType)
                {
                    case "yellow":
                        stats.YellowCards++;
                        break;
                    case "red":
                    case "yellow_red":
                        stats.RedCards++;
                        break;
                }
            }

            return stats;
        }

        // ---------------------------------------------------------------
        // GET /api/players?search=&teamId=&positionCode=&nationality=&page=&pageSize=
        // ---------------------------------------------------------------
        // Search returns only player data.
        // Team names are resolved separately.
        public async Task<PagedResponse<PlayerSummaryResponse>> SearchPlayersAsync(
           PlayerSearchQuery query, CancellationToken ct)

        {
            var (players, totalCount) = await _playerRepository.SearchAsync(
                query.Search,
                query.TeamId,
                query.PositionCode,
                query.Nationality,
                query.Status,
                query.TransferStatus,
                query.Page,
                query.PageSize,
                ct);

            if (players.Count == 0)
            {
                return CreatePagedResponse(Array.Empty<PlayerSummaryResponse>(), query.Page, query.PageSize, totalCount);
            }

            var teamIds = players
                        .SelectMany(p => new[] { p.TeamId, p.CurrentTeamId })
                        .Distinct()
                        .ToList();
            var positionCodes = players
                .Select(p => p.PreferredPositionCode)
                .Where(c => c is not null)
                .Select(c => c!)
                .Distinct()
                .ToList();

            var teamsTask = _teamRepository.GetByIdsAsync(teamIds, ct);

            var positionsTask = positionCodes.Count > 0
                ? _positionRepository.GetByCodesAsync(positionCodes, ct)
                : Task.FromResult(new List<PositionClean>());

            var transfersTask = _transferRepository.GetLatestByPlayerIdsAsync(
                                                    players.Select(p => p.PlayerId), ct);

            await Task.WhenAll(teamsTask, positionsTask, transfersTask);

            var latestByPlayer = transfersTask.Result;

            var teamsById = teamsTask.Result.ToDictionary(t => t.TeamId, t => t);
            var positionsByCode = positionsTask.Result.ToDictionary(p => p.PositionCode, p => p);

            var items = players.Select(player =>
                {
                    teamsById.TryGetValue(player.TeamId, out var parentTeam);
                    teamsById.TryGetValue(player.CurrentTeamId, out var currentTeam);
                    latestByPlayer.TryGetValue(player.PlayerId, out var latest);

                    PositionClean? position = player.PreferredPositionCode is not null
                        ? positionsByCode.GetValueOrDefault(player.PreferredPositionCode)
                        : null;


                    // CLB hiện tại: ưu tiên bảng teams, nếu không có (CLB không theo dõi) thì lấy tên từ transfer
                    PlayerTeamResponse? currentTeamDto =
                        currentTeam is not null ? ToTeamDto(currentTeam)
                        : latest is not null && latest.ToClubId == player.CurrentTeamId
                            ? new PlayerTeamResponse
                            {
                                TeamId = latest.ToClubId,
                                TeamName = latest.ToClubName,
                                LogoUrl = null
                            }
                            : null;

                    // Quan hệ so với CLB đang xem (query.TeamId), không phải player.TeamId
                    var resolved = PlayerRelationResolver.Resolve(
                        query.TeamId,
                        player.TeamId,
                        player.CurrentTeamId,
                        player.TransferStatus);

                    if (resolved is null)
                        _logger.LogWarning(
                            "Player {PlayerId} resolved to no relation for team {TeamId}.",
                            player.PlayerId, query.TeamId);

                    var relation = resolved ?? PlayerRelation.Current;
                    var isLoan = relation is PlayerRelation.LoanedIn or PlayerRelation.LoanedOut;

                    return new PlayerSummaryResponse
                    {
                        PlayerId = player.PlayerId,
                        Name = player.Name,
                        CurrentTeam = currentTeamDto,
                        ParentTeam = isLoan && parentTeam is not null ? ToTeamDto(parentTeam) : null,
                        Relation = relation,
                        LoanEndDate = isLoan ? GetLoanEnd(latest) : null,
                        PositionCode = player.PreferredPositionCode,
                        PositionName = position?.PositionName,
                        Nationality = player.Nationality,
                        ShirtNumber = player.ShirtNumber,
                        Age = CalculateAge(player.DateOfBirth),
                        Status = player.Status,
                        MarketValue = player.MarketValue is not null ? Math.Round(player.MarketValue.Value, 2) : null,
                        ContractUntil = player.ContractUntil,
                        TransferStatus = player.TransferStatus
                    };
                }).ToList();

            return CreatePagedResponse(items, query.Page, query.PageSize, totalCount);
        }



        private static PagedResponse<T> CreatePagedResponse<T>(
            IReadOnlyList<T> data, int page, int pageSize, int totalItems) => new()
            {
                Data = data,
                Pagination = new PaginationMetadata
                {
                    Page = page,
                    PageSize = pageSize,
                    TotalItems = totalItems,
                    TotalPages = (int)Math.Ceiling((double)totalItems / pageSize)
                }
            };

        /// <summary>
        /// Computes age in whole years from a birth date, as of today (UTC).
        /// Returns null if the birth date is unknown.
        /// </summary>
        private static int? CalculateAge(DateOnly? dateOfBirth)
        {
            if (dateOfBirth is null) return null;

            var today = DateOnly.FromDateTime(DateTime.UtcNow);
            var age = today.Year - dateOfBirth.Value.Year;

            // Subtract one year if the birthday hasn't happened yet this year.
            if (dateOfBirth.Value > today.AddYears(-age))
                age--;

            return age;
        }

        private static PlayerTeamResponse ToTeamDto(TeamClean team) => new()
        {
            TeamId = team.TeamId,
            TeamName = team.Name,
            LogoUrl = team.LogoUrl
        };

        private static DateOnly? GetLoanEnd(TransferClean? latest) =>
            latest is { OnLoan: true, PeriodEnd: { } end }
                ? DateOnly.FromDateTime(end)
                : null;

        // CLB theo dõi lấy từ bảng teams; CLB không theo dõi lấy tên từ transfer mới nhất
        private static PlayerTeamResponse? ResolveTeam(
            long teamId,
            IReadOnlyDictionary<long, TeamClean> teamsById,
            TransferClean? latest)
        {
            if (teamsById.TryGetValue(teamId, out var team))
                return new PlayerTeamResponse { TeamId = team.TeamId, TeamName = team.Name, LogoUrl = team.LogoUrl };

            if (latest is not null && latest.ToClubId == teamId)
                return new PlayerTeamResponse { TeamId = latest.ToClubId, TeamName = latest.ToClubName, LogoUrl = null };

            return null;
        }
    }



}