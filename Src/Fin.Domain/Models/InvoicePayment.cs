namespace Fin.Domain.Models;

public class InvoicePayment : Entity
{
    public string InvoiceId { get; set; } = string.Empty;
    public Invoice? Invoice { get; set; }
    public string WalletId { get; set; } = string.Empty;
    public Wallet? Wallet { get; set; }
    public string SettlementTransactionId { get; set; } = string.Empty;
    public Transacao? SettlementTransaction { get; set; }
    public decimal Amount { get; set; }
    public DateTime PaidAt { get; set; } = DateTime.UtcNow;
}
