using System.ComponentModel.DataAnnotations;
using Fin.Application.http.RequestDTO;
using Fin.Domain.Enums;

namespace Fin.Application.DTOs;

public record TransactionResponse
{
    public string Id { get; init; } = string.Empty;
    public string UserId { get; init; } = string.Empty;
    public TransacaoType Type { get; init; }
    public string Title { get; init; } = string.Empty;
    public decimal Amount { get; init; }
    public string CategoryId { get; init; } = string.Empty;
    public CategoriaDTO? Category { get; init; }
    public DateTime TransactionDate { get; init; }
    public TransactionNature Nature { get; init; }
    public TransactionStatus Status { get; init; } = TransactionStatus.Settled;
    public EntryOrigin Origin { get; init; } = EntryOrigin.ManualWeb;
    public string? Competence { get; init; }
    public string? WalletId { get; init; }
    public string? InvoiceId { get; init; }
    public string? CreditCardId { get; init; }
    public string? CreditCardName { get; init; }
    public string? InstallmentPlanId { get; init; }
    public string? RecurrenceRuleId { get; init; }
    public string? RelatedTransactionId { get; init; }
    public int? Installments { get; init; }
    public int? CurrentInstallment { get; init; }

    public static TransactionResponse? FromLegacy(TransacaoDTO? dto)
    {
        if (dto is null)
            return null;

        return new TransactionResponse
        {
            Id = dto.Id,
            UserId = dto.UserId,
            Type = dto.Type,
            Title = dto.Titulo,
            Amount = dto.Valor,
            CategoryId = dto.CategoriaId,
            Category = dto.Categoria,
            TransactionDate = dto.DataMovimentacao,
            Nature = dto.Nature,
            Status = dto.Status,
            Origin = dto.Origin,
            Competence = dto.Competence,
            WalletId = dto.WalletId,
            InvoiceId = dto.InvoiceId,
            CreditCardId = dto.CreditCardId,
            CreditCardName = dto.CreditCardName,
            InstallmentPlanId = dto.InstallmentPlanId,
            RecurrenceRuleId = dto.RecurrenceRuleId,
            RelatedTransactionId = dto.RelatedTransactionId,
            Installments = dto.Parcelas,
            CurrentInstallment = dto.ParcelaAtual
        };
    }

    public static IEnumerable<TransactionResponse>? FromLegacyList(IEnumerable<TransacaoDTO>? items)
        => items?.Select(item => FromLegacy(item)!);

    public static PagedResultDTO<TransactionResponse>? FromLegacyPaged(PagedResultDTO<TransacaoDTO>? paged)
    {
        if (paged is null)
            return null;

        return new PagedResultDTO<TransactionResponse>
        {
            Items = paged.Items?.Select(item => FromLegacy(item)!).ToList() ?? [],
            Page = paged.Page,
            PageSize = paged.PageSize,
            TotalCount = paged.TotalCount
        };
    }
}

public record CreateTransactionV2Request
{
    [Required(ErrorMessage = "O campo {0} é obrigatório")]
    public TransacaoType Type { get; init; }

    [Required(ErrorMessage = "O campo {0} é obrigatório")]
    [StringLength(255, ErrorMessage = "O campo {0} precisa ter entre {2} e {1} caracteres", MinimumLength = 2)]
    public string Description { get; init; } = string.Empty;

    [Required(ErrorMessage = "O campo {0} é obrigatório")]
    public decimal Amount { get; init; }

    [Required(ErrorMessage = "O campo {0} é obrigatório")]
    public string CategoryId { get; init; } = string.Empty;

    [Required(ErrorMessage = "O campo {0} é obrigatório")]
    public DateTime TransactionDate { get; init; }

    public string? WalletId { get; init; }
    public string? CreditCardId { get; init; }
    public TransactionStatus? Status { get; init; }
    public EntryOrigin? Origin { get; init; }

    public TransactionRequest ToLegacyRequest()
        => new()
        {
            Type = Type,
            Description = Description,
            Amount = Amount,
            CategoryId = CategoryId,
            TransactionDate = TransactionDate,
            IsRecurring = false,
            Parcelas = null,
            WalletId = WalletId,
            CreditCardId = CreditCardId,
            Status = Status,
            Origin = Origin
        };
}

public record UpdateTransactionRequest
{
    [Required(ErrorMessage = "O campo {0} é obrigatório")]
    public TransacaoType Type { get; init; }

    [Required(ErrorMessage = "O campo {0} é obrigatório")]
    [StringLength(255, ErrorMessage = "O campo {0} precisa ter entre {2} e {1} caracteres", MinimumLength = 2)]
    public string Title { get; init; } = string.Empty;

    [Required(ErrorMessage = "O campo {0} é obrigatório")]
    public decimal Amount { get; init; }

    [Required(ErrorMessage = "O campo {0} é obrigatório")]
    public string CategoryId { get; init; } = string.Empty;

    [Required(ErrorMessage = "O campo {0} é obrigatório")]
    public DateTime TransactionDate { get; init; }

    public string? WalletId { get; init; }

    public TransacaoDTO ToLegacyDto(string id)
        => new()
        {
            Id = id,
            Type = Type,
            Titulo = Title,
            Valor = Amount,
            CategoriaId = CategoryId,
            DataMovimentacao = TransactionDate,
            WalletId = WalletId,
            IsRecurring = false
        };
}

public record MonthlyBalanceResponse
{
    public DateTime Month { get; init; }
    public decimal Income { get; init; }
    public decimal Expense { get; init; }

    public static MonthlyBalanceResponse FromLegacy(SaldoMensalDTO dto)
        => new()
        {
            Month = dto.Mes,
            Income = dto.Receita,
            Expense = dto.Despesa
        };

    public static IEnumerable<MonthlyBalanceResponse>? FromLegacyList(IEnumerable<SaldoMensalDTO>? items)
        => items?.Select(FromLegacy);
}
