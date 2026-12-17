using Fin.Application.Interfaces;
using Fin.Application.Notificacoes;
using Fin.Domain.Exceptions;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;
using Npgsql;

namespace Fin.Infra.Data
{
    public class UnitOfWork : IUnitOfWork
    {
        private readonly ApiDbContext _context;
        private readonly INotificador _notificador;
        private readonly ILogger<UnitOfWork> _logger;

        public UnitOfWork(
            ApiDbContext context,
            INotificador notificador,
            ILogger<UnitOfWork> logger = null)
        {
            _context = context;
            _notificador = notificador;
            _logger = logger ?? NullLogger<UnitOfWork>.Instance;
        }

        public async Task<bool> CommitAsync(CancellationToken cancellationToken = default)
        {
            try
            {
                await _context.SaveChangesAsync(cancellationToken);
                return true;
            }
            catch (PostgresException ex)
            {
                throw new DatabaseException("Erro de integridade no banco.", ex);
            }
            catch (NpgsqlException ex)
            {
                throw new DatabaseException("Erro ao acessar o banco.", ex);
            }
            catch (DbUpdateException ex)
            {
                throw new DatabaseException("Erro ao persistir dados.", ex);
            }
            catch (Exception ex)
            {
                throw new DatabaseException("Erro inesperado ao acessar dados.", ex);
            }
        }

        public async Task<T> ExecuteInTransactionAsync<T>(
            Func<Task<T>> operation,
            CancellationToken cancellationToken = default)
        {
            if (_context.Database.CurrentTransaction is not null)
                return await operation();

            var strategy = _context.Database.CreateExecutionStrategy();

            return await strategy.ExecuteAsync(async () =>
            {
                await using var transaction = await _context.Database.BeginTransactionAsync(cancellationToken);
                try
                {
                    var result = await operation();

                    if (_notificador.TemNotificacao())
                    {
                        await transaction.RollbackAsync(cancellationToken);
                        _context.ChangeTracker.Clear();
                        _logger.LogWarning(
                            "Transação revertida devido a {QuantidadeNotificacoes} notificação(ões) de negócio",
                            _notificador.ObterNotificacoes().Count);
                        return result;
                    }

                    await _context.SaveChangesAsync(cancellationToken);
                    await transaction.CommitAsync(cancellationToken);
                    return result;
                }
                catch (DatabaseException)
                {
                    await transaction.RollbackAsync(cancellationToken);
                    _context.ChangeTracker.Clear();
                    throw;
                }
                catch (PostgresException ex)
                {
                    await transaction.RollbackAsync(cancellationToken);
                    _context.ChangeTracker.Clear();
                    throw new DatabaseException("Erro de integridade no banco.", ex);
                }
                catch (NpgsqlException ex)
                {
                    await transaction.RollbackAsync(cancellationToken);
                    _context.ChangeTracker.Clear();
                    throw new DatabaseException("Erro ao acessar o banco.", ex);
                }
                catch (DbUpdateException ex)
                {
                    await transaction.RollbackAsync(cancellationToken);
                    _context.ChangeTracker.Clear();
                    throw new DatabaseException("Erro ao persistir dados.", ex);
                }
                catch
                {
                    await transaction.RollbackAsync(cancellationToken);
                    _context.ChangeTracker.Clear();
                    throw;
                }
            });
        }
    }
}
