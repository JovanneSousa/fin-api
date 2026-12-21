using Fin.Application.Notificacoes;
using Fin.Domain.Exceptions;
using FluentValidation;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;

namespace Fin.Application.Services
{
    public abstract class BaseService
    {
        protected readonly INotificador _notificador;
        protected readonly ILogger _logger;

        protected BaseService(INotificador notificador, ILogger logger = null)
        {
            _notificador = notificador;
            _logger = logger ?? NullLogger.Instance;
        }

        protected async Task<T> ExecuteAsync<T>(Func<Task<T>> action)
        {
            try
            {
                return await action();
            }
            catch (DatabaseException ex)
            {
                _logger.LogError(
                    ex.InnerException ?? ex,
                    "Erro de banco de dados durante execução do serviço: {Mensagem}",
                    ex.Message);
                return RetornaErroProcessamento<T>($"Erro no banco: {ex.Message}");
            }
        }

        protected async Task ExecuteAsync(Func<Task> action)
        {
            await ExecuteAsync(async () =>
            {
                await action();
                return true;
            });
        }

        protected T? RetornaSerieErrosProcessamento<T>(IEnumerable<string> erros)
        {
            foreach (var erro in erros)
                _notificador.Handle(erro);
            return default(T?);
        }

        protected T? RetornaErroProcessamento<T>(string erro)
            => _notificador.Handle<T>(erro);

        protected bool ExecutarValidacao<TV, TE>(TV validacao, TE entidade)
            where TV : AbstractValidator<TE>
        {
            var result = validacao.Validate(entidade);
            if (result.IsValid)
                return true;

            foreach (var error in result.Errors)
                _notificador.Handle(error.ErrorMessage);

            return false;
        }
    }
}
