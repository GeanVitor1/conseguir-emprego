namespace ConseguirEmprego.Api.Configuracao;

/// <summary>Seus dados e a sua stack. Ficam no appsettings.json (seção "Perfil").</summary>
public class PerfilOptions
{
    public string Nome { get; set; } = "";
    public string Titulo { get; set; } = "";
    public string LinkedIn { get; set; } = "";
    public string GitHub { get; set; } = "";
    public List<TecnologiaOptions> Tecnologias { get; set; } = [];
}

/// <summary>Uma tecnologia que você domina. "Padrao" é uma regex aplicada ao texto sem acentos e em minúsculas.</summary>
public class TecnologiaOptions
{
    public string Nome { get; set; } = "";
    public string Padrao { get; set; } = "";
    public int Peso { get; set; }
}

/// <summary>Onde e de quanto em quanto tempo buscar vagas (seção "Busca").</summary>
public class BuscaOptions
{
    public List<string> TermosGupy { get; set; } = [];
    public List<string> RepositoriosGitHub { get; set; } = [];
    public int PaginasGitHub { get; set; } = 2;
    public string? GitHubToken { get; set; }
    public int IntervaloHoras { get; set; } = 6;
    /// <summary>Pontos mínimos de stack pra vaga entrar na lista (12 = pelo menos C#, .NET ou Angular).</summary>
    public int PontosMinimosStack { get; set; } = 12;
}
