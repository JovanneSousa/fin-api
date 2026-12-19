using System.Security.Claims;
using Fin.API.Extensions;
using Fin.API.Middlewares;
using Fin.Application.Interfaces.Services;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Abstractions;
using Microsoft.AspNetCore.Mvc.Filters;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.Caching.Memory;
using Microsoft.Extensions.Logging.Abstractions;
using Moq;

namespace Application.UnitTests;

public class OidcAuthAndJitTests
{
    [Fact]
    public async Task UserJitProvisioningMiddleware_DeveSincronizarUmaVezEUsarCacheNasProximasRequisicoes()
    {
        var cache = new MemoryCache(new MemoryCacheOptions());
        var usuarioServiceMock = new Mock<IUsuarioService>();
        usuarioServiceMock
            .Setup(s => s.GarantirUsuarioAsync("sub-1", "Jovane", "jovane@teste.com", It.IsAny<CancellationToken>()))
            .ReturnsAsync(true);

        var nextCalled = 0;
        var middleware = new UserJitProvisioningMiddleware(
            _ => { nextCalled++; return Task.CompletedTask; },
            cache,
            NullLogger<UserJitProvisioningMiddleware>.Instance);

        var context = BuildAuthenticatedContext("sub-1", "Jovane", "jovane@teste.com");

        await middleware.InvokeAsync(context, usuarioServiceMock.Object);
        await middleware.InvokeAsync(context, usuarioServiceMock.Object);

        Assert.Equal(2, nextCalled);
        usuarioServiceMock.Verify(
            s => s.GarantirUsuarioAsync("sub-1", "Jovane", "jovane@teste.com", It.IsAny<CancellationToken>()),
            Times.Once);
    }

    [Fact]
    public async Task UserJitProvisioningMiddleware_QuandoNomeOuEmailMudar_DeveAtualizarViaUpsert()
    {
        var cache = new MemoryCache(new MemoryCacheOptions());
        var usuarioServiceMock = new Mock<IUsuarioService>();
        usuarioServiceMock
            .Setup(s => s.GarantirUsuarioAsync(It.IsAny<string>(), It.IsAny<string>(), It.IsAny<string>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(true);

        var middleware = new UserJitProvisioningMiddleware(
            _ => Task.CompletedTask,
            cache,
            NullLogger<UserJitProvisioningMiddleware>.Instance);

        await middleware.InvokeAsync(BuildAuthenticatedContext("sub-1", "Nome Antigo", "a@teste.com"), usuarioServiceMock.Object);
        await middleware.InvokeAsync(BuildAuthenticatedContext("sub-1", "Nome Novo", "a@teste.com"), usuarioServiceMock.Object);

        usuarioServiceMock.Verify(
            s => s.GarantirUsuarioAsync("sub-1", "Nome Antigo", "a@teste.com", It.IsAny<CancellationToken>()),
            Times.Once);
        usuarioServiceMock.Verify(
            s => s.GarantirUsuarioAsync("sub-1", "Nome Novo", "a@teste.com", It.IsAny<CancellationToken>()),
            Times.Once);
    }

    [Fact]
    public async Task UserJitProvisioningMiddleware_UsuarioNaoAutenticado_NaoDeveChamarServico()
    {
        var cache = new MemoryCache(new MemoryCacheOptions());
        var usuarioServiceMock = new Mock<IUsuarioService>();
        var middleware = new UserJitProvisioningMiddleware(
            _ => Task.CompletedTask,
            cache,
            NullLogger<UserJitProvisioningMiddleware>.Instance);

        await middleware.InvokeAsync(new DefaultHttpContext(), usuarioServiceMock.Object);

        usuarioServiceMock.Verify(
            s => s.GarantirUsuarioAsync(It.IsAny<string>(), It.IsAny<string>(), It.IsAny<string>(), It.IsAny<CancellationToken>()),
            Times.Never);
    }

    [Fact]
    public void RequisitoClaimFilter_ComPermissaoValida_DeveAutorizar()
    {
        var filter = new RequisitoClaimFilter(new Claim("permission", "FIN:TRN_LER"));
        var httpContext = BuildAuthenticatedContext("sub-1", "Jovane", "j@teste.com", "FIN:TRN_LER");
        var authContext = CreateAuthorizationFilterContext(httpContext);

        filter.OnAuthorization(authContext);

        Assert.Null(authContext.Result);
    }

    [Fact]
    public void RequisitoClaimFilter_SemPermissao_DeveRetornarForbid()
    {
        var filter = new RequisitoClaimFilter(new Claim("permission", "FIN:TRN_EXCLUIR"));
        var httpContext = BuildAuthenticatedContext("sub-1", "Jovane", "j@teste.com", "FIN:TRN_LER");
        var authContext = CreateAuthorizationFilterContext(httpContext);

        filter.OnAuthorization(authContext);

        Assert.IsType<ForbidResult>(authContext.Result);
    }

    [Fact]
    public void RequisitoClaimFilter_NaoAutenticado_DeveRetornarUnauthorized()
    {
        var filter = new RequisitoClaimFilter(new Claim("permission", "FIN:TRN_LER"));
        var authContext = CreateAuthorizationFilterContext(new DefaultHttpContext());

        filter.OnAuthorization(authContext);

        Assert.IsType<UnauthorizedResult>(authContext.Result);
    }

    private static DefaultHttpContext BuildAuthenticatedContext(
        string sub,
        string name,
        string email,
        params string[] permissions)
    {
        var claims = new List<Claim>
        {
            new("sub", sub),
            new("name", name),
            new("email", email)
        };
        claims.AddRange(permissions.Select(p => new Claim("permission", p)));

        var identity = new ClaimsIdentity(claims, "Bearer");
        return new DefaultHttpContext { User = new ClaimsPrincipal(identity) };
    }

    private static AuthorizationFilterContext CreateAuthorizationFilterContext(HttpContext httpContext)
    {
        var actionContext = new ActionContext(httpContext, new RouteData(), new ActionDescriptor());
        return new AuthorizationFilterContext(actionContext, []);
    }
}
