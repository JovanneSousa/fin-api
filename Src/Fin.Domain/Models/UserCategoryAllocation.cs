using Fin.Domain.Enums;

namespace Fin.Domain.Models;

public class UserCategoryAllocation
{
    public string UserId { get; set; } = string.Empty;
    public Usuario? Usuario { get; set; }
    public string CategoryId { get; set; } = string.Empty;
    public Categoria? Categoria { get; set; }
    public AllocationBucket Bucket { get; set; }
    public DateTime UpdatedAt { get; set; } = DateTime.UtcNow;
}
