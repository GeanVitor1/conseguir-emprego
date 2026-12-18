namespace ConseguirEmprego.Api.Models;

public enum ModeloTrabalho { NaoInformado, Remoto, Hibrido, Presencial }

public enum NivelVaga { NaoInformado, Estagio, Junior, Pleno, Senior, Especialista }

/// <summary>Quanto a vaga fala sobre uso de IA no trabalho.</summary>
public enum NivelIA
{
    /// <summary>A descrição não fala de IA.</summary>
    NaoMenciona = 0,
    /// <summary>Fala de IA de forma geral (pode ser só o produto da empresa).</summary>
    Menciona = 1,
    /// <summary>Cita ferramentas como Copilot, Cursor, Claude ou ChatGPT no dia a dia do time.</summary>
    Libera = 2,
}

public enum StatusVaga { Nova, Interessado, Candidatado, Entrevista, Descartada }

public class Vaga
{
    public int Id { get; set; }
    public string Fonte { get; set; } = "";
    public string IdExterno { get; set; } = "";
    public string Titulo { get; set; } = "";
    public string Empresa { get; set; } = "";
    public string Url { get; set; } = "";
    public string Descricao { get; set; } = "";
    public string? Local { get; set; }
    public ModeloTrabalho Modelo { get; set; }
    public NivelVaga Nivel { get; set; }
    public NivelIA NivelIA { get; set; }
    public bool EmIngles { get; set; }
    public List<string> TermosIA { get; set; } = [];
    public List<string> Tecnologias { get; set; } = [];
    public List<string> Motivos { get; set; } = [];
    public int Pontuacao { get; set; }
    public DateTime? PublicadaEm { get; set; }
    public DateTime? PrazoInscricao { get; set; }
    public DateTime ColetadaEm { get; set; }
    public StatusVaga Status { get; set; } = StatusVaga.Nova;
    public DateTime? StatusAtualizadoEm { get; set; }
    public string? Observacoes { get; set; }
}
