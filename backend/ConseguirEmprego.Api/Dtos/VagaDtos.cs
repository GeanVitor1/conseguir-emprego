using ConseguirEmprego.Api.Models;

namespace ConseguirEmprego.Api.Dtos;

public record VagaResumoDto(
    int Id,
    string Titulo,
    string Empresa,
    string Fonte,
    string Url,
    string? Local,
    ModeloTrabalho Modelo,
    NivelVaga Nivel,
    NivelIA NivelIA,
    bool EmIngles,
    List<string> TermosIA,
    List<string> Tecnologias,
    int Pontuacao,
    DateTime? PublicadaEm,
    StatusVaga Status);

public record VagaDetalheDto(
    int Id,
    string Titulo,
    string Empresa,
    string Fonte,
    string Url,
    string? Local,
    ModeloTrabalho Modelo,
    NivelVaga Nivel,
    NivelIA NivelIA,
    bool EmIngles,
    List<string> TermosIA,
    List<string> Tecnologias,
    List<string> Motivos,
    int Pontuacao,
    DateTime? PublicadaEm,
    DateTime? PrazoInscricao,
    StatusVaga Status,
    DateTime? StatusAtualizadoEm,
    string? Observacoes,
    string Descricao,
    string MensagemSugerida);

public record AtualizarVagaDto(StatusVaga? Status, string? Observacoes);

public record ResumoDto(
    int Total,
    int LiberamIA,
    int Remotas,
    Dictionary<StatusVaga, int> PorStatus,
    int IdadeMaximaDias,
    DateTime? UltimaColeta,
    bool ColetaEmAndamento);
