using Fin.API.Extensions;
using Fin.Application.DTOs;
using Fin.Application.Interfaces.Services;
using Fin.Application.Notificacoes;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Fin.Api.Controllers;

[ApiController]
[Route("api/tags")]
[Authorize]
public class TagsController : MainController
{
    private readonly ITagService _tagService;

    public TagsController(
        ITagService tagService,
        IUser appUser,
        INotificador notificador) : base(notificador, appUser)
    {
        _tagService = tagService;
    }

    [HttpGet]
    [ClaimsAuthorize("FIN:TAG_LER")]
    [ProducesResponseType(typeof(ResponseSuccessDTO<IReadOnlyList<TagResponse>>), StatusCodes.Status200OK)]
    public async Task<ActionResult<IReadOnlyList<TagResponse>>> GetAll([FromQuery] string? q, CancellationToken ct)
        => CustomResponse(await _tagService.ListAsync(UsuarioId, q, ct));

    [HttpPost]
    [ClaimsAuthorize("FIN:TAG_GERENCIAR")]
    [ProducesResponseType(typeof(ResponseSuccessDTO<TagResponse>), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ResponseErrorDTO), StatusCodes.Status400BadRequest)]
    public async Task<ActionResult<TagResponse>> Create([FromBody] CreateTagRequest request, CancellationToken ct)
        => CustomResponse(await _tagService.CreateAsync(request, UsuarioId, ct));

    [HttpPut("{id}")]
    [ClaimsAuthorize("FIN:TAG_GERENCIAR")]
    [ProducesResponseType(typeof(ResponseSuccessDTO<TagResponse>), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ResponseErrorDTO), StatusCodes.Status400BadRequest)]
    public async Task<ActionResult<TagResponse>> Update(string id, [FromBody] UpdateTagRequest request, CancellationToken ct)
        => CustomResponse(await _tagService.UpdateAsync(id, request, UsuarioId, ct));

    [HttpDelete("{id}")]
    [ClaimsAuthorize("FIN:TAG_GERENCIAR")]
    [ProducesResponseType(typeof(ResponseSuccessDTO<bool>), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ResponseErrorDTO), StatusCodes.Status400BadRequest)]
    public async Task<ActionResult<bool>> Delete(string id, CancellationToken ct)
        => CustomResponse(await _tagService.DeleteAsync(id, UsuarioId, ct));
}
