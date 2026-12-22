using AutoMapper;
using Fin.Domain.Models;
using Fin.Application.DTOs;

namespace Fin.Application.Mapper
{
    public class TransacaoProfile : Profile
    {
        public TransacaoProfile()
        {
            CreateMap<Transacao, TransacaoDTO>()
                .ForMember(d => d.Categoria,
                    o => o.MapFrom(s => CategoriaDTO.ToDto(s.Categoria)))
                .ForMember(d => d.CreditCardId,
                    o => o.MapFrom(s => s.Invoice != null ? s.Invoice.CreditCardId : null))
                .ForMember(d => d.CreditCardName,
                    o => o.MapFrom(s => s.Invoice != null && s.Invoice.CreditCard != null
                        ? (s.Invoice.CreditCard.Nickname ?? s.Invoice.CreditCard.Name)
                        : null))
                .ForMember(d => d.Tags,
                    o => o.MapFrom(s => s.TransactionTags != null
                        ? s.TransactionTags
                            .Where(tt => tt.Tag != null)
                            .Select(tt => new TagResponse
                            {
                                Id = tt.Tag.Id,
                                Name = tt.Tag.Name,
                                CorId = tt.Tag.CorId,
                                ColorHex = tt.Tag.Cor != null ? tt.Tag.Cor.Url : null
                            }).ToList()
                        : new List<TagResponse>()));
            CreateMap<TransacaoDTO, Transacao>()
                .ForMember(d => d.TransactionTags, o => o.Ignore());
        }
    }
}
