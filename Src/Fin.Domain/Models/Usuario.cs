using Fin.Domain.Validations;
using FluentValidation.Results;

namespace Fin.Domain.Models;

public class Usuario : Entity
{
    public string Nome { get; set; }
    public string Email { get; set; }
    public ICollection<Transacao> transacaos { get; set; } = new List<Transacao>();
    public ICollection<Wallet> Wallets { get; set; } = new List<Wallet>();
    public ICollection<Tag> Tags { get; set; } = new List<Tag>();
    public ICollection<InstallmentPlan> InstallmentPlans { get; set; } = new List<InstallmentPlan>();
    public ICollection<RecurrenceRule> RecurrenceRules { get; set; } = new List<RecurrenceRule>();
    public ICollection<CreditCard> CreditCards { get; set; } = new List<CreditCard>();
    public ValidationResult ValidationResult { get; private set; }

    public bool EhValido()
    {
        ValidationResult = new UsuarioValidation().Validate(this);
        return ValidationResult.IsValid;
    }
}
