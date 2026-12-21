using Fin.Domain.Models;
using FluentValidation;

namespace Fin.Domain.Validations;

public class InstallmentPlanValidation : AbstractValidator<InstallmentPlan>
{
    public InstallmentPlanValidation()
    {
        RuleFor(p => p.OriginalDescription)
            .NotEmpty().WithMessage("A descrição do parcelamento é obrigatória.")
            .Length(Transacao.MinTituloLength, Transacao.MaxTituloLength)
            .WithMessage($"A descrição deve ter entre {Transacao.MinTituloLength} e {Transacao.MaxTituloLength} caracteres.");

        RuleFor(p => p.TotalAmount)
            .GreaterThan(0).WithMessage("O valor total do parcelamento deve ser maior que zero.");

        RuleFor(p => p.TotalInstallments)
            .InclusiveBetween(Transacao.MinParcelas, Transacao.MaxParcelas)
            .WithMessage($"O número de parcelas deve estar entre {Transacao.MinParcelas} e {Transacao.MaxParcelas}.");

        RuleFor(p => p.CategoryId)
            .NotEmpty().WithMessage("A categoria é obrigatória.");
    }
}
