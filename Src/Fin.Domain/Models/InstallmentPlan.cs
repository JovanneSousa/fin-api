using Fin.Domain.Enums;

namespace Fin.Domain.Models;

public class InstallmentPlan : Entity
{
    public string UserId { get; set; } = string.Empty;
    public string OriginalDescription { get; set; } = string.Empty;
    public decimal TotalAmount { get; set; }
    public int TotalInstallments { get; set; }
    public DateTime StartDate { get; set; }
    public string CategoryId { get; set; } = string.Empty;
    public Categoria? Category { get; set; }
    public string? WalletId { get; set; }
    public Wallet? Wallet { get; set; }
    public string? CreditCardId { get; set; }
    public CreditCard? CreditCard { get; set; }
    public InstallmentPlanStatus Status { get; set; } = InstallmentPlanStatus.Active;
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    public DateTime UpdatedAt { get; set; } = DateTime.UtcNow;

    public ICollection<Transacao> Transactions { get; set; } = new List<Transacao>();

    public IReadOnlyList<Transacao> GenerateInstallments(
        TransactionStatus firstInstallmentStatus = TransactionStatus.Settled,
        EntryOrigin origin = EntryOrigin.ManualWeb,
        IEnumerable<string>? tagIds = null)
    {
        var values = Transacao.CalcularValoresParcelas(TotalAmount, TotalInstallments);
        var baseTitle = Transacao.ExtrairTituloBaseParcela(OriginalDescription);
        var startUtc = DateTime.SpecifyKind(StartDate, DateTimeKind.Utc);
        var now = DateTime.UtcNow;
        var tagList = tagIds?.Distinct().ToList() ?? new List<string>();

        var result = new List<Transacao>(TotalInstallments);
        for (var i = 0; i < TotalInstallments; i++)
        {
            var date = startUtc.AddMonths(i);
            var number = i + 1;
            var status = i == 0 ? firstInstallmentStatus : TransactionStatus.Pending;

            var tx = new Transacao
            {
                UserId = UserId,
                Type = TransacaoType.Despesa,
                Nature = TransactionNature.Expense,
                Status = status,
                Origin = origin,
                Titulo = Transacao.FormatarTituloParcela(baseTitle, number, TotalInstallments),
                Valor = values[i],
                CategoriaId = CategoryId,
                WalletId = WalletId,
                InstallmentPlanId = Id,
                DataMovimentacao = date,
                Competence = Transacao.FormatCompetence(date),
                IsRecurring = true,
                Parcelas = TotalInstallments,
                ParcelaAtual = number,
                CreatedAt = now,
                UpdatedAt = now
            };

            foreach (var tagId in tagList)
                tx.TransactionTags.Add(new TransactionTag { TransactionId = tx.Id, TagId = tagId });

            result.Add(tx);
        }

        return result;
    }

    public void Cancel()
    {
        Status = InstallmentPlanStatus.Cancelled;
        UpdatedAt = DateTime.UtcNow;
    }
}
