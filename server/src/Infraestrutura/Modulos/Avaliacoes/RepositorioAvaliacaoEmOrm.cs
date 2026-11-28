using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Npgsql;
using Somnia.Dominio.Modulos.Avaliacoes;
using Somnia.Infraestrutura.Compartilhado.Orm;

namespace Somnia.Infraestrutura.Modulos.Avaliacoes;

public sealed class RepositorioAvaliacaoEmOrm(SomniaDbContext db, ILookupNormalizer normalizer) : IRepositorioAvaliacao
{
    private IQueryable<Avaliacao> PorItem(ReferenciaItem item) => db.Avaliacoes.AsNoTracking()
        .Where(x => x.Provider == item.Provider && x.Type == item.Type && x.ExternalId == item.ExternalId);

    public Task<bool> ExisteAsync(Guid usuarioId, ReferenciaItem item, CancellationToken ct) =>
        PorItem(item).AnyAsync(x => x.UsuarioId == usuarioId, ct);

    public async Task<bool> CriarAsync(Avaliacao avaliacao, CancellationToken ct)
    {
        db.Avaliacoes.Add(avaliacao);
        try
        {
            await db.SaveChangesAsync(ct);
            return true;
        }
        catch (DbUpdateException ex) when (ex.InnerException is PostgresException { SqlState: PostgresErrorCodes.UniqueViolation })
        {
            db.Entry(avaliacao).State = EntityState.Detached;
            return false;
        }
    }

    private IQueryable<AvaliacaoDto> Projetar(IQueryable<Avaliacao> consulta, Guid usuarioId) =>
        from avaliacao in consulta
        join usuario in db.Users on avaliacao.UsuarioId equals usuario.Id
        select new AvaliacaoDto(
            avaliacao.Id,
            new AutorAvaliacaoDto(usuario.UserName!, usuario.Nome, usuario.AvatarUrl),
            new ReferenciaItem(avaliacao.Provider, avaliacao.Type, avaliacao.ExternalId),
            avaliacao.Score,
            avaliacao.Review,
            avaliacao.CreatedAt,
            avaliacao.UpdatedAt,
            db.CurtidasAvaliacoes.Count(curtida => curtida.AvaliacaoId == avaliacao.Id),
            db.CurtidasAvaliacoes.Any(curtida => curtida.AvaliacaoId == avaliacao.Id && curtida.UsuarioId == usuarioId));

    public Task<AvaliacaoDto?> ObterAsync(Guid id, Guid usuarioId, CancellationToken ct) =>
        Projetar(db.Avaliacoes.AsNoTracking().Where(x => x.Id == id), usuarioId).SingleOrDefaultAsync(ct);

    public Task<AvaliacaoDto?> ObterAsync(Guid id, CancellationToken ct) => ObterAsync(id, Guid.Empty, ct);

    public async Task<AvaliacaoDto?> AtualizarAsync(Guid id, Guid usuarioId, int? score, string? review, CancellationToken ct)
    {
        var quantidade = await db.Avaliacoes.Where(x => x.Id == id && x.UsuarioId == usuarioId)
            .ExecuteUpdateAsync(set => set.SetProperty(x => x.Score, score)
                .SetProperty(x => x.Review, review).SetProperty(x => x.UpdatedAt, DateTime.UtcNow), ct);
        return quantidade == 0 ? null : await ObterAsync(id, usuarioId, ct);
    }

    public async Task<bool> ExcluirAsync(Guid id, Guid usuarioId, CancellationToken ct) =>
        await db.Avaliacoes.Where(x => x.Id == id && x.UsuarioId == usuarioId).ExecuteDeleteAsync(ct) > 0;

    public async Task<PaginaAvaliacoesDto?> ListarPerfilAsync(
        string username, Guid usuarioId, int limit, int offset, CancellationToken ct)
    {
        var normalized = normalizer.NormalizeName(username.Trim());
        var donoId = await db.Users.Where(x => x.NormalizedUserName == normalized)
            .Select(x => (Guid?)x.Id).SingleOrDefaultAsync(ct);
        return donoId is null ? null
            : await PaginarAsync(db.Avaliacoes.AsNoTracking().Where(x => x.UsuarioId == donoId),
                usuarioId, limit, offset, OrdenacaoAvaliacoes.Recentes, ct);
    }

    public Task<PaginaAvaliacoesDto?> ListarPerfilAsync(string username, int limit, int offset, CancellationToken ct) =>
        ListarPerfilAsync(username, Guid.Empty, limit, offset, ct);

    public async Task<AvaliacoesItemDto> ListarItemAsync(ReferenciaItem item, Guid usuarioId, int limit,
        int offset, OrdenacaoAvaliacoes ordenacao, CancellationToken ct)
    {
        var consulta = PorItem(item);
        var resumo = await consulta.Where(x => x.Score != null).GroupBy(x => 1)
            .Select(g => new { Average = g.Average(x => (double)x.Score!), Count = g.Count() }).SingleOrDefaultAsync(ct);
        return new AvaliacoesItemDto(await PaginarAsync(consulta, usuarioId, limit, offset, ordenacao, ct),
            new ResumoAvaliacoesDto(resumo is null ? null : Math.Round(resumo.Average, 1, MidpointRounding.AwayFromZero),
                resumo?.Count ?? 0),
            await Projetar(consulta.Where(x => x.UsuarioId == usuarioId), usuarioId).SingleOrDefaultAsync(ct));
    }

    public Task<AvaliacoesItemDto> ListarItemAsync(
        ReferenciaItem item, Guid usuarioId, int limit, int offset, CancellationToken ct) =>
        ListarItemAsync(item, usuarioId, limit, offset, OrdenacaoAvaliacoes.Recentes, ct);

    public Task<PaginaAvaliacoesDto> ListarFeedAsync(Guid usuarioId, int limit, int offset,
        OrdenacaoAvaliacoes ordenacao, CancellationToken ct) =>
        PaginarAsync(db.Avaliacoes.AsNoTracking().Where(avaliacao => db.RelacoesSeguir.Any(
            relacao => relacao.SeguidorId == usuarioId && relacao.SeguidoId == avaliacao.UsuarioId)),
            usuarioId, limit, offset, ordenacao, ct);

    public Task<PaginaAvaliacoesDto> ListarFeedAsync(Guid usuarioId, int limit, int offset, CancellationToken ct) =>
        ListarFeedAsync(usuarioId, limit, offset, OrdenacaoAvaliacoes.Recentes, ct);

    public Task<PaginaAvaliacoesDto> ListarDescobertaAsync(Guid usuarioId, int limit, int offset,
        OrdenacaoAvaliacoes ordenacao, CancellationToken ct) =>
        PaginarAsync(db.Avaliacoes.AsNoTracking(), usuarioId, limit, offset, ordenacao, ct);

    public Task<PaginaAvaliacoesDto> ListarDescobertaAsync(Guid usuarioId, int limit, int offset, CancellationToken ct) =>
        ListarDescobertaAsync(usuarioId, limit, offset, OrdenacaoAvaliacoes.Recentes, ct);

    public Task<PaginaAvaliacoesDto> ListarDescobertaAsync(int limit, int offset, CancellationToken ct) =>
        ListarDescobertaAsync(Guid.Empty, limit, offset, ct);

    public async Task<ResultadoCurtidaAvaliacao> AlterarCurtidaAsync(
        Guid avaliacaoId, Guid usuarioId, bool curtir, CancellationToken ct)
    {
        if (!await db.Avaliacoes.AsNoTracking().AnyAsync(x => x.Id == avaliacaoId, ct))
            return ResultadoCurtidaAvaliacao.AvaliacaoInexistente;

        if (!curtir)
        {
            await db.CurtidasAvaliacoes
                .Where(x => x.AvaliacaoId == avaliacaoId && x.UsuarioId == usuarioId)
                .ExecuteDeleteAsync(ct);
            return ResultadoCurtidaAvaliacao.Sucesso;
        }

        var curtida = CurtidaAvaliacao.Criar(usuarioId, avaliacaoId);
        db.CurtidasAvaliacoes.Add(curtida);
        try
        {
            await db.SaveChangesAsync(ct);
            return ResultadoCurtidaAvaliacao.Sucesso;
        }
        catch (DbUpdateException ex) when (ex.InnerException is PostgresException { SqlState: PostgresErrorCodes.UniqueViolation })
        {
            db.Entry(curtida).State = EntityState.Detached;
            return ResultadoCurtidaAvaliacao.Sucesso;
        }
        catch (DbUpdateException ex) when (ex.InnerException is PostgresException { SqlState: PostgresErrorCodes.ForeignKeyViolation })
        {
            db.Entry(curtida).State = EntityState.Detached;
            return ResultadoCurtidaAvaliacao.AvaliacaoInexistente;
        }
    }

    public async Task<IReadOnlyList<RecomendacaoMusicalDto>> ListarRecomendacoesAsync(int limit, CancellationToken ct)
    {
        var ranking = await db.Avaliacoes.AsNoTracking()
            .Where(x => x.Score != null)
            .GroupBy(x => new { x.Provider, x.Type, x.ExternalId })
            .Select(group => new
            {
                group.Key.Provider,
                group.Key.Type,
                group.Key.ExternalId,
                AverageScore = group.Average(x => (double)x.Score!),
                ReviewCount = group.Count(),
            })
            .OrderByDescending(x => x.AverageScore)
            .ThenByDescending(x => x.ReviewCount)
            .Take(limit)
            .ToArrayAsync(ct);

        return ranking.Select(x => new RecomendacaoMusicalDto(
            new ReferenciaItem(x.Provider, x.Type, x.ExternalId), x.AverageScore, x.ReviewCount)).ToArray();
    }

    private async Task<PaginaAvaliacoesDto> PaginarAsync(IQueryable<Avaliacao> consulta, Guid usuarioId,
        int limit, int offset, OrdenacaoAvaliacoes ordenacao, CancellationToken ct)
    {
        var total = await consulta.CountAsync(ct);
        var ordenada = ordenacao switch
        {
            OrdenacaoAvaliacoes.MaisCurtidas => consulta.OrderByDescending(avaliacao => db.CurtidasAvaliacoes
                    .Count(curtida => curtida.AvaliacaoId == avaliacao.Id))
                .ThenByDescending(avaliacao => avaliacao.CreatedAt)
                .ThenByDescending(avaliacao => avaliacao.Id),
            // Resenhas sem nota vão para o fim; em DESC o PostgreSQL colocaria NULL primeiro.
            OrdenacaoAvaliacoes.MaiorNota => consulta.OrderBy(avaliacao => avaliacao.Score == null)
                .ThenByDescending(avaliacao => avaliacao.Score)
                .ThenByDescending(avaliacao => avaliacao.CreatedAt)
                .ThenByDescending(avaliacao => avaliacao.Id),
            _ => consulta.OrderByDescending(avaliacao => avaliacao.CreatedAt)
                .ThenByDescending(avaliacao => avaliacao.Id),
        };
        var items = await Projetar(ordenada.Skip(offset).Take(limit), usuarioId).ToArrayAsync(ct);
        return new PaginaAvaliacoesDto(items, limit, offset, total);
    }
}
