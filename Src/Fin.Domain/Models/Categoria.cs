using Fin.Domain.Enums;
using System.ComponentModel.DataAnnotations.Schema;
using System.Text.Json.Serialization;

namespace Fin.Domain.Models
{
    public class Categoria : Entity
    {
        public const string SystemTransferName = "Transferência";
        public const string SystemInvoiceSettlementName = "Pagamento de fatura";
        public const string SystemBalanceAdjustmentName = "Ajuste de saldo";

        public string Name { get; set; }
        public TransacaoType Type { get; set; }
        public string UserId { get; set; }
        public bool IsDefault { get; set; } = false;
        public bool IsSystem { get; set; } = false;

        [JsonIgnore]
        public ICollection<Transacao> Transacoes { get; set; } = new List<Transacao>();
        public string IconId { get; set; }
        public Icon IconePadrao { get; set; }
        public ICollection<IconeCategoriaUsuario> IconeCategoriaUsuario { get; set; }
            = new List<IconeCategoriaUsuario>();
        [NotMapped]
        public Icon Icone => IconeCategoriaUsuario.FirstOrDefault()?.Icone ?? IconePadrao;

        public string CorId { get; set; }
        public Cor CorPadrao { get; set; }
        public ICollection<CorCategoriaUsuario> CorCategoriaUsuarios { get; set; } 
            = new List<CorCategoriaUsuario>();
        [NotMapped]
        public Cor Cor => CorCategoriaUsuarios.FirstOrDefault()?.Cor ?? CorPadrao;

        public AllocationBucket? DefaultAllocationBucket { get; set; }
        public ICollection<UserCategoryAllocation> UserCategoryAllocations { get; set; }
            = new List<UserCategoryAllocation>();
        [NotMapped]
        public AllocationBucket? AllocationBucket
            => UserCategoryAllocations.FirstOrDefault()?.Bucket ?? DefaultAllocationBucket;
    }
}
