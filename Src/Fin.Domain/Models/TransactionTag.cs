namespace Fin.Domain.Models;

public class TransactionTag
{
    public string TransactionId { get; set; } = string.Empty;
    public Transacao Transaction { get; set; } = null!;

    public string TagId { get; set; } = string.Empty;
    public Tag Tag { get; set; } = null!;
}
