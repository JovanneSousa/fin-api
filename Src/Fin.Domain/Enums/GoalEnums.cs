namespace Fin.Domain.Enums;

public enum GoalLinkType
{
    Manual = 1,
    Wallet = 2,
    WalletReserve = 3
    // 4 reservado para InvestmentPortfolio (Fase 6)
}

public enum GoalStatus
{
    Active = 1,
    Paused = 2,
    Completed = 3,
    Archived = 4
}

public enum GoalPaceStatus
{
    Ahead = 1,
    OnTrack = 2,
    Behind = 3,
    Completed = 4,
    Overdue = 5
}

public enum GoalContributionType
{
    Deposit = 1,
    Withdrawal = 2
}
