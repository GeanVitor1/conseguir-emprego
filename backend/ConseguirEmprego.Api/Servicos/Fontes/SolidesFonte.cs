using System.Text.Json;
using ConseguirEmprego.Api.Configuracao;
using ConseguirEmprego.Api.Models;
using Microsoft.Extensions.Options;

namespace ConseguirEmprego.Api.Servicos.Fontes;

/// <summary>Busca vagas no portal público da Sólides (vagas.solides.com.br), muito usado por empresas brasileiras.</summary>
public class SolidesFonte(HttpClient http, IOptions<BuscaOptions> opcoes, ILogger<SolidesFonte> log) : IFonteVagas
{
    private const int PorPagina = 20; // máximo que a API aceita

    public string Nome => "Sólides";

    public async Task<IReadOnlyList<VagaColetada>> ColetarAsync(CancellationToken ct)
    {
        var vagas = new Dictionary<string, VagaColetada>();
        var paginas = Math.Max(1, opcoes.Value.PaginasPorTermo);

        foreach (var termo in opcoes.Value.Termos)
        {
            for (var pagina = 1; pagina <= paginas; pagina++)
            {
                try
                {
                    var url = "https://vagas.solides.com.br/api/vacancies" +
                              $"?page={pagina}&take={PorPagina}&title={Uri.EscapeDataString(termo)}&locations=";
                    var resposta = await http.GetFromJsonAsync<SolidesResposta>(url, ct);

                    foreach (var item in resposta?.Data ?? [])
                    {
                        var vaga = Converter(item);
                        vagas.TryAdd(vaga.IdExterno, vaga);
                    }

                    if (resposta is null || pagina >= resposta.TotalPages) break;
                    await Task.Delay(300, ct); // educação com o servidor
                }
                catch (Exception ex) when (ex is not OperationCanceledException)
                {
                    log.LogWarning(ex, "Falha ao buscar '{Termo}' (página {Pagina}) na Sólides", termo, pagina);
                    break;
                }
            }
        }

        log.LogInformation("Sólides: {Total} vagas encontradas", vagas.Count);
        return [.. vagas.Values];
    }

    internal static VagaColetada Converter(SolidesVaga item)
    {
        var id = item.Id.ToString();
        var local = string.Join(" - ", new[] { item.City?.Name, item.State?.Code }.Where(s => !string.IsNullOrWhiteSpace(s)));

        return new VagaColetada(
            Fonte: "Sólides",
            IdExterno: id,
            Titulo: item.Title.Trim(),
            Empresa: item.CompanyName?.Trim() ?? "",
            Url: string.IsNullOrWhiteSpace(item.RedirectLink) ? $"https://vagas.solides.com.br/vaga/{id}" : item.RedirectLink,
            Descricao: TextoNormalizado.RemoverHtml(item.Description ?? ""),
            Local: string.IsNullOrEmpty(local) ? null : local,
            Modelo: item.JobType?.ToLowerInvariant() switch
            {
                "remoto" => ModeloTrabalho.Remoto,
                "hibrido" or "híbrido" => ModeloTrabalho.Hibrido,
                "presencial" => ModeloTrabalho.Presencial,
                _ => ModeloTrabalho.NaoInformado,
            },
            Etiquetas: item.Seniority?.Select(s => s.Name).ToList() ?? [],
            PublicadaEm: DateTime.TryParse(item.CreatedAt, out var criada) ? DateTime.SpecifyKind(criada, DateTimeKind.Utc) : null,
            PrazoInscricao: DateTime.TryParse(item.Date?.Due, out var prazo) ? DateTime.SpecifyKind(prazo, DateTimeKind.Utc) : null);
    }

    internal record SolidesResposta(int TotalPages, List<SolidesVaga>? Data);

    internal record SolidesVaga(
        JsonElement Id,
        string Title,
        string? Description,
        string? CompanyName,
        string? RedirectLink,
        string? JobType,
        SolidesNome? City,
        SolidesEstado? State,
        List<SolidesNome>? Seniority,
        string? CreatedAt,
        SolidesPrazo? Date);

    internal record SolidesNome(string Name);

    internal record SolidesEstado(string? Code);

    internal record SolidesPrazo(string? Due);
}
