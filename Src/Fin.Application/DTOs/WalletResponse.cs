using Fin.Domain.Enums;

namespace Fin.Application.DTOs;

public class WalletResponse
{
    public string Id { get; set; } = string.Empty;
    public string Name { get; set; } = string.Empty;
    public string? Nickname { get; set; }
    public WalletType Type { get; set; }
    public decimal InitialBalance { get; set; }
    public decimal RealBalance { get; set; }
    public decimal ProjectedBalance { get; set; }
    public bool IsDefault { get; set; }
    public bool IsActive { get; set; }
    public string? CorId { get; set; }
    public string? IconId { get; set; }
}
