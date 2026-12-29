using Fin.Application.DTOs;
using Fin.Application.Interfaces;
using Fin.Application.Interfaces.Repositories;
using Fin.Application.Interfaces.Services;
using Fin.Application.Notificacoes;
using Fin.Domain.Enums;
using Fin.Domain.Models;
using Fin.Domain.Services;
using Microsoft.Extensions.Logging;

namespace Fin.Application.Services;

public class GoalService : BaseService, IGoalService
{
    private static readonly DateTime AllSettledEndUtc = new(9999, 12, 31, 0, 0, 0, DateTimeKind.Utc);

    private readonly IFinancialGoalRepository _goalRepository;
    private readonly IWalletRepository _walletRepository;
    private readonly IReportQueryRepository _reportQueryRepository;
    private readonly IUnitOfWork _unitOfWork;

    public GoalService(
        IFinancialGoalRepository goalRepository,
        IWalletRepository walletRepository,
        IReportQueryRepository reportQueryRepository,
        IUnitOfWork unitOfWork,
        INotificador notificador,
        ILogger<GoalService>? logger = null)
        : base(notificador, logger)
    {
        _goalRepository = goalRepository;
        _walletRepository = walletRepository;
        _reportQueryRepository = reportQueryRepository;
        _unitOfWork = unitOfWork;
    }

    public async Task<FinancialGoalsSummaryResponse?> ListGoalsAsync(
        string userId,
        GoalStatus? status = null,
        GoalLinkType? linkType = null,
        CancellationToken ct = default)
    {
        var goals = await ExecuteAsync(() => _goalRepository.GetByUserIdAsync(userId, status, linkType, ct))
            ?? Array.Empty<FinancialGoal>();

        var walletBalances = await LoadWalletBalancesIfNeededAsync(userId, goals, ct);
        var nowUtc = DateTime.UtcNow;

        var items = goals
            .Select(g => MapGoalResponse(g, ResolveEffectiveAmount(g, walletBalances), nowUtc, includeContributions: false))
            .ToList();

        var activeAndCompleted = items.Where(i => i.Status != GoalStatus.Archived).ToList();
        var totalTarget = RoundMoney(activeAndCompleted.Sum(i => i.TargetAmount));
        var totalCurrent = RoundMoney(activeAndCompleted.Sum(i => Math.Min(i.CurrentAmount, i.TargetAmount)));
        var overallProgress = totalTarget > 0m
            ? RoundMoney(Math.Min(100m, (totalCurrent / totalTarget) * 100m))
            : 0m;

        return new FinancialGoalsSummaryResponse
        {
            TotalGoals = items.Count,
            ActiveCount = items.Count(i => i.Status == GoalStatus.Active && i.PaceStatus != GoalPaceStatus.Completed),
            CompletedCount = items.Count(i => i.Status == GoalStatus.Completed || i.PaceStatus == GoalPaceStatus.Completed),
            OverdueCount = items.Count(i => i.PaceStatus == GoalPaceStatus.Overdue),
            TotalTargetAmount = totalTarget,
            TotalCurrentAmount = RoundMoney(activeAndCompleted.Sum(i => i.CurrentAmount)),
            OverallProgressPercent = overallProgress,
            Items = items
        };
    }

    public async Task<FinancialGoalResponse?> GetByIdAsync(string userId, string goalId, CancellationToken ct = default)
    {
        var goal = await ExecuteAsync(() =>
            _goalRepository.GetByIdAsync(goalId, userId, asNoTracking: true, includeContributions: true, includeDetails: true, ct: ct));

        if (goal is null)
            return RetornaErroProcessamento<FinancialGoalResponse>("Meta financeira não encontrada.");

        var walletBalances = await LoadWalletBalancesIfNeededAsync(userId, new[] { goal }, ct);
        return MapGoalResponse(goal, ResolveEffectiveAmount(goal, walletBalances), DateTime.UtcNow, includeContributions: true);
    }

    public async Task<IReadOnlyList<FinancialGoalResponse>> ResolveAsync(string userId, string query, CancellationToken ct = default)
    {
        var normalized = TextNormalizer.Normalize(query ?? string.Empty);
        if (string.IsNullOrWhiteSpace(normalized))
            return Array.Empty<FinancialGoalResponse>();

        var goals = await ExecuteAsync(() => _goalRepository.SearchByNameOrNicknameAsync(userId, normalized, ct))
            ?? Array.Empty<FinancialGoal>();

        var walletBalances = await LoadWalletBalancesIfNeededAsync(userId, goals, ct);
        var nowUtc = DateTime.UtcNow;

        return goals
            .Select(g => MapGoalResponse(g, ResolveEffectiveAmount(g, walletBalances), nowUtc, includeContributions: false))
            .ToList();
    }

    public async Task<FinancialGoalResponse?> CreateAsync(
        string userId,
        CreateFinancialGoalRequest request,
        CancellationToken ct = default)
    {
        if (request is null)
            return RetornaErroProcessamento<FinancialGoalResponse>("Dados da meta financeira são obrigatórios.");

        var nowUtc = DateTime.UtcNow;
        var startDate = NormalizeUtc(request.StartDate ?? nowUtc);
        DateTime? targetDate = request.TargetDate.HasValue ? NormalizeUtc(request.TargetDate.Value) : null;

        if (!ValidateCommonFields(request.Name, request.Nickname, request.Description, request.TargetAmount, startDate, targetDate))
            return null;

        if (request.LinkType == GoalLinkType.Manual && request.InitialAmount < 0m)
            return RetornaErroProcessamento<FinancialGoalResponse>("O saldo inicial da meta não pode ser negativo.");

        var linkValidation = await ValidateAndResolveLinksAsync(userId, request.LinkType, request.WalletId, request.WalletReserveId, ct);
        if (!linkValidation.IsValid)
            return null;

        var initialAmount = request.LinkType == GoalLinkType.Manual ? RoundMoney(request.InitialAmount) : 0m;

        var goal = new FinancialGoal
        {
            UserId = userId,
            Description = string.IsNullOrWhiteSpace(request.Description) ? null : request.Description.Trim(),
            TargetAmount = RoundMoney(request.TargetAmount),
            CurrentAmount = initialAmount,
            StartDate = startDate,
            TargetDate = targetDate,
            LinkType = request.LinkType,
            WalletId = linkValidation.WalletId,
            WalletReserveId = linkValidation.WalletReserveId,
            CorId = string.IsNullOrWhiteSpace(request.CorId) ? null : request.CorId.Trim(),
            IconId = string.IsNullOrWhiteSpace(request.IconId) ? null : request.IconId.Trim(),
            Status = GoalStatus.Active,
            CreatedAt = nowUtc,
            UpdatedAt = nowUtc
        };
        goal.UpdateNames(request.Name, request.Nickname);

        if (goal.LinkType == GoalLinkType.Manual)
            goal.SyncCompletionStatus();

        var saved = await ExecuteAsync(() =>
            _unitOfWork.ExecuteInTransactionAsync(async () =>
            {
                var added = await _goalRepository.AddAsync(goal, ct);
                if (!added)
                    return false;

                if (goal.LinkType == GoalLinkType.Manual && initialAmount > 0m)
                {
                    await _goalRepository.AddContributionAsync(new GoalContribution
                    {
                        GoalId = goal.Id,
                        UserId = userId,
                        Type = GoalContributionType.Deposit,
                        Amount = initialAmount,
                        Date = startDate,
                        Notes = "Saldo inicial",
                        CreatedAt = nowUtc
                    }, ct);
                }

                return true;
            }, ct));

        if (!saved || _notificador.TemNotificacao())
            return null;

        return await GetByIdAsync(userId, goal.Id, ct);
    }

    public async Task<FinancialGoalResponse?> UpdateAsync(
        string userId,
        string goalId,
        UpdateFinancialGoalRequest request,
        CancellationToken ct = default)
    {
        if (request is null)
            return RetornaErroProcessamento<FinancialGoalResponse>("Dados da meta financeira são obrigatórios.");

        var goal = await ExecuteAsync(() =>
            _goalRepository.GetByIdAsync(goalId, userId, asNoTracking: false, includeContributions: false, includeDetails: false, ct));

        if (goal is null)
            return RetornaErroProcessamento<FinancialGoalResponse>("Meta financeira não encontrada.");

        var startDate = request.StartDate.HasValue ? NormalizeUtc(request.StartDate.Value) : goal.StartDate;
        DateTime? targetDate = request.TargetDate.HasValue ? NormalizeUtc(request.TargetDate.Value) : null;

        if (!ValidateCommonFields(request.Name, request.Nickname, request.Description, request.TargetAmount, startDate, targetDate))
            return null;

        var linkValidation = await ValidateAndResolveLinksAsync(userId, request.LinkType, request.WalletId, request.WalletReserveId, ct);
        if (!linkValidation.IsValid)
            return null;

        goal.UpdateNames(request.Name, request.Nickname);
        goal.Description = string.IsNullOrWhiteSpace(request.Description) ? null : request.Description.Trim();
        goal.TargetAmount = RoundMoney(request.TargetAmount);
        goal.StartDate = startDate;
        goal.TargetDate = targetDate;
        goal.LinkType = request.LinkType;
        goal.WalletId = linkValidation.WalletId;
        goal.WalletReserveId = linkValidation.WalletReserveId;
        goal.CorId = string.IsNullOrWhiteSpace(request.CorId) ? null : request.CorId.Trim();
        goal.IconId = string.IsNullOrWhiteSpace(request.IconId) ? null : request.IconId.Trim();

        if (request.Status.HasValue)
            goal.Status = request.Status.Value;

        if (goal.LinkType == GoalLinkType.Manual)
            goal.SyncCompletionStatus();

        goal.UpdatedAt = DateTime.UtcNow;

        var updated = await ExecuteAsync(() => _goalRepository.UpdateAsync(goal, ct));
        if (!updated || _notificador.TemNotificacao())
            return null;

        return await GetByIdAsync(userId, goal.Id, ct);
    }

    public async Task<bool> DeleteAsync(string userId, string goalId, CancellationToken ct = default)
    {
        var goal = await ExecuteAsync(() =>
            _goalRepository.GetByIdAsync(goalId, userId, asNoTracking: false, includeContributions: false, includeDetails: false, ct));

        if (goal is null)
            return RetornaErroProcessamento<bool>("Meta financeira não encontrada.");

        return await ExecuteAsync(() => _goalRepository.DeleteAsync(goal, ct));
    }

    public Task<FinancialGoalResponse?> AddContributionAsync(
        string userId,
        string goalId,
        GoalContributionRequest request,
        CancellationToken ct = default)
        => ApplyManualMovementAsync(userId, goalId, request, GoalContributionType.Deposit, ct);

    public Task<FinancialGoalResponse?> WithdrawContributionAsync(
        string userId,
        string goalId,
        GoalContributionRequest request,
        CancellationToken ct = default)
        => ApplyManualMovementAsync(userId, goalId, request, GoalContributionType.Withdrawal, ct);

    public async Task<FinancialGoalResponse?> DeleteContributionAsync(
        string userId,
        string goalId,
        string contributionId,
        CancellationToken ct = default)
    {
        var goal = await ExecuteAsync(() =>
            _goalRepository.GetByIdAsync(goalId, userId, asNoTracking: false, includeContributions: false, includeDetails: false, ct));

        if (goal is null)
            return RetornaErroProcessamento<FinancialGoalResponse>("Meta financeira não encontrada.");

        if (goal.LinkType != GoalLinkType.Manual)
            return RetornaErroProcessamento<FinancialGoalResponse>("A exclusão de aportes só é permitida em metas manuais.");

        if (goal.Status == GoalStatus.Archived)
            return RetornaErroProcessamento<FinancialGoalResponse>("Não é possível alterar contribuições de uma meta arquivada.");

        var contribution = await ExecuteAsync(() =>
            _goalRepository.GetContributionByIdAsync(contributionId, goalId, userId, asNoTracking: false, ct));

        if (contribution is null)
            return RetornaErroProcessamento<FinancialGoalResponse>("Contribuição não encontrada para esta meta.");

        if (!goal.TryRevertContribution(contribution.Amount, contribution.Type))
            return RetornaErroProcessamento<FinancialGoalResponse>("Não é possível excluir este aporte pois deixaria o saldo da meta negativo.");

        var success = await ExecuteAsync(() =>
            _unitOfWork.ExecuteInTransactionAsync(async () =>
            {
                await _goalRepository.DeleteContributionAsync(contribution, ct);
                await _goalRepository.UpdateAsync(goal, ct);
                return true;
            }, ct));

        if (!success || _notificador.TemNotificacao())
            return null;

        return await GetByIdAsync(userId, goalId, ct);
    }

    private async Task<FinancialGoalResponse?> ApplyManualMovementAsync(
        string userId,
        string goalId,
        GoalContributionRequest request,
        GoalContributionType movementType,
        CancellationToken ct)
    {
        if (request is null)
            return RetornaErroProcessamento<FinancialGoalResponse>("Dados da movimentação são obrigatórios.");

        if (request.Amount <= 0m)
            return RetornaErroProcessamento<FinancialGoalResponse>("O valor da movimentação deve ser maior que zero.");

        if (!string.IsNullOrWhiteSpace(request.Notes) && request.Notes.Trim().Length > GoalContribution.MaxNotesLength)
            return RetornaErroProcessamento<FinancialGoalResponse>($"As observações devem ter no máximo {GoalContribution.MaxNotesLength} caracteres.");

        var goal = await ExecuteAsync(() =>
            _goalRepository.GetByIdAsync(goalId, userId, asNoTracking: false, includeContributions: false, includeDetails: false, ct));

        if (goal is null)
            return RetornaErroProcessamento<FinancialGoalResponse>("Meta financeira não encontrada.");

        if (goal.LinkType != GoalLinkType.Manual)
            return RetornaErroProcessamento<FinancialGoalResponse>("Aportes e resgates manuais só são permitidos em metas sem vínculo automático.");

        if (goal.Status == GoalStatus.Archived)
            return RetornaErroProcessamento<FinancialGoalResponse>("Não é possível movimentar uma meta arquivada.");

        var amount = RoundMoney(request.Amount);
        if (movementType == GoalContributionType.Withdrawal && amount > goal.CurrentAmount)
            return RetornaErroProcessamento<FinancialGoalResponse>("O valor do resgate não pode exceder o saldo atual da meta.");

        var nowUtc = DateTime.UtcNow;
        var movementDate = NormalizeUtc(request.Date ?? nowUtc);

        var success = await ExecuteAsync(() =>
            _unitOfWork.ExecuteInTransactionAsync(async () =>
            {
                goal.ApplyContribution(amount, movementType);

                var contribution = new GoalContribution
                {
                    GoalId = goal.Id,
                    UserId = userId,
                    Type = movementType,
                    Amount = amount,
                    Date = movementDate,
                    Notes = string.IsNullOrWhiteSpace(request.Notes) ? null : request.Notes.Trim(),
                    CreatedAt = nowUtc
                };

                await _goalRepository.AddContributionAsync(contribution, ct);
                await _goalRepository.UpdateAsync(goal, ct);
                return true;
            }, ct));

        if (!success || _notificador.TemNotificacao())
            return null;

        return await GetByIdAsync(userId, goalId, ct);
    }

    private bool ValidateCommonFields(
        string name,
        string? nickname,
        string? description,
        decimal targetAmount,
        DateTime startDate,
        DateTime? targetDate)
    {
        if (string.IsNullOrWhiteSpace(name) || name.Trim().Length < 2 || name.Trim().Length > FinancialGoal.MaxNameLength)
        {
            RetornaErroProcessamento<FinancialGoalResponse>($"O nome da meta deve ter entre 2 e {FinancialGoal.MaxNameLength} caracteres.");
            return false;
        }

        if (!string.IsNullOrWhiteSpace(nickname) && nickname.Trim().Length > FinancialGoal.MaxNicknameLength)
        {
            RetornaErroProcessamento<FinancialGoalResponse>($"O apelido da meta deve ter no máximo {FinancialGoal.MaxNicknameLength} caracteres.");
            return false;
        }

        if (!string.IsNullOrWhiteSpace(description) && description.Trim().Length > FinancialGoal.MaxDescriptionLength)
        {
            RetornaErroProcessamento<FinancialGoalResponse>($"A descrição da meta deve ter no máximo {FinancialGoal.MaxDescriptionLength} caracteres.");
            return false;
        }

        if (targetAmount <= 0m)
        {
            RetornaErroProcessamento<FinancialGoalResponse>("O valor alvo da meta deve ser maior que zero.");
            return false;
        }

        if (targetDate.HasValue && targetDate.Value.Date < startDate.Date)
        {
            RetornaErroProcessamento<FinancialGoalResponse>("A data alvo da meta não pode ser anterior à data de início.");
            return false;
        }

        return true;
    }

    private async Task<(bool IsValid, string? WalletId, string? WalletReserveId)> ValidateAndResolveLinksAsync(
        string userId,
        GoalLinkType linkType,
        string? walletId,
        string? walletReserveId,
        CancellationToken ct)
    {
        if (!Enum.IsDefined(linkType))
        {
            RetornaErroProcessamento<FinancialGoalResponse>("Tipo de vínculo de meta inválido.");
            return (false, null, null);
        }

        if (linkType == GoalLinkType.Manual)
            return (true, null, null);

        if (linkType == GoalLinkType.Wallet)
        {
            if (string.IsNullOrWhiteSpace(walletId))
            {
                RetornaErroProcessamento<FinancialGoalResponse>("Informe a carteira vinculada para metas do tipo Wallet.");
                return (false, null, null);
            }

            var wallet = await ExecuteAsync(() => _walletRepository.GetByIdAsync(walletId, userId, asNoTracking: true, ct));
            if (wallet is null || !wallet.IsActive)
            {
                RetornaErroProcessamento<FinancialGoalResponse>("Carteira vinculada não encontrada ou inativa.");
                return (false, null, null);
            }

            return (true, wallet.Id, null);
        }

        if (linkType == GoalLinkType.WalletReserve)
        {
            if (string.IsNullOrWhiteSpace(walletReserveId))
            {
                RetornaErroProcessamento<FinancialGoalResponse>("Informe a caixinha vinculada para metas do tipo WalletReserve.");
                return (false, null, null);
            }

            var reserve = await ExecuteAsync(() =>
                _walletRepository.GetReserveByIdForUserAsync(walletReserveId, userId, asNoTracking: true, ct));

            if (reserve is null || !reserve.IsActive)
            {
                RetornaErroProcessamento<FinancialGoalResponse>("Caixinha vinculada não encontrada ou inativa.");
                return (false, null, null);
            }

            return (true, reserve.WalletId, reserve.Id);
        }

        RetornaErroProcessamento<FinancialGoalResponse>("Tipo de vínculo de meta inválido.");
        return (false, null, null);
    }

    private async Task<Dictionary<string, decimal>> LoadWalletBalancesIfNeededAsync(
        string userId,
        IReadOnlyList<FinancialGoal> goals,
        CancellationToken ct)
    {
        var walletIds = goals
            .Where(g => g.LinkType == GoalLinkType.Wallet && !string.IsNullOrWhiteSpace(g.WalletId))
            .Select(g => g.WalletId!)
            .Distinct()
            .ToList();

        if (walletIds.Count == 0)
            return new Dictionary<string, decimal>();

        var singleWalletId = walletIds.Count == 1 ? walletIds[0] : null;
        var rows = await ExecuteAsync(() =>
            _reportQueryRepository.GetWalletsCashAsOfAsync(userId, AllSettledEndUtc, walletId: singleWalletId, ct: ct))
            ?? Array.Empty<ReportWalletSnapshotRow>();

        return rows.ToDictionary(
            r => r.WalletId,
            r => Math.Max(0m, RoundMoney(r.InitialBalance + r.SettledDelta)));
    }

    private static decimal ResolveEffectiveAmount(FinancialGoal goal, Dictionary<string, decimal> walletBalances)
    {
        return goal.LinkType switch
        {
            GoalLinkType.Wallet when !string.IsNullOrWhiteSpace(goal.WalletId)
                => walletBalances.TryGetValue(goal.WalletId, out var bal) ? bal : 0m,
            GoalLinkType.WalletReserve
                => RoundMoney(goal.WalletReserve?.CurrentAmount ?? 0m),
            _ => RoundMoney(goal.CurrentAmount)
        };
    }

    private static FinancialGoalResponse MapGoalResponse(
        FinancialGoal goal,
        decimal effectiveCurrentAmount,
        DateTime referenceDateUtc,
        bool includeContributions)
    {
        var current = Math.Max(0m, RoundMoney(effectiveCurrentAmount));
        var remaining = Math.Max(0m, RoundMoney(goal.TargetAmount - current));
        var progress = goal.CalculateProgressPercent(current);
        var pace = goal.EvaluatePace(current, referenceDateUtc);
        var suggestedMonthly = goal.CalculateSuggestedMonthlyContribution(current, referenceDateUtc);
        int? remainingDays = goal.TargetDate.HasValue
            ? (int)(goal.TargetDate.Value.Date - referenceDateUtc.Date).TotalDays
            : null;

        return new FinancialGoalResponse
        {
            Id = goal.Id,
            Name = goal.Name,
            Nickname = goal.Nickname,
            Description = goal.Description,
            TargetAmount = goal.TargetAmount,
            CurrentAmount = current,
            RemainingAmount = remaining,
            ProgressPercent = progress,
            StartDate = goal.StartDate,
            TargetDate = goal.TargetDate,
            RemainingDays = remainingDays,
            SuggestedMonthlyContribution = suggestedMonthly,
            PaceStatus = pace,
            LinkType = goal.LinkType,
            WalletId = goal.WalletId,
            WalletName = goal.Wallet?.Name ?? goal.WalletReserve?.Wallet?.Name,
            WalletReserveId = goal.WalletReserveId,
            WalletReserveName = goal.WalletReserve?.Name,
            CorId = goal.CorId,
            CorUrl = goal.Cor?.Url,
            IconId = goal.IconId,
            IconUrl = goal.Icon?.Url,
            Status = goal.Status,
            CreatedAt = goal.CreatedAt,
            UpdatedAt = goal.UpdatedAt,
            Contributions = includeContributions
                ? goal.Contributions
                    .OrderByDescending(c => c.Date)
                    .ThenByDescending(c => c.CreatedAt)
                    .Select(c => new GoalContributionDto
                    {
                        Id = c.Id,
                        GoalId = c.GoalId,
                        Type = c.Type,
                        Amount = c.Amount,
                        Date = c.Date,
                        Notes = c.Notes,
                        CreatedAt = c.CreatedAt
                    })
                    .ToList()
                : null
        };
    }

    private static DateTime NormalizeUtc(DateTime date)
        => date.Kind == DateTimeKind.Utc
            ? date
            : DateTime.SpecifyKind(date, DateTimeKind.Utc);

    private static decimal RoundMoney(decimal value)
        => decimal.Round(value, 2, MidpointRounding.AwayFromZero);
}
