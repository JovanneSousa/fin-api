using Fin.Domain.Enums;
using Fin.Domain.Models;
using FluentValidation;

namespace Fin.Domain.Validations
{
    public class TransacaoValidation : AbstractValidator<Transacao>
    {
        public TransacaoValidation()
        {
            RuleFor(t => t.Titulo)
                .Must(t => !string.IsNullOrWhiteSpace(t))
                .WithMessage("O título da transação é obrigatório")
                .Must(t => string.IsNullOrWhiteSpace(t)
                    || (t.Trim().Length >= Transacao.MinTituloLength
                        && t.Trim().Length <= Transacao.MaxTituloLength))
                .WithMessage($"O título deve ter entre {Transacao.MinTituloLength} e {Transacao.MaxTituloLength} caracteres");

            RuleFor(t => t.Valor)
                .GreaterThan(0m)
                .WithMessage("O valor da transação deve ser maior que zero");

            RuleFor(t => t.CategoriaId)
                .NotEmpty()
                .WithMessage("A categoria é obrigatória");

            RuleFor(t => t.Type)
                .IsInEnum()
                .WithMessage("Tipo de transação inválido");

            RuleFor(t => t.DataMovimentacao)
                .NotEqual(default(DateTime))
                .WithMessage("A data da transação é obrigatória");

            When(t => t.Type == TransacaoType.Despesa && t.IsRecurring, () =>
            {
                RuleFor(t => t.Parcelas)
                    .NotNull()
                    .WithMessage("A quantidade de parcelas é obrigatória")
                    .Must(p => !p.HasValue
                        || (p.Value >= Transacao.MinParcelas && p.Value <= Transacao.MaxParcelas))
                    .WithMessage($"O número de parcelas deve estar entre {Transacao.MinParcelas} e {Transacao.MaxParcelas}");
            });
        }
    }
}
