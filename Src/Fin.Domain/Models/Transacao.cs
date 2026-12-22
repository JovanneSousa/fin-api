using System.Text.RegularExpressions;
using Fin.Domain.Enums;

namespace Fin.Domain.Models
{
    public class Transacao : Entity
    {
        public const int MinParcelas = 2;
        public const int MaxParcelas = 120;
        public const int MinTituloLength = 2;
        public const int MaxTituloLength = 255;
        public const int MesesJanelaRecorrencia = 12;

        private static readonly Regex SufixoParcelaRegex =
            new(@"\s*\(\d+/\d+\)\s*$", RegexOptions.Compiled);

        public Transacao() { }

        public string UserId { get; set; }
        public TransacaoType Type { get; set; }
        public string Titulo { get; set; }
        public decimal Valor { get; set; }
        public string CategoriaId { get; set; }
        public Categoria Categoria { get; set; }
        public DateTime DataMovimentacao { get; set; }
        public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
        public DateTime UpdatedAt { get; set; } = DateTime.UtcNow;
        public bool IsRecurring { get; set; }
        public RecorrenciaType? RecorrenciaType { get; set; }
        public DateTime? RecorrenciaEndDate { get; set; }
        public int? Parcelas { get; set; }
        public int? ParcelaAtual { get; set; }
        public string? ParentTransactionId { get; set; }
        public Transacao ParentTransaction { get; set; }

        // Phase 0: Accounting Nature, Status, AI-Ready hooks & Domain links
        public TransactionNature Nature { get; set; } = TransactionNature.Expense;
        public TransactionStatus Status { get; set; } = TransactionStatus.Settled;
        public EntryOrigin Origin { get; set; } = EntryOrigin.ManualWeb;
        public string? IdempotencyKey { get; set; }
        public string Competence { get; set; } = string.Empty;
        public string? WalletId { get; set; }
        public Wallet? Wallet { get; set; }
        public string? InvoiceId { get; set; }
        public Invoice? Invoice { get; set; }
        public string? InstallmentPlanId { get; set; }
        public InstallmentPlan? InstallmentPlan { get; set; }
        public string? RecurrenceRuleId { get; set; }
        public RecurrenceRule? RecurrenceRule { get; set; }
        public string? RelatedTransactionId { get; set; }
        public Transacao? RelatedTransaction { get; set; }
        public ICollection<TransactionTag> TransactionTags { get; set; } = new List<TransactionTag>();

        public static string FormatCompetence(DateTime date)
            => $"{date.Year:D4}-{date.Month:D2}";

        public void Settle()
        {
            if (Status == TransactionStatus.Pending)
            {
                Status = TransactionStatus.Settled;
                UpdatedAt = DateTime.UtcNow;
            }
        }

        public void Cancel()
        {
            if (Status != TransactionStatus.Cancelled)
            {
                Status = TransactionStatus.Cancelled;
                UpdatedAt = DateTime.UtcNow;
            }
        }

        public bool ParcelaValida()
            => IsRecurring
               && Parcelas >= MinParcelas
               && Parcelas <= MaxParcelas;

        /// <summary>
        /// Rateia o valor total em N parcelas sem perda de centavos.
        /// A 1ª parcela absorve a diferença residual (ex.: 100,00 / 3 = 33,34 + 33,33 + 33,33).
        /// </summary>
        public static IReadOnlyList<decimal> CalcularValoresParcelas(decimal valorTotal, int totalParcelas)
        {
            if (totalParcelas < MinParcelas || totalParcelas > MaxParcelas)
                throw new ArgumentOutOfRangeException(nameof(totalParcelas));

            var valorBase = Math.Floor(valorTotal / totalParcelas * 100m) / 100m;
            var diferenca = valorTotal - (valorBase * totalParcelas);

            var valores = new decimal[totalParcelas];
            valores[0] = valorBase + diferenca;
            for (var i = 1; i < totalParcelas; i++)
                valores[i] = valorBase;

            return valores;
        }

        /// <summary>Remove o sufixo " (n/N)" do final do título, se existir.</summary>
        public static string ExtrairTituloBaseParcela(string titulo)
            => SufixoParcelaRegex.Replace((titulo ?? string.Empty).Trim(), string.Empty).Trim();

        /// <summary>
        /// Formata "{base} (atual/total)" garantindo que o resultado nunca ultrapasse MaxTituloLength.
        /// </summary>
        public static string FormatarTituloParcela(string tituloBase, int atual, int total)
        {
            var sufixo = $" ({atual}/{total})";
            var @base = ExtrairTituloBaseParcela(tituloBase);
            var maxBase = MaxTituloLength - sufixo.Length;

            if (@base.Length > maxBase)
                @base = @base[..maxBase].TrimEnd();

            return $"{@base}{sufixo}";
        }
    }
}
