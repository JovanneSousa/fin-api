using Fin.Application.Interfaces.Repositories;
using Fin.Domain.Enums;
using Fin.Domain.Models;

namespace Fin.Application.Services.Shared;

/// <summary>
/// Utilitário compartilhado para resolução de competência (YYYY-MM) e agregação
/// de despesas líquidas por categoria no regime de competência (Accrual: despesa - estorno).
/// </summary>
internal static class CompetenceExpenseHelper
{
    public static string ResolveCompetence(string? competence)
        => string.IsNullOrWhiteSpace(competence)
            ? Transacao.FormatCompetence(DateTime.UtcNow)
            : competence.Trim();

    public static (DateTime StartUtc, DateTime EndExclusiveUtc) GetCompetenceBoundsUtc(int year, int month)
    {
        var startUtc = new DateTime(year, month, 1, 0, 0, 0, DateTimeKind.Utc);
        return (startUtc, startUtc.AddMonths(1));
    }

    public static Dictionary<string, decimal> AggregateNetExpensesByCategory(IReadOnlyList<ReportTransactionRow> transactions)
    {
        var result = new Dictionary<string, decimal>();

        foreach (var tx in transactions)
        {
            if (string.IsNullOrWhiteSpace(tx.CategoriaId))
                continue;

            if (tx.Nature == TransactionNature.Refund)
            {
                result[tx.CategoriaId] = result.TryGetValue(tx.CategoriaId, out var cur)
                    ? cur - tx.Valor
                    : -tx.Valor;
            }
            else if (tx.Type == TransacaoType.Despesa)
            {
                result[tx.CategoriaId] = result.TryGetValue(tx.CategoriaId, out var cur)
                    ? cur + tx.Valor
                    : tx.Valor;
            }
        }

        foreach (var key in result.Keys.ToList())
            result[key] = Math.Max(0m, RoundMoney(result[key]));

        return result;
    }

    public static decimal RoundMoney(decimal value)
        => decimal.Round(value, 2, MidpointRounding.AwayFromZero);
}
