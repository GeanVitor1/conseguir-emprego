using System.Net;
using ConseguirEmprego.Api.Configuracao;
using ConseguirEmprego.Api.Models;
using Microsoft.Extensions.Options;

namespace ConseguirEmprego.Api.Servicos.Fontes;

/// <summary>Busca vagas no portal público da Gupy (o mesmo que o site portal.gupy.io usa).</summary>
public class GupyFonte(HttpClient http, IOptions<BuscaOptions> opcoes, ILogger<GupyFonte> log) : IFonteVagas
{
    private const string UrlBase = "https://portal.gupy.io/api/job-search/jobs";

    public string Nome => "Gupy";

    public async Task<IReadOnlyList<VagaColetada>> ColetarAsync(CancellationToken ct)
    {
        var vagas = new Dictionary<long, VagaColetada>();

        foreach (var termo in opcoes.Value.TermosGupy)
        {
            try
            {
                var url = $"{UrlBase}?jobName={Uri.EscapeDataString(termo)}&limit=100&offset=0";
                var resposta = await http.GetFromJsonAsync<GupyResposta>(url, ct);

                foreach (var item in resposta?.Data ?? [])
                {
                    if (vagas.ContainsKey(item.Id) || string.IsNullOrWhiteSpace(item.JobUrl)) continue;
                    vagas[item.Id] = Converter(item);
                }
            }
            catch (Exception ex) when (ex is not OperationCanceledException)
            {
                log.LogWarning(ex, "Falha ao buscar '{Termo}' na Gupy", termo);
            }
        }

        log.LogInformation("Gupy: {Total} vagas encontradas", vagas.Count);
        return [.. vagas.Values];
    }

    private static VagaColetada Converter(GupyVaga item)
    {
        var local = string.Join(" - ", new[] { item.City, item.State }.Where(s => !string.IsNullOrWhiteSpace(s)));

        return new VagaColetada(
            Fonte: "Gupy",
            IdExterno: item.Id.ToString(),
            Titulo: item.Name.Trim(),
            Empresa: item.CareerPageName?.Trim() ?? "",
            Url: item.JobUrl!,
            Descricao: WebUtility.HtmlDecode(item.Description ?? ""),
            Local: string.IsNullOrEmpty(local) ? null : local,
            Modelo: ConverterModelo(item.WorkplaceType),
            Etiquetas: [],
            PublicadaEm: item.PublishedDate,
            PrazoInscricao: item.ApplicationDeadline);
    }

    private static ModeloTrabalho ConverterModelo(string? tipo) => tipo?.ToLowerInvariant() switch
    {
        "remote" => ModeloTrabalho.Remoto,
        "hybrid" => ModeloTrabalho.Hibrido,
        "on-site" or "onsite" or "presential" => ModeloTrabalho.Presencial,
        _ => ModeloTrabalho.NaoInformado,
    };

    private record GupyResposta(List<GupyVaga>? Data);

    private record GupyVaga(
        long Id,
        string Name,
        string? Description,
        string? CareerPageName,
        string? WorkplaceType,
        string? City,
        string? State,
        string? JobUrl,
        DateTime? PublishedDate,
        DateTime? ApplicationDeadline);
}
