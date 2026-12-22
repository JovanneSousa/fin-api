using AutoMapper;
using Fin.Application.DTOs;
using Fin.Application.Notificacoes;
using Fin.Domain.Models;
using Fin.Application.Interfaces.Repositories;
using Fin.Application.Interfaces.Services;
using Microsoft.Extensions.Logging;

namespace Fin.Application.Services
{
    public class UsuarioService : BaseService, IUsuarioService
    {
        private readonly IUsuarioRepository _usuarioRepository;
        private readonly IWalletRepository? _walletRepository;
        private readonly IMapper _mapper;

        public UsuarioService(
            IUsuarioRepository usuarioRepository,
            INotificador notificador,
            IMapper mapper,
            ILogger<UsuarioService> logger = null,
            IWalletRepository? walletRepository = null
            )
            : base(notificador, logger)
        {
            _usuarioRepository = usuarioRepository;
            _walletRepository = walletRepository;
            _mapper = mapper;
        }

        public async Task<bool> CriarUsuarioAsync(Usuario usuario)
        {
            var result = await ExecuteAsync(
                async () => await _usuarioRepository.CreateUsuarioAsync(usuario)
                );

            if (!result)
            {
                _logger.LogError("Falha ao persistir usuário {UsuarioId}", usuario?.Id);
                return RetornaErroProcessamento<bool>("Erro ao salvar usuario!");
            }

            if (_walletRepository is not null)
            {
                await ExecuteAsync(
                    async () => await _walletRepository.EnsureDefaultWalletAsync(usuario.Id));
            }

            _logger.LogInformation("Usuário criado {UsuarioId}", usuario.Id);

            return true;
        }

        public async Task<bool> GarantirUsuarioAsync(string id, string nome, string email, CancellationToken ct = default)
        {
            if (string.IsNullOrWhiteSpace(id))
                return false;

            var normalizedName = string.IsNullOrWhiteSpace(nome) ? id.Trim() : nome.Trim();
            if (normalizedName.Length > 150)
                normalizedName = normalizedName[..150];

            var normalizedEmail = string.IsNullOrWhiteSpace(email) ? string.Empty : email.Trim();
            if (normalizedEmail.Length > 255)
                normalizedEmail = normalizedEmail[..255];

            var usuario = new Usuario
            {
                Id = id.Trim(),
                Nome = normalizedName,
                Email = normalizedEmail
            };

            var result = await ExecuteAsync(
                async () => await _usuarioRepository.UpsertUsuarioAsync(usuario, ct));

            if (!result)
            {
                _logger.LogError("Falha ao sincronizar (JIT) usuário {UsuarioId}", usuario.Id);
                return false;
            }

            if (_walletRepository is not null)
            {
                await ExecuteAsync(
                    async () => await _walletRepository.EnsureDefaultWalletAsync(usuario.Id, ct));
            }

            return true;
        }

        public async Task<UsuarioDTO> BuscarUsuarioPorIdAsync(string id)
        {
            var user = await ExecuteAsync(
                async () => await _usuarioRepository.GetUsuarioByIdAsync(id)
                );
            if (user == null)
            {
                _logger.LogWarning("Usuário {UsuarioId} não encontrado", id);
                return RetornaErroProcessamento<UsuarioDTO>("Usuario não encontrado!");
            }

            return _mapper.Map<UsuarioDTO>(user);
        }
    }
}
