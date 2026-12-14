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
                    o => o.MapFrom(s => CategoriaDTO.ToDto(s.Categoria)));
            CreateMap<TransacaoDTO, Transacao>();
        }
    }
}
