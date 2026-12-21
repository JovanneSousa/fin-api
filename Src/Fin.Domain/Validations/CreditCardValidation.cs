using System.Text.RegularExpressions;
using Fin.Domain.Models;
using FluentValidation;

namespace Fin.Domain.Validations;

public class CreditCardValidation : AbstractValidator<CreditCard>
{
    private static readonly Regex FourDigitsRegex = new(@"^\d{4}$", RegexOptions.Compiled);

    public CreditCardValidation()
    {
        RuleFor(c => c.Name)
            .NotEmpty().WithMessage("O nome do cartão é obrigatório.")
            .MaximumLength(CreditCard.MaxNameLength);

        RuleFor(c => c.Nickname)
            .MaximumLength(CreditCard.MaxNicknameLength)
            .When(c => !string.IsNullOrWhiteSpace(c.Nickname));

        RuleFor(c => c.LastFourDigits)
            .Must(v => FourDigitsRegex.IsMatch(v!))
            .When(c => !string.IsNullOrWhiteSpace(c.LastFourDigits))
            .WithMessage("Os últimos dígitos devem conter exatamente 4 números.");

        RuleFor(c => c.CreditLimit)
            .GreaterThan(0).WithMessage("O limite do cartão deve ser maior que zero.");

        RuleFor(c => c.ClosingDay)
            .InclusiveBetween(1, 31).WithMessage("O dia de fechamento deve estar entre 1 e 31.");

        RuleFor(c => c.DueDay)
            .InclusiveBetween(1, 31).WithMessage("O dia de vencimento deve estar entre 1 e 31.");

        RuleFor(c => c.DefaultWalletId)
            .NotEmpty().WithMessage("A carteira padrão de pagamento é obrigatória.");
    }
}
