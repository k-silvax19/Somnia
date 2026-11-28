using FluentResults;
using MediatR;
using Somnia.Aplicacao.Compartilhado;
using Somnia.Dominio.Modulos.Avaliacoes;

namespace Somnia.Aplicacao.Modulos.Avaliacoes;

public sealed record ListarFeedQuery(Guid UsuarioId, int Limit, int Offset, string Sort)
    : IRequest<Result<PaginaAvaliacoesDto>>
{
    public ListarFeedQuery(Guid usuarioId, int limit, int offset) : this(usuarioId, limit, offset, "recent") { }
}
public sealed record ListarDescobertaQuery(Guid UsuarioId, int Limit, int Offset, string Sort)
    : IRequest<Result<PaginaAvaliacoesDto>>
{
    public ListarDescobertaQuery(Guid usuarioId, int limit, int offset) : this(usuarioId, limit, offset, "recent") { }
    public ListarDescobertaQuery(int limit, int offset) : this(Guid.Empty, limit, offset, "recent") { }
}
public sealed record ListarRecomendacoesQuery(int Limit) : IRequest<Result<IReadOnlyList<RecomendacaoMusicalDto>>>;

public sealed class ListarFeedQueryHandler(IRepositorioAvaliacao repositorio)
    : IRequestHandler<ListarFeedQuery, Result<PaginaAvaliacoesDto>>
{
    public async Task<Result<PaginaAvaliacoesDto>> Handle(ListarFeedQuery query, CancellationToken ct)
    {
        var erros = RegrasAvaliacao.ValidarPagina(query.Limit, query.Offset)
            .Concat(RegrasAvaliacao.ValidarOrdenacao(query.Sort)).ToArray();
        if (erros.Length > 0)
            return Result.Fail<PaginaAvaliacoesDto>(Erros.Validacao(erros));
        var ordenacao = RegrasAvaliacao.InterpretarOrdenacao(query.Sort);
        return Result.Ok(ordenacao == OrdenacaoAvaliacoes.Recentes
            ? await repositorio.ListarFeedAsync(query.UsuarioId, query.Limit, query.Offset, ct)
            : await repositorio.ListarFeedAsync(query.UsuarioId, query.Limit, query.Offset, ordenacao, ct));
    }
}

public sealed class ListarDescobertaQueryHandler(IRepositorioAvaliacao repositorio)
    : IRequestHandler<ListarDescobertaQuery, Result<PaginaAvaliacoesDto>>
{
    public async Task<Result<PaginaAvaliacoesDto>> Handle(ListarDescobertaQuery query, CancellationToken ct)
    {
        var erros = RegrasAvaliacao.ValidarPagina(query.Limit, query.Offset)
            .Concat(RegrasAvaliacao.ValidarOrdenacao(query.Sort)).ToArray();
        if (erros.Length > 0)
            return Result.Fail<PaginaAvaliacoesDto>(Erros.Validacao(erros));
        var ordenacao = RegrasAvaliacao.InterpretarOrdenacao(query.Sort);
        return Result.Ok(ordenacao == OrdenacaoAvaliacoes.Recentes
            ? await repositorio.ListarDescobertaAsync(query.UsuarioId, query.Limit, query.Offset, ct)
            : await repositorio.ListarDescobertaAsync(query.UsuarioId, query.Limit, query.Offset, ordenacao, ct));
    }
}

public sealed class ListarRecomendacoesQueryHandler(IRepositorioAvaliacao repositorio)
    : IRequestHandler<ListarRecomendacoesQuery, Result<IReadOnlyList<RecomendacaoMusicalDto>>>
{
    public async Task<Result<IReadOnlyList<RecomendacaoMusicalDto>>> Handle(
        ListarRecomendacoesQuery query, CancellationToken ct)
    {
        if (query.Limit is < 1 or > 20)
            return Result.Fail<IReadOnlyList<RecomendacaoMusicalDto>>(
                Erros.Validacao([new("limit", "Limit deve estar entre 1 e 20.")]));
        return Result.Ok(await repositorio.ListarRecomendacoesAsync(query.Limit, ct));
    }
}
