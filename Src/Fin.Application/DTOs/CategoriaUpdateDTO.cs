using System.Text.Json.Serialization;
using Fin.Domain.Enums;

namespace Fin.Application.DTOs
{
    public class CategoriaUpdateDTO
    {
        public string? Name { get; set; }
        public TransacaoType? Type { get; set; }
        public string? IconId { get; set; }
        public string? ColorId { get; set; }
        public string? CorId { get; set; }
        public AllocationBucket? AllocationBucket { get; set; }
        public bool ClearAllocationBucket { get; set; }

        [JsonIgnore]
        public string? EffectiveColorId => !string.IsNullOrWhiteSpace(ColorId) ? ColorId : CorId;
    }
}
