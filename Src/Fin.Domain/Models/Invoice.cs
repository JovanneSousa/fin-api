using Fin.Domain.Enums;

namespace Fin.Domain.Models;

public class Invoice : Entity
{
    public string CreditCardId { get; set; } = string.Empty;
    public CreditCard? CreditCard { get; set; }
    public string UserId { get; set; } = string.Empty;
    public string Competence { get; set; } = string.Empty;
    public DateTime ClosingDate { get; set; }
    public DateTime DueDate { get; set; }
    public InvoiceStatus Status { get; set; } = InvoiceStatus.Open;
    public decimal TotalAmount { get; set; }
    public decimal PaidAmount { get; set; }
    public decimal CarriedOverAmount { get; set; }
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    public DateTime UpdatedAt { get; set; } = DateTime.UtcNow;

    public ICollection<Transacao> Transactions { get; set; } = new List<Transacao>();
    public ICollection<InvoicePayment> Payments { get; set; } = new List<InvoicePayment>();

    public decimal NetDueAmount => Math.Max(0m, TotalAmount + CarriedOverAmount);
    public decimal RemainingBalance => Math.Max(0m, NetDueAmount - PaidAmount);

    public void RecalculateTotal(IEnumerable<Transacao> items)
    {
        decimal total = 0m;
        foreach (var tx in items)
        {
            if (tx.Status == TransactionStatus.Cancelled)
                continue;

            if (tx.Nature == TransactionNature.Refund)
                total -= tx.Valor;
            else
                total += tx.Valor;
        }

        TotalAmount = Math.Max(0m, total);
        UpdatedAt = DateTime.UtcNow;

        if (Status == InvoiceStatus.Closed && RemainingBalance == 0m)
            return;

        if (PaidAmount > 0m)
        {
            Status = RemainingBalance == 0m ? InvoiceStatus.Paid : InvoiceStatus.PartiallyPaid;
        }
    }

    public bool SyncLifecycleStatus(DateTime utcNow)
    {
        var original = Status;
        var today = utcNow.Date;

        if (Status == InvoiceStatus.Open && today > ClosingDate.Date)
        {
            Status = InvoiceStatus.Closed;
        }

        if ((Status == InvoiceStatus.Closed || Status == InvoiceStatus.PartiallyPaid)
            && today > DueDate.Date
            && RemainingBalance > 0m)
        {
            Status = InvoiceStatus.Overdue;
        }

        if (Status != original)
        {
            UpdatedAt = utcNow;
            return true;
        }

        return false;
    }

    public void RegisterPayment(decimal amount)
    {
        if (amount <= 0m)
            throw new ArgumentOutOfRangeException(nameof(amount), "Payment amount must be greater than zero.");

        PaidAmount += amount;
        Status = RemainingBalance == 0m ? InvoiceStatus.Paid : InvoiceStatus.PartiallyPaid;
        UpdatedAt = DateTime.UtcNow;
    }

    public void AdjustPayment(decimal oldAmount, decimal newAmount, DateTime utcNow)
    {
        if (oldAmount < 0m)
            throw new ArgumentOutOfRangeException(nameof(oldAmount), "Previous payment amount cannot be negative.");
        if (newAmount < 0m)
            throw new ArgumentOutOfRangeException(nameof(newAmount), "New payment amount cannot be negative.");

        PaidAmount = Math.Max(0m, PaidAmount - oldAmount + newAmount);

        if (PaidAmount > 0m)
        {
            Status = RemainingBalance == 0m ? InvoiceStatus.Paid : InvoiceStatus.PartiallyPaid;
        }
        else
        {
            Status = InvoiceStatus.Open;
        }

        SyncLifecycleStatus(utcNow);
        UpdatedAt = utcNow;
    }

    public decimal ExtractCarryOverBalance()
    {
        var remaining = RemainingBalance;
        if (remaining <= 0m)
            return 0m;

        // Marks current invoice as closed/settled via carry-over so it doesn't double-count in committed limit
        PaidAmount = NetDueAmount;
        Status = InvoiceStatus.Closed;
        UpdatedAt = DateTime.UtcNow;
        return remaining;
    }

    public void ApplyCarryOver(decimal amount)
    {
        if (amount <= 0m)
            return;

        CarriedOverAmount += amount;
        UpdatedAt = DateTime.UtcNow;
    }
}
