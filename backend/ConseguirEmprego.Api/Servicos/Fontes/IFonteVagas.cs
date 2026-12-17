using ConseguirEmprego.Api.Models;

namespace ConseguirEmprego.Api.Servicos.Fontes;

/// <summary>Um site de onde buscamos vagas.</summary>
public interface IFonteVagas
{
    string Nome { get; }
    Task<IReadOnlyList<VagaColetada>> ColetarAsync(CancellationToken ct);
}

/// <summary>Vaga do jeito que veio da fonte, antes de ser analisada.</summary>
public record VagaColetada(
    string Fonte,
    string IdExterno,
    string Titulo,
    string Empresa,
    string Url,
    string Descricao,
    string? Local,
    ModeloTrabalho Modelo,
    IReadOnlyList<string> Etiquetas,
    DateTime? PublicadaEm,
    DateTime? PrazoInscricao);
