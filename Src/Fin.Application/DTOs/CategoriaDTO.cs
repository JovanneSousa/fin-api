using Fin.Domain.Enums;
using Fin.Domain.Models;
using System.Text.Json.Serialization;

namespace Fin.Application.DTOs
{
    /// <summary>
    /// Objeto que representa uma categoria de transação financeira.
    /// </summary>
    public record CategoriaDTO
    {
        /// <summary>
        /// Identificador único da categoria.
        /// </summary>
        public string Id { get; set; } = Guid.NewGuid().ToString();

        /// <summary>
        /// Nome da categoria (ex: Alimentação, Transporte, Lazer).
        /// </summary>
        public string Name { get; set; }

        /// <summary>
        /// Tipo de transação associada (Entrada ou Saída).
        /// </summary>
        public TransacaoType Type { get; set; }

        /// <summary>
        /// ID do usuário dono da categoria.
        /// </summary>
        public string UserId { get; set; }

        private IconDTO _icon;
        private string _corId;
        private CorDTO _cor;

        /// <summary>
        /// ID do ícone associado à categoria.
        /// </summary>
        public string IconId { get; set; }

        /// <summary>
        /// Objeto de detalhes do ícone (canônico EN).
        /// </summary>
        public IconDTO Icon
        {
            get => _icon;
            set
            {
                if (value is not null)
                    _icon = value;
            }
        }

        /// <summary>
        /// Objeto de detalhes do ícone (alias legado PT — será removido na fase Contract).
        /// </summary>
        public IconDTO Icone
        {
            get => _icon;
            set
            {
                if (value is not null)
                    _icon = value;
            }
        }

        /// <summary>
        /// ID da cor associada à categoria (canônico EN).
        /// </summary>
        public string ColorId
        {
            get => _corId;
            set
            {
                if (!string.IsNullOrWhiteSpace(value))
                    _corId = value;
            }
        }

        /// <summary>
        /// ID da cor associada à categoria (alias legado PT — será removido na fase Contract).
        /// </summary>
        public string CorId
        {
            get => _corId;
            set
            {
                if (!string.IsNullOrWhiteSpace(value))
                    _corId = value;
            }
        }

        /// <summary>
        /// Objeto de detalhes da cor (canônico EN).
        /// </summary>
        public CorDTO Color
        {
            get => _cor;
            set
            {
                if (value is not null)
                    _cor = value;
            }
        }

        /// <summary>
        /// Objeto de detalhes da cor (alias legado PT — será removido na fase Contract).
        /// </summary>
        public CorDTO Cor
        {
            get => _cor;
            set
            {
                if (value is not null)
                    _cor = value;
            }
        }

        /// <summary>
        /// Categoria é padrão
        /// </summary>
        public bool IsDefault { get; set; }

        /// <summary>
        /// Balde opcional da regra 50/30/20 (Essential, Want, Savings).
        /// </summary>
        public AllocationBucket? AllocationBucket { get; set; }

        public static IEnumerable<CategoriaDTO> ToDtoList(IEnumerable<Categoria> categorys)
            => categorys.Select(c => CategoriaDTO.ToDto(c));

        public static CategoriaDTO ToDto(Categoria categoria)
        {
            if (categoria is null)
                return null!;

            return new CategoriaDTO
            {
                Id = categoria.Id,
                Name = categoria.Name,
                Type = categoria.Type,
                UserId = categoria.UserId,
                IsDefault = categoria.IsDefault,
                AllocationBucket = categoria.AllocationBucket,
                IconId = categoria.Icone?.Id ?? categoria.IconId,
                CorId = categoria.Cor?.Id ?? categoria.CorId,

                Icone = categoria.Icone is null
                    ? null!
                    : new IconDTO
                    {
                        Id = categoria.Icone.Id,
                        Name = categoria.Icone.Name,
                        Url = categoria.Icone.Url
                    },

                Cor = categoria.Cor is null
                    ? null!
                    : new CorDTO
                    {
                        Id = categoria.Cor.Id,
                        Url = categoria.Cor.Url,
                    }
            };
        }

        public static IEnumerable<Categoria> ToDomainList(IEnumerable<CategoriaDTO> categories)
            => categories.Select(c => c.ToDomain());

        public Categoria ToDomain()
        {

            return new Categoria
            {
                Id = Id,
                Name = Name,
                Type = Type,
                UserId = UserId,
                IconId = IconId,
                CorId = CorId,
                DefaultAllocationBucket = AllocationBucket
            };
        }
    }
}
