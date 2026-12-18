using ConseguirEmprego.Api.Data;
using ConseguirEmprego.Api.Dtos;
using ConseguirEmprego.Api.Models;
using ConseguirEmprego.Api.Servicos;
using Microsoft.AspNetCore.Mvc;
using ConseguirEmprego.Api.Configuracao;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;

namespace ConseguirEmprego.Api.Controllers;

[ApiController]
[Route("api/vagas")]
public class VagasController(AppDbContext db, GeradorMensagem gerador, EstadoColeta estado, IOptions<BuscaOptions> busca)
    : ControllerBase
{
    /// <summary>
    /// Lista as vagas com filtros. Por padrão esconde as descartadas e as com inscrição encerrada.
    /// "diasMaximos" esconde vagas publicadas há mais tempo, exceto as que você já marcou (candidatado, entrevista…).
    /// </summary>
    [HttpGet]
    public async Task<ActionResult<List<VagaResumoDto>>> Listar(
        [FromQuery] NivelIA? iaMinima,
        [FromQuery] ModeloTrabalho? modelo,
        [FromQuery] StatusVaga? status,
        [FromQuery] string? busca,
        [FromQuery] int? diasMaximos,
        [FromQuery] string? idioma,
        [FromQuery] int pontuacaoMinima = 0,
        [FromQuery] string ordenar = "pontuacao",
        CancellationToken ct = default)
    {
        var hoje = DateTime.UtcNow.Date;
        var consulta = db.Vagas.AsNoTracking()
            .Where(v => v.PrazoInscricao == null || v.PrazoInscricao >= hoje)
            .Where(v => v.Pontuacao >= pontuacaoMinima);

        consulta = status is null
            ? consulta.Where(v => v.Status != StatusVaga.Descartada)
            : consulta.Where(v => v.Status == status);

        if (diasMaximos is > 0)
        {
            var limite = DateTime.UtcNow.AddDays(-diasMaximos.Value);
            consulta = consulta.Where(v =>
                v.PublicadaEm == null || v.PublicadaEm >= limite ||
                (v.Status != StatusVaga.Nova && v.Status != StatusVaga.Descartada));
        }

        if (idioma == "portugues") consulta = consulta.Where(v => !v.EmIngles);
        else if (idioma == "ingles") consulta = consulta.Where(v => v.EmIngles);

        if (iaMinima is not null) consulta = consulta.Where(v => v.NivelIA >= iaMinima);
        if (modelo is not null) consulta = consulta.Where(v => v.Modelo == modelo);

        if (!string.IsNullOrWhiteSpace(busca))
        {
            var termo = $"%{busca.Trim()}%";
            consulta = consulta.Where(v =>
                EF.Functions.Like(v.Titulo, termo) ||
                EF.Functions.Like(v.Empresa, termo) ||
                EF.Functions.Like(v.Descricao, termo));
        }

        consulta = ordenar == "data"
            ? consulta.OrderByDescending(v => v.PublicadaEm)
            : consulta.OrderByDescending(v => v.Pontuacao).ThenByDescending(v => v.PublicadaEm);

        return await consulta
            .Take(300)
            .Select(v => new VagaResumoDto(v.Id, v.Titulo, v.Empresa, v.Fonte, v.Url, v.Local, v.Modelo, v.Nivel,
                v.NivelIA, v.EmIngles, v.TermosIA, v.Tecnologias, v.Pontuacao, v.PublicadaEm, v.Status))
            .ToListAsync(ct);
    }

    [HttpGet("{id:int}")]
    public async Task<ActionResult<VagaDetalheDto>> Obter(int id, CancellationToken ct)
    {
        var vaga = await db.Vagas.AsNoTracking().FirstOrDefaultAsync(v => v.Id == id, ct);
        return vaga is null ? NotFound() : ParaDetalhe(vaga);
    }

    /// <summary>Muda o status (ex.: Candidatado) e/ou as suas anotações.</summary>
    [HttpPatch("{id:int}")]
    public async Task<ActionResult<VagaDetalheDto>> Atualizar(int id, AtualizarVagaDto dto, CancellationToken ct)
    {
        var vaga = await db.Vagas.FindAsync([id], ct);
        if (vaga is null) return NotFound();

        if (dto.Status is { } novoStatus && novoStatus != vaga.Status)
        {
            vaga.Status = novoStatus;
            vaga.StatusAtualizadoEm = DateTime.UtcNow;
        }
        if (dto.Observacoes is not null) vaga.Observacoes = dto.Observacoes;

        await db.SaveChangesAsync(ct);
        return ParaDetalhe(vaga);
    }

    [HttpGet("resumo")]
    public async Task<ResumoDto> Resumo(CancellationToken ct)
    {
        var hoje = DateTime.UtcNow.Date;
        var limite = DateTime.UtcNow.AddDays(-Math.Max(1, busca.Value.IdadeMaximaDias));
        var ativas = db.Vagas.AsNoTracking().Where(v => v.PrazoInscricao == null || v.PrazoInscricao >= hoje);
        // Pros totais do topo, só conta vaga recente ou que você já está acompanhando.
        var recentes = ativas.Where(v =>
            v.PublicadaEm == null || v.PublicadaEm >= limite ||
            (v.Status != StatusVaga.Nova && v.Status != StatusVaga.Descartada));

        var porStatus = await recentes.GroupBy(v => v.Status)
            .Select(g => new { g.Key, Total = g.Count() })
            .ToDictionaryAsync(x => x.Key, x => x.Total, ct);
        foreach (var s in Enum.GetValues<StatusVaga>()) porStatus.TryAdd(s, 0);

        return new ResumoDto(
            Total: await recentes.CountAsync(v => v.Status != StatusVaga.Descartada, ct),
            LiberamIA: await recentes.CountAsync(v => v.NivelIA == NivelIA.Libera && v.Status != StatusVaga.Descartada, ct),
            Remotas: await recentes.CountAsync(v => v.Modelo == ModeloTrabalho.Remoto && v.Status != StatusVaga.Descartada, ct),
            PorStatus: porStatus,
            IdadeMaximaDias: busca.Value.IdadeMaximaDias,
            UltimaColeta: estado.Ultima?.Fim,
            ColetaEmAndamento: estado.EmAndamento);
    }

    private VagaDetalheDto ParaDetalhe(Vaga v) => new(
        v.Id, v.Titulo, v.Empresa, v.Fonte, v.Url, v.Local, v.Modelo, v.Nivel, v.NivelIA, v.EmIngles, v.TermosIA,
        v.Tecnologias, v.Motivos, v.Pontuacao, v.PublicadaEm, v.PrazoInscricao, v.Status, v.StatusAtualizadoEm,
        v.Observacoes, v.Descricao, gerador.Gerar(v));
}
