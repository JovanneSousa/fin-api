using Fin.Application.Interfaces.Repositories;
using Fin.Domain.Models;
using Fin.Infra.Data;
using Microsoft.EntityFrameworkCore;

namespace Fin.Infra.Repositories
{
    public class UsuarioRepository : BaseRepository, IUsuarioRepository
    {
        public UsuarioRepository(ApiDbContext context) : base(context)
        {
        }

        public async Task<bool> CreateUsuarioAsync(Usuario usuario)
            => await ExecuteAsync(async () =>
            {
                await _context.Usuarios.AddAsync(usuario);
                await _context.SaveChangesAsync();
                return true;
            });

        public async Task<bool> UpsertUsuarioAsync(Usuario usuario, CancellationToken ct = default)
            => await ExecuteAsync(async () =>
            {
                await _context.Database.ExecuteSqlInterpolatedAsync($@"
                    INSERT INTO ""Usuarios"" (""Id"", ""Nome"", ""Email"")
                    VALUES ({usuario.Id}, {usuario.Nome}, {usuario.Email})
                    ON CONFLICT (""Id"") DO UPDATE
                    SET ""Nome"" = EXCLUDED.""Nome"",
                        ""Email"" = EXCLUDED.""Email""
                    WHERE ""Usuarios"".""Nome"" IS DISTINCT FROM EXCLUDED.""Nome""
                       OR ""Usuarios"".""Email"" IS DISTINCT FROM EXCLUDED.""Email""", ct);
                return true;
            });

        public async Task<Usuario> GetUsuarioByIdAsync(string id)
            => await ExecuteAsync(
                async () => await _context.Usuarios
                                .Where(u => u.Id == id)
                                .FirstOrDefaultAsync());

        public async Task<List<Usuario>> GetUsuariosAsync()
             => await ExecuteAsync(
                async () => await _context.Usuarios
                                .AsNoTracking()
                                .ToListAsync());

    }
}
