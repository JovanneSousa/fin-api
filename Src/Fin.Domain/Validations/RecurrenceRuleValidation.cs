using Fin.Domain.Enums;
using Fin.Domain.Models;
using FluentValidation;

namespace Fin.Domain.Validations;

public class RecurrenceRuleValidation : AbstractValidator<RecurrenceRule>
{
    public RecurrenceRuleValidation()
    {
        RuleFor(r => r.Title)
            .NotEmpty().WithMessage("O título da recorrência é obrigatório.")
            .Length(Transacao.MinTituloLength, RecurrenceRule.MaxTitleLength)
            .WithMessage($"O título deve ter entre {Transacao.MinTituloLength} e {RecurrenceRule.MaxTitleLength} caracteres.");

        RuleFor(r => r.CurrentAmount)
            .GreaterThan(0).WithMessage("O valor da recorrência deve ser maior que zero.");

        RuleFor(r => r.CategoryId)
            .NotEmpty().WithMessage("A categoria é obrigatória.");

        RuleFor(r => r.BillingDay)
            .InclusiveBetween(1, 31)
            .When(r => r.DayRule == RecurrenceDayRule.FixedDay)
            .WithMessage("O dia fixo de cobrança deve estar entre 1 e 31.");

        RuleFor(r => r.BillingDay)
            .InclusiveBetween(1, 23)
            .When(r => r.DayRule == RecurrenceDayRule.NthBusinessDay)
            .WithMessage("O N-ésimo dia útil deve estar entre 1 e 23.");

        RuleFor(r => r.EndDate)
            .GreaterThanOrEqualTo(r => r.StartDate)
            .When(r => r.EndDate.HasValue)
            .WithMessage("A data de fim deve ser igual ou posterior à data de início.");
    }
}
