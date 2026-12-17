using System.Net.Http.Headers;
using System.Text.Json.Serialization;
using System.Text.RegularExpressions;
using ConseguirEmprego.Api.Configuracao;
using ConseguirEmprego.Api.Models;
using Microsoft.Extensions.Options;

namespace ConseguirEmprego.Api.Servicos.Fontes;

/// <summary>
/// Busca vagas nos repositórios brasileiros do GitHub onde empresas abrem uma "issue" por vaga
/// (ex.: backend-br/vagas, frontendbr/vagas).
/// </summary>
public partial class GitHubFonte(HttpClient http, IOptions<BuscaOptions> opcoes, ILogger<GitHubFonte> log) : IFonteVagas
{
    public string Nome => "GitHub";

    public async Task<IReadOnlyList<VagaColetada>> ColetarAsync(CancellationToken ct)
    {
        var vagas = new List<VagaColetada>();
        var config = opcoes.Value;

        foreach (var repositorio in config.RepositoriosGitHub)
        {
            for (var pagina = 1; pagina <= Math.Max(1, config.PaginasGitHub); pagina++)
            {
                try
                {
                    var url = $"https://api.github.com/repos/{repositorio}/issues?state=open&per_page=100&page={pagina}";
                    using var requisicao = new HttpRequestMessage(HttpMethod.Get, url);
                    requisicao.Headers.Accept.ParseAdd("application/vnd.github+json");
                    if (!string.IsNullOrWhiteSpace(config.GitHubToken))
                        requisicao.Headers.Authorization = new AuthenticationHeaderValue("Bearer", config.GitHubToken);

                    using var resposta = await http.SendAsync(requisicao, ct);
                    resposta.EnsureSuccessStatusCode();
                    var issues = await resposta.Content.ReadFromJsonAsync<List<GitHubIssue>>(ct) ?? [];

                    vagas.AddRange(issues.Where(i => i.PullRequest is null).Select(i => Converter(repositorio, i)));
                    if (issues.Count < 100) break;
                }
                catch (Exception ex) when (ex is not OperationCanceledException)
                {
                    log.LogWarning(ex, "Falha ao buscar {Repositorio} (página {Pagina}) no GitHub", repositorio, pagina);
                    break;
                }
            }
        }

        log.LogInformation("GitHub: {Total} vagas encontradas", vagas.Count);
        return vagas;
    }

    private static VagaColetada Converter(string repositorio, GitHubIssue issue)
    {
        var etiquetas = issue.Labels.Select(l => l.Name).ToList();
        var titulo = issue.Title.Trim();

        return new VagaColetada(
            Fonte: "GitHub",
            IdExterno: $"{repositorio}#{issue.Number}",
            Titulo: titulo,
            Empresa: ExtrairEmpresa(titulo),
            Url: issue.HtmlUrl,
            Descricao: issue.Body ?? "",
            Local: null,
            Modelo: ModeloPelasEtiquetas(etiquetas),
            Etiquetas: etiquetas,
            PublicadaEm: issue.CreatedAt,
            PrazoInscricao: null);
    }

    private static ModeloTrabalho ModeloPelasEtiquetas(IEnumerable<string> etiquetas)
    {
        var texto = TextoNormalizado.Normalizar(string.Join(' ', etiquetas));
        if (texto.Contains("remoto")) return ModeloTrabalho.Remoto;
        if (texto.Contains("hibrido")) return ModeloTrabalho.Hibrido;
        if (texto.Contains("presencial")) return ModeloTrabalho.Presencial;
        return ModeloTrabalho.NaoInformado;
    }

    /// <summary>Os títulos costumam ser "[Remoto] Dev .NET Pleno na Empresa X" ou "... - Empresa X".</summary>
    public static string ExtrairEmpresa(string titulo)
    {
        var semColchetes = Colchetes().Replace(titulo, "").Trim();

        var separador = semColchetes.LastIndexOf(" - ", StringComparison.Ordinal);
        if (separador > 0) return semColchetes[(separador + 3)..].Trim();

        var arroba = semColchetes.LastIndexOf(" @ ", StringComparison.Ordinal);
        if (arroba > 0) return semColchetes[(arroba + 3)..].Trim();

        var na = NaEmpresa().Match(semColchetes);
        return na.Success ? na.Groups[1].Value.Trim() : "";
    }

    [GeneratedRegex(@"\[[^\]]*\]")]
    private static partial Regex Colchetes();

    [GeneratedRegex(@"\s(?:na|no|para a|para o|at)\s+([A-Z0-9][\w&.\- ]{1,40})$")]
    private static partial Regex NaEmpresa();

    private record GitHubIssue(
        long Number,
        string Title,
        string? Body,
        [property: JsonPropertyName("html_url")] string HtmlUrl,
        [property: JsonPropertyName("created_at")] DateTime? CreatedAt,
        List<GitHubLabel> Labels,
        [property: JsonPropertyName("pull_request")] object? PullRequest);

    private record GitHubLabel(string Name);
}
