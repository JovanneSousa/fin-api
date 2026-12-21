using Fin.Domain.Enums;
using Fin.Domain.Models;
using System.ComponentModel.DataAnnotations;

namespace Fin.Application.http.RequestDTO
{
    /// <summary>
    /// Representa uma transação financeira no sistema.
    /// </summary>
    public record TransactionRequest
    {
        /// <summary>
        /// Tipo da transação (Receita ou Despesa).
        /// </summary>
        [Required(ErrorMessage = "O campo {0} é obrigatório")]
        public TransacaoType Type { get; set; }

        /// <summary>
        /// Descrição ou título da transação.
        /// </summary>
        [Required(ErrorMessage = "O campo {0} é obrigatório")]
        [StringLength(255, ErrorMessage = "O campo {0} precisa ter entre {2} e {1} caracteres", MinimumLength = 2)]
        public string Description { get; set; }

        /// <summary>
        /// Valor monetário da transação.
        /// </summary>
        [Required(ErrorMessage = "O campo {0} é obrigatório")]
        public decimal Amount { get; set; }

        /// <summary>
        /// ID da categoria associada a esta transação.
        /// </summary>
        [Required(ErrorMessage = "O campo {0} é obrigatório")]
        public string CategoryId { get; set; }

        /// <summary>
        /// Data em que a transação ocorreu.
        /// </summary>
        [Required(ErrorMessage = "O campo {0} é obrigatório")]
        public DateTime TransactionDate { get; set; }

        /// <summary>
        /// Indica se a transação é recorrente.
        /// </summary>
        [Required(ErrorMessage = "O campo {0} é obrigatório")]
        public bool IsRecurring { get; set; }

        /// <summary>
        /// Número total de parcelas (se aplicável).
        /// </summary>
        public int? Parcelas { get; set; }

        public string? WalletId { get; set; }
        public string? CreditCardId { get; set; }
        public TransactionStatus? Status { get; set; }
        public EntryOrigin? Origin { get; set; }
        public List<string>? TagIds { get; set; }

        public Transacao ToDomain()
            => new Transacao
            {
                Type = Type,
                Nature = Type == TransacaoType.Renda ? TransactionNature.Income : TransactionNature.Expense,
                Status = Status ?? TransactionStatus.Settled,
                Origin = Origin ?? EntryOrigin.ManualWeb,
                Titulo = Description?.Trim(),
                Valor = Amount,
                CategoriaId = CategoryId,
                WalletId = WalletId,
                DataMovimentacao = TransactionDate,
                IsRecurring = IsRecurring,
                Parcelas = Parcelas
            };
    }
}
