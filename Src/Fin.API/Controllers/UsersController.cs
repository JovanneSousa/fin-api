using Fin.API.Extensions;
using Fin.Application.DTOs;
using Fin.Application.Interfaces.Services;
using Fin.Application.Notificacoes;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Fin.Api.Controllers;

[Authorize]
[ApiController]
[Route("api/users")]
public class UsersController : MainController
{
    private readonly IUsuarioService _usuarioService;

    public UsersController(
        IUsuarioService usuarioService,
        INotificador notificador,
        IUser appUser) : base(notificador, appUser)
    {
        _usuarioService = usuarioService;
    }

    [HttpGet("me")]
    [ProducesResponseType(typeof(ResponseSuccessDTO<UserProfileResponse>), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ResponseErrorDTO), StatusCodes.Status400BadRequest)]
    public async Task<ActionResult<UserProfileResponse>> GetCurrentUser()
    {
        var user = await _usuarioService.BuscarUsuarioPorIdAsync(UsuarioId);
        return CustomResponse(UserProfileResponse.FromLegacy(user));
    }
}
