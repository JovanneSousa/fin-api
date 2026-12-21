using Fin.Domain.Services;

namespace Fin.Domain.Models;

public class Tag : Entity
{
    public const int MinNameLength = 1;
    public const int MaxNameLength = 50;

    public string UserId { get; set; } = string.Empty;
    public string Name { get; set; } = string.Empty;
    public string NormalizedName { get; set; } = string.Empty;
    public string? CorId { get; set; }
    public Cor? Cor { get; set; }
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;

    public ICollection<TransactionTag> TransactionTags { get; set; } = new List<TransactionTag>();

    public static Tag Create(string userId, string name, string? corId = null)
    {
        var clean = name.Trim();
        return new Tag
        {
            UserId = userId,
            Name = clean,
            NormalizedName = TextNormalizer.Normalize(clean),
            CorId = string.IsNullOrWhiteSpace(corId) ? null : corId.Trim(),
            CreatedAt = DateTime.UtcNow
        };
    }

    public void Rename(string name, string? corId)
    {
        var clean = name.Trim();
        Name = clean;
        NormalizedName = TextNormalizer.Normalize(clean);
        CorId = string.IsNullOrWhiteSpace(corId) ? null : corId.Trim();
    }
}
