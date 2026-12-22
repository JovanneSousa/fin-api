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
                        : null));
            CreateMap<TransacaoDTO, Transacao>();
        }
    }
}
