using System.Net;
using System.Text.Json;
using AutoMapper;
using Fin.Api.Configuration;
using Fin.API.Configuration;
using Fin.Application.DTOs;
using Fin.Application.Interfaces;
using Fin.Application.Interfaces.Repositories;
using Fin.Application.Services;
using Fin.Domain.Enums;
using Fin.Domain.Models;
using Fin.Infra.Notificacoes;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Hosting;
using Moq;

namespace Application.UnitTests;

public class SecurityRegressionTests
{
    private static async Task<WebApplication> CreateSecurityPipelineAppAsync(
        Dictionary<string, string?>? configOverrides = null,
        IPAddress? simulatedRemoteIp = null)
    {
        var builder = WebApplication.CreateBuilder(new WebApplicationOptions
        {
            EnvironmentName = Environments.Production
        });

        builder.WebHost.UseTestServer();

        var config = new Dictionary<string, string?>
        {
            ["MEU_APP:0"] = "https://fin.example.com",
            ["SecuritySettings:RateLimiting:Enabled"] = "true",
            ["SecuritySettings:RateLimiting:GlobalPermitLimit"] = "3",
            ["SecuritySettings:RateLimiting:GlobalWindowSeconds"] = "60",
            ["SecuritySettings:ForwardLimit"] = "1"
        };

        if (configOverrides is not null)
        {
            foreach (var (key, value) in configOverrides)
                config[key] = value;
        }

        builder.Configuration.AddInMemoryCollection(config);
        builder.AddSecurityConfig();
        builder.Services.AddCorsConfig(builder.Configuration);

        var app = builder.Build();
        if (simulatedRemoteIp is not null)
        {
            app.Use(async (ctx, next) =>
            {
                ctx.Connection.RemoteIpAddress = simulatedRemoteIp;
                await next();
            });
        }

        app.UseForwardedHeaders();
        app.UseSecurityHeaders();
        app.UseRouting();
        app.UseCors("Production");
        app.UseRateLimiter();

        app.MapGet("/api/transacoes", () => Results.Ok(new { success = true }));
        app.MapGet("/api/transacoes/health", () => Results.Ok());
        app.MapGet("/swagger/index.html", () => Results.Ok("swagger"));

        await app.StartAsync();
        return app;
    }

    [Fact]
    public async Task SecurityHeaders_RotasApi_DevemIncluirHeadersDeSegurancaENoStore()
    {
        await using var app = await CreateSecurityPipelineAppAsync();
        using var client = app.GetTestClient();

        var response = await client.GetAsync("/api/transacoes");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal("nosniff", response.Headers.GetValues("X-Content-Type-Options").Single());
        Assert.Equal("DENY", response.Headers.GetValues("X-Frame-Options").Single());
        Assert.Equal("no-referrer", response.Headers.GetValues("Referrer-Policy").Single());
        Assert.True(response.Headers.Contains("Permissions-Policy"));
        Assert.Contains("default-src 'none'", response.Headers.GetValues("Content-Security-Policy").Single());
        Assert.Contains("frame-ancestors 'none'", response.Headers.GetValues("Content-Security-Policy").Single());
        Assert.False(response.Headers.Contains("Server"));
        Assert.False(response.Headers.Contains("X-Powered-By"));
        Assert.Contains("no-store", response.Headers.CacheControl?.ToString() ?? string.Empty);
    }

    [Fact]
    public async Task SecurityHeaders_Swagger_NaoDeveAplicarCspBloqueanteMasMantemHeadersBasicos()
    {
        await using var app = await CreateSecurityPipelineAppAsync();
        using var client = app.GetTestClient();

        var response = await client.GetAsync("/swagger/index.html");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal("nosniff", response.Headers.GetValues("X-Content-Type-Options").Single());
        Assert.Equal("DENY", response.Headers.GetValues("X-Frame-Options").Single());
        Assert.False(response.Headers.Contains("Content-Security-Policy"));
    }

    [Fact]
    public async Task Cors_OrigemAutorizada_DeveAceitarComCredenciaisENaoPermitirOrigemDesconhecida()
    {
        await using var app = await CreateSecurityPipelineAppAsync();
        using var client = app.GetTestClient();

        using var allowedReq = new HttpRequestMessage(HttpMethod.Get, "/api/transacoes");
        allowedReq.Headers.Add("Origin", "https://fin.example.com");
        var allowedRes = await client.SendAsync(allowedReq);

        Assert.Equal(HttpStatusCode.OK, allowedRes.StatusCode);
        Assert.Equal("https://fin.example.com", allowedRes.Headers.GetValues("Access-Control-Allow-Origin").Single());
        Assert.Equal("true", allowedRes.Headers.GetValues("Access-Control-Allow-Credentials").Single());

        using var deniedReq = new HttpRequestMessage(HttpMethod.Get, "/api/transacoes");
        deniedReq.Headers.Add("Origin", "https://evil.example.com");
        var deniedRes = await client.SendAsync(deniedReq);

        Assert.Equal(HttpStatusCode.OK, deniedRes.StatusCode);
        Assert.False(deniedRes.Headers.Contains("Access-Control-Allow-Origin"));
    }

    [Fact]
    public async Task Cors_Preflight_DevePermitirPatchENaoPermitirTrace()
    {
        await using var app = await CreateSecurityPipelineAppAsync();
        using var client = app.GetTestClient();

        using var patchPreflight = new HttpRequestMessage(HttpMethod.Options, "/api/transacoes");
        patchPreflight.Headers.Add("Origin", "https://fin.example.com");
        patchPreflight.Headers.Add("Access-Control-Request-Method", "PATCH");
        var patchRes = await client.SendAsync(patchPreflight);

        var allowedMethods = patchRes.Headers.TryGetValues("Access-Control-Allow-Methods", out var values)
            ? string.Join(",", values)
            : string.Empty;
        Assert.Contains("PATCH", allowedMethods, StringComparison.OrdinalIgnoreCase);

        using var tracePreflight = new HttpRequestMessage(HttpMethod.Options, "/api/transacoes");
        tracePreflight.Headers.Add("Origin", "https://fin.example.com");
        tracePreflight.Headers.Add("Access-Control-Request-Method", "TRACE");
        var traceRes = await client.SendAsync(tracePreflight);

        var traceAllowed = traceRes.Headers.TryGetValues("Access-Control-Allow-Methods", out var traceValues)
            ? string.Join(",", traceValues)
            : string.Empty;
        Assert.DoesNotContain("TRACE", traceAllowed, StringComparison.OrdinalIgnoreCase);

        using var idempotencyPreflight = new HttpRequestMessage(HttpMethod.Options, "/api/transacoes");
        idempotencyPreflight.Headers.Add("Origin", "https://fin.example.com");
        idempotencyPreflight.Headers.Add("Access-Control-Request-Method", "POST");
        idempotencyPreflight.Headers.Add("Access-Control-Request-Headers", "Idempotency-Key");
        var idempotencyRes = await client.SendAsync(idempotencyPreflight);

        var allowedHeaders = idempotencyRes.Headers.TryGetValues("Access-Control-Allow-Headers", out var headerValues)
            ? string.Join(",", headerValues)
            : string.Empty;
        Assert.Contains("Idempotency-Key", allowedHeaders, StringComparison.OrdinalIgnoreCase);

        using var getReq = new HttpRequestMessage(HttpMethod.Get, "/api/transacoes");
        getReq.Headers.Add("Origin", "https://fin.example.com");
        var getRes = await client.SendAsync(getReq);
        var exposedHeaders = getRes.Headers.TryGetValues("Access-Control-Expose-Headers", out var exposedValues)
            ? string.Join(",", exposedValues)
            : string.Empty;
        Assert.Contains("Deprecation", exposedHeaders, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("Link", exposedHeaders, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public async Task RateLimiting_AposExcederLimiteGlobal_DeveRetornar429TooManyRequestsComEnvelopePadrao()
    {
        await using var app = await CreateSecurityPipelineAppAsync(new Dictionary<string, string?>
        {
            ["SecuritySettings:RateLimiting:GlobalPermitLimit"] = "2"
        });
        using var client = app.GetTestClient();

        var r1 = await client.GetAsync("/api/transacoes");
        var r2 = await client.GetAsync("/api/transacoes");
        var r3 = await client.GetAsync("/api/transacoes");

        Assert.Equal(HttpStatusCode.OK, r1.StatusCode);
        Assert.Equal(HttpStatusCode.OK, r2.StatusCode);
        Assert.Equal(HttpStatusCode.TooManyRequests, r3.StatusCode);

        var body = await r3.Content.ReadAsStringAsync();
        using var doc = JsonDocument.Parse(body);
        Assert.False(doc.RootElement.GetProperty("success").GetBoolean());
        Assert.True(doc.RootElement.GetProperty("errors").GetArrayLength() > 0);
    }

    [Fact]
    public async Task RateLimiting_EndpointHealth_NaoDeveSerBloqueado()
    {
        await using var app = await CreateSecurityPipelineAppAsync(new Dictionary<string, string?>
        {
            ["SecuritySettings:RateLimiting:GlobalPermitLimit"] = "1"
        });
        using var client = app.GetTestClient();

        var r1 = await client.GetAsync("/api/transacoes/health");
        var r2 = await client.GetAsync("/api/transacoes/health");
        var r3 = await client.GetAsync("/api/transacoes/health");

        Assert.Equal(HttpStatusCode.OK, r1.StatusCode);
        Assert.Equal(HttpStatusCode.OK, r2.StatusCode);
        Assert.Equal(HttpStatusCode.OK, r3.StatusCode);
    }

    [Fact]
    public async Task ForwardedHeaders_ProxyNaoConfiavel_NaoDevePermitirSpoofingDeIpParaBurlarRateLimit()
    {
        await using var app = await CreateSecurityPipelineAppAsync(
            configOverrides: new Dictionary<string, string?>
            {
                ["SecuritySettings:RateLimiting:GlobalPermitLimit"] = "2"
            },
            simulatedRemoteIp: IPAddress.Parse("203.0.113.10"));
        using var client = app.GetTestClient();

        using var req1 = new HttpRequestMessage(HttpMethod.Get, "/api/transacoes");
        req1.Headers.Add("X-Forwarded-For", "198.51.100.1");
        var r1 = await client.SendAsync(req1);

        using var req2 = new HttpRequestMessage(HttpMethod.Get, "/api/transacoes");
        req2.Headers.Add("X-Forwarded-For", "198.51.100.2");
        var r2 = await client.SendAsync(req2);

        using var req3 = new HttpRequestMessage(HttpMethod.Get, "/api/transacoes");
        req3.Headers.Add("X-Forwarded-For", "198.51.100.3");
        var r3 = await client.SendAsync(req3);

        Assert.Equal(HttpStatusCode.OK, r1.StatusCode);
        Assert.Equal(HttpStatusCode.OK, r2.StatusCode);
        Assert.Equal(HttpStatusCode.TooManyRequests, r3.StatusCode);
    }

    [Fact]
    public async Task CategoriaService_CreateCategoria_DeveIgnorarUserIdEIsDefaultForjadosNoPayload()
    {
        var categoriaRepo = new Mock<ICategoriaRepository>();
        var transacaoRepo = new Mock<ITransacaoRepository>();
        var unitOfWork = new Mock<IUnitOfWork>();
        var notificador = new Notificador();
        var mapper = new Mock<IMapper>();

        Categoria? persisted = null;

        categoriaRepo
            .Setup(r => r.GetCategoryByNameAndUserIdAsync("user-autenticado", "Investimentos", TransacaoType.Renda))
            .ReturnsAsync((Categoria?)null);
        categoriaRepo
            .Setup(r => r.AddAsync(It.IsAny<Categoria>()))
            .ReturnsAsync((Categoria c) =>
            {
                persisted = c;
                return c;
            });
        categoriaRepo
            .Setup(r => r.GetByIdAsync(It.IsAny<string>(), "user-autenticado", It.IsAny<bool>()))
            .ReturnsAsync(() => persisted!);

        var sut = new CategoriaService(
            categoriaRepo.Object,
            transacaoRepo.Object,
            unitOfWork.Object,
            notificador,
            mapper.Object);

        var payloadForjado = new CategoriaDTO
        {
            Name = "Investimentos",
            Type = TransacaoType.Renda,
            UserId = "outro-usuario-atacante",
            IsDefault = true,
            IconId = "icon-1",
            CorId = "cor-1"
        };

        var result = await sut.CreateCategoriaAsync("user-autenticado", payloadForjado);

        Assert.NotNull(persisted);
        Assert.Equal("user-autenticado", persisted!.UserId);
        Assert.False(persisted.IsDefault);
        Assert.NotNull(result);
        Assert.Equal("user-autenticado", result.UserId);
        Assert.False(result.IsDefault);
        Assert.False(notificador.TemNotificacao());
    }

    [Fact]
    public async Task TransacaoService_GetTransactionAsync_DeveBloquearAcessoATransacaoDeOutroUsuario()
    {
        var transacaoRepo = new Mock<ITransacaoRepository>();
        var categoriaRepo = new Mock<ICategoriaRepository>();
        var unitOfWork = new Mock<IUnitOfWork>();
        var notificador = new Notificador();
        var mapper = new Mock<IMapper>();

        transacaoRepo
            .Setup(r => r.GetByIdAsync("trn-secreta", "user-invasor", It.IsAny<bool>()))
            .ReturnsAsync((Transacao?)null);

        var sut = new TransactionService(
            transacaoRepo.Object,
            categoriaRepo.Object,
            unitOfWork.Object,
            notificador,
            mapper.Object);

        var result = await sut.GetTransactionAsync("trn-secreta", "user-invasor");

        Assert.Null(result);
        Assert.True(notificador.TemNotificacao());
        transacaoRepo.Verify(r => r.GetByIdAsync("trn-secreta", "user-invasor", It.IsAny<bool>()), Times.Once);
    }
}
