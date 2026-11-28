using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using Somnia.Api.Compartilhado.Http;
using Somnia.Aplicacao.Modulos.Avaliacoes;
using Somnia.Dominio.Modulos.Avaliacoes;

namespace Somnia.Api.Modulos.Avaliacoes;

[ApiController]
[Authorize]
[EnableRateLimiting("community")]
[ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
[Route("api")]
public sealed class ComunidadeController(IMediator mediator) : ControllerBase
{
    [HttpGet("feed")]
    [ProducesResponseType<PaginaAvaliacoesDto>(StatusCodes.Status200OK)]
    public async Task<IActionResult> Feed(CancellationToken ct, [FromQuery] int limit = 20, [FromQuery] int offset = 0,
        [FromQuery] string sort = "recent")
    {
        if (!Guid.TryParse(User.FindFirstValue(JwtRegisteredClaimNames.Sub), out var usuarioId))
            return Unauthorized();
        var resultado = await mediator.Send(new ListarFeedQuery(usuarioId, limit, offset, sort), ct);
        return resultado.IsFailed ? this.ResultProblem(resultado) : Ok(resultado.Value);
    }

    [HttpGet("discover")]
    [ProducesResponseType<PaginaAvaliacoesDto>(StatusCodes.Status200OK)]
    public async Task<IActionResult> Descoberta(CancellationToken ct, [FromQuery] int limit = 20, [FromQuery] int offset = 0,
        [FromQuery] string sort = "recent")
    {
        if (!Guid.TryParse(User.FindFirstValue(JwtRegisteredClaimNames.Sub), out var usuarioId))
            return Unauthorized();
        var resultado = await mediator.Send(new ListarDescobertaQuery(usuarioId, limit, offset, sort), ct);
        return resultado.IsFailed ? this.ResultProblem(resultado) : Ok(resultado.Value);
    }

    [HttpGet("discover/recommendations")]
    [ProducesResponseType<IReadOnlyList<RecomendacaoMusicalDto>>(StatusCodes.Status200OK)]
    public async Task<IActionResult> Recomendacoes(CancellationToken ct, [FromQuery] int limit = 8)
    {
        var resultado = await mediator.Send(new ListarRecomendacoesQuery(limit), ct);
        return resultado.IsFailed ? this.ResultProblem(resultado) : Ok(resultado.Value);
    }
}
