using System.Reflection;
using System.Security.Claims;
using System.Text.Json;
using Fin.Api.Controllers;
using Fin.API.Extensions;
using Fin.Application.DTOs;
using Fin.Application.http.RequestDTO;
using Fin.Application.Interfaces.Services;
using Fin.Application.Notificacoes;
using Fin.Domain.Enums;
using Fin.Domain.Models;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Abstractions;
using Microsoft.AspNetCore.Mvc.Filters;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Moq;

namespace Application.UnitTests;

public class EnglishContractsAndDeprecationTests
{
    private static readonly JsonSerializerOptions CamelCaseJson = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase
    };

    [Fact]
    public void DeprecatedEndpointAttribute_DeveAdicionarHeadersERegistrarWarningNoLogger()
    {
        var loggerMock = new Mock<ILogger<DeprecatedEndpointAttribute>>();
        var services = new ServiceCollection()
            .AddSingleton(loggerMock.Object)
            .BuildServiceProvider();

        var httpContext = new DefaultHttpContext
        {
            RequestServices = services,
            TraceIdentifier = "trace-phase5-123"
        };
        httpContext.Request.Method = "GET";
        httpContext.Request.Path = "/api/usuarios";
        httpContext.User = new ClaimsPrincipal(new ClaimsIdentity(
        [
            new Claim(ClaimTypes.NameIdentifier, "user-42")
        ], "Bearer"));

        var actionContext = new ActionContext(httpContext, new RouteData(), new ActionDescriptor());
        var executingContext = new ActionExecutingContext(
            actionContext,
            new List<IFilterMetadata>(),
            new Dictionary<string, object?>(),
            controller: new object());

        var attribute = new DeprecatedEndpointAttribute("/api/users/me");
        attribute.OnActionExecuting(executingContext);

        Assert.Equal("true", httpContext.Response.Headers["Deprecation"].ToString());
        Assert.Equal("</api/users/me>; rel=\"successor-version\"", httpContext.Response.Headers["Link"].ToString());

        loggerMock.Verify(
            l => l.Log(
                LogLevel.Warning,
                It.IsAny<EventId>(),
                It.Is<It.IsAnyType>((v, _) =>
                    v.ToString()!.Contains("/api/usuarios")
                    && v.ToString()!.Contains("/api/users/me")
                    && v.ToString()!.Contains("user-42")),
                null,
                It.IsAny<Func<It.IsAnyType, Exception?, string>>()),
            Times.Once);
    }

    [Fact]
    public async Task TransactionsController_CreateEGetById_DeveMapearContratosEmIngles()
    {
        var serviceMock = new Mock<ITransacaoService>();
        var notificadorMock = new Mock<INotificador>();
        var userMock = new Mock<IUser>();
        userMock.Setup(u => u.IsAuthenticated()).Returns(true);
        userMock.Setup(u => u.GetUserId()).Returns("user-1");

        var txDate = new DateTime(2026, 5, 10, 12, 0, 0, DateTimeKind.Utc);
        var legacyDto = new TransacaoDTO
        {
            Id = "tx-1",
            UserId = "user-1",
            Type = TransacaoType.Despesa,
            Titulo = "Supermercado",
            Valor = 245.50m,
            CategoriaId = "cat-1",
            DataMovimentacao = txDate,
            Nature = TransactionNature.Expense,
            Status = TransactionStatus.Settled,
            Origin = EntryOrigin.ManualWeb,
            Competence = "2026-05",
            WalletId = "wallet-1",
            Parcelas = 3,
            ParcelaAtual = 1
        };

        serviceMock
            .Setup(s => s.CreateTransactionAsync(
                It.Is<TransactionRequest>(r =>
                    r.Description == "Supermercado"
                    && r.Amount == 245.50m
                    && r.CategoryId == "cat-1"
                    && !r.IsRecurring
                    && r.Parcelas == null),
                "user-1",
                "idem-key-1"))
            .ReturnsAsync(legacyDto);

        var controller = new TransactionsController(serviceMock.Object, userMock.Object, notificadorMock.Object);
        var result = await controller.Create(new CreateTransactionV2Request
        {
            Type = TransacaoType.Despesa,
            Description = "Supermercado",
            Amount = 245.50m,
            CategoryId = "cat-1",
            TransactionDate = txDate,
            WalletId = "wallet-1"
        }, "idem-key-1");

        var ok = Assert.IsType<OkObjectResult>(result.Result);
        var json = JsonSerializer.Serialize(ok.Value, CamelCaseJson);
        using var doc = JsonDocument.Parse(json);
        var data = doc.RootElement.GetProperty("data");

        Assert.True(doc.RootElement.GetProperty("success").GetBoolean());
        Assert.Equal("Supermercado", data.GetProperty("title").GetString());
        Assert.Equal(245.50m, data.GetProperty("amount").GetDecimal());
        Assert.Equal("cat-1", data.GetProperty("categoryId").GetString());
        Assert.Equal(3, data.GetProperty("installments").GetInt32());
        Assert.Equal(1, data.GetProperty("currentInstallment").GetInt32());
        Assert.False(data.TryGetProperty("titulo", out _));
        Assert.False(data.TryGetProperty("valor", out _));
        Assert.False(data.TryGetProperty("isRecurring", out _));
    }

    [Fact]
    public async Task TransactionsController_MonthlySummary_DeveRetornarMonthIncomeExpense()
    {
        var serviceMock = new Mock<ITransacaoService>();
        var notificadorMock = new Mock<INotificador>();
        var userMock = new Mock<IUser>();
        userMock.Setup(u => u.IsAuthenticated()).Returns(true);
        userMock.Setup(u => u.GetUserId()).Returns("user-1");

        var month = new DateTime(2026, 4, 1, 0, 0, 0, DateTimeKind.Utc);
        serviceMock
            .Setup(s => s.GetValuesByMonth("user-1", It.IsAny<DateTime?>(), It.IsAny<DateTime?>()))
            .ReturnsAsync([new SaldoMensalDTO { Mes = month, Receita = 5000m, Despesa = 3200m }]);

        var controller = new TransactionsController(serviceMock.Object, userMock.Object, notificadorMock.Object);
        var result = await controller.GetMonthlySummary(month, month.AddMonths(1));

        var ok = Assert.IsType<OkObjectResult>(result.Result);
        var json = JsonSerializer.Serialize(ok.Value, CamelCaseJson);
        using var doc = JsonDocument.Parse(json);
        var first = doc.RootElement.GetProperty("data")[0];

        Assert.Equal(5000m, first.GetProperty("income").GetDecimal());
        Assert.Equal(3200m, first.GetProperty("expense").GetDecimal());
        Assert.True(first.TryGetProperty("month", out _));
        Assert.False(first.TryGetProperty("receita", out _));
        Assert.False(first.TryGetProperty("despesa", out _));
    }

    [Fact]
    public async Task UsersController_GetCurrentUser_DeveRetornarNameEmIngles()
    {
        var serviceMock = new Mock<IUsuarioService>();
        var notificadorMock = new Mock<INotificador>();
        var userMock = new Mock<IUser>();
        userMock.Setup(u => u.IsAuthenticated()).Returns(true);
        userMock.Setup(u => u.GetUserId()).Returns("user-1");

        serviceMock
            .Setup(s => s.BuscarUsuarioPorIdAsync("user-1"))
            .ReturnsAsync(new UsuarioDTO { Id = "user-1", Nome = "Jovane", Email = "jovane@example.com" });

        var controller = new UsersController(serviceMock.Object, notificadorMock.Object, userMock.Object);
        var result = await controller.GetCurrentUser();

        var ok = Assert.IsType<OkObjectResult>(result.Result);
        var json = JsonSerializer.Serialize(ok.Value, CamelCaseJson);
        using var doc = JsonDocument.Parse(json);
        var data = doc.RootElement.GetProperty("data");

        Assert.Equal("user-1", data.GetProperty("id").GetString());
        Assert.Equal("Jovane", data.GetProperty("name").GetString());
        Assert.Equal("jovane@example.com", data.GetProperty("email").GetString());
        Assert.False(data.TryGetProperty("nome", out _));
    }

    [Fact]
    public void CategoriaDTO_CompatibilidadeDual_DeveAceitarColorIdESerializarCamposEnEPt()
    {
        var incoming = JsonSerializer.Deserialize<CategoriaDTO>(
            """{"name":"Mercado","type":1,"iconId":"ico-1","colorId":"cor-1"}""",
            new JsonSerializerOptions { PropertyNameCaseInsensitive = true });

        Assert.NotNull(incoming);
        Assert.Equal("cor-1", incoming!.ColorId);
        Assert.Equal("cor-1", incoming.CorId);
        Assert.Equal("cor-1", incoming.ToDomain().CorId);

        var domain = new Categoria
        {
            Id = "cat-1",
            Name = "Mercado",
            Type = TransacaoType.Despesa,
            IconId = "ico-1",
            CorId = "cor-1",
            IconePadrao = new Icon { Id = "ico-1", Name = "Cart", Url = "fa-cart" },
            CorPadrao = new Cor { Id = "cor-1", Url = "#10B981" }
        };

        var dto = CategoriaDTO.ToDto(domain);
        var json = JsonSerializer.Serialize(dto, CamelCaseJson);
        using var doc = JsonDocument.Parse(json);
        var root = doc.RootElement;

        Assert.Equal("cor-1", root.GetProperty("colorId").GetString());
        Assert.Equal("cor-1", root.GetProperty("corId").GetString());
        Assert.Equal("#10B981", root.GetProperty("color").GetProperty("url").GetString());
        Assert.Equal("#10B981", root.GetProperty("cor").GetProperty("url").GetString());
        Assert.Equal("fa-cart", root.GetProperty("icon").GetProperty("url").GetString());
        Assert.Equal("fa-cart", root.GetProperty("icone").GetProperty("url").GetString());
    }

    [Fact]
    public void CategoriaUpdateDTO_EffectiveColorId_DevePriorizarColorIdComFallbackParaCorId()
    {
        var enOnly = new CategoriaUpdateDTO { ColorId = "en-color" };
        var ptOnly = new CategoriaUpdateDTO { CorId = "pt-color" };
        var both = new CategoriaUpdateDTO { ColorId = "en-color", CorId = "pt-color" };

        Assert.Equal("en-color", enOnly.EffectiveColorId);
        Assert.Equal("pt-color", ptOnly.EffectiveColorId);
        Assert.Equal("en-color", both.EffectiveColorId);
    }

    [Fact]
    public void ControllersLegadas_DevemEstarAnotadasComDeprecatedEndpointECategoriesPutComFinCtgEditar()
    {
        var legacyTransacaoMethods = typeof(TransacoesController)
            .GetMethods(BindingFlags.Public | BindingFlags.Instance | BindingFlags.DeclaredOnly);
        Assert.All(legacyTransacaoMethods, method =>
            Assert.NotNull(method.GetCustomAttribute<DeprecatedEndpointAttribute>()));

        var legacyUsuarioGet = typeof(UsuarioController).GetMethod(nameof(UsuarioController.GetUsuario));
        Assert.NotNull(legacyUsuarioGet?.GetCustomAttribute<DeprecatedEndpointAttribute>());

        var legacyIcons = typeof(CategoriesController).GetMethod(nameof(CategoriesController.ListarIcones));
        var legacyColors = typeof(CategoriesController).GetMethod(nameof(CategoriesController.ListarCores));
        var legacyUpdate = typeof(CategoriesController).GetMethod(nameof(CategoriesController.AtualizarCategoria));
        Assert.NotNull(legacyIcons?.GetCustomAttribute<DeprecatedEndpointAttribute>());
        Assert.NotNull(legacyColors?.GetCustomAttribute<DeprecatedEndpointAttribute>());
        Assert.NotNull(legacyUpdate?.GetCustomAttribute<DeprecatedEndpointAttribute>());

        var newUpdate = typeof(CategoriesController).GetMethod(nameof(CategoriesController.UpdateCategory));
        var claimsAttr = newUpdate?.GetCustomAttribute<ClaimsAuthorizeAttribute>();
        Assert.NotNull(claimsAttr);
        var claimArg = Assert.IsType<Claim>(claimsAttr!.Arguments![0]);
        Assert.Equal("permission", claimArg.Type);
        Assert.Equal("FIN:CTG_EDITAR", claimArg.Value);
    }
}
