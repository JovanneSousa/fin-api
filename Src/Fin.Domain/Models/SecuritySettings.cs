namespace Fin.Domain.Models;

public sealed class SecuritySettings
{
    public const string SectionName = "SecuritySettings";

    /// <summary>
    /// Endereços IP individuais de reverse proxies confiáveis (ex: "127.0.0.1", "172.18.0.2").
    /// </summary>
    public string[] TrustedProxies { get; set; } = [];

    /// <summary>
    /// Sub-redes CIDR de reverse proxies confiáveis (ex: "172.16.0.0/12", "10.0.0.0/8").
    /// </summary>
    public string[] TrustedNetworks { get; set; } = [];

    /// <summary>
    /// Limite máximo de saltos X-Forwarded-For confiáveis (padrão: 1).
    /// </summary>
    public int ForwardLimit { get; set; } = 1;

    public RateLimitingSettings RateLimiting { get; set; } = new();
}

public sealed class RateLimitingSettings
{
    public bool Enabled { get; set; } = true;
    public int GlobalPermitLimit { get; set; } = 120;
    public int GlobalWindowSeconds { get; set; } = 60;
}
