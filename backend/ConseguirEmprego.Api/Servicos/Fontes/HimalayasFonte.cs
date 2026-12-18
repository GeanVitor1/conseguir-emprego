using System.Text.Json;
using ConseguirEmprego.Api.Configuracao;
using ConseguirEmprego.Api.Models;
using Microsoft.Extensions.Options;

namespace ConseguirEmprego.Api.Servicos.Fontes;

/// <summary>
/// Vagas 100% remotas da Himalayas (himalayas.app), pela API pública deles, filtradas pra quem mora no Brasil.
/// Inclui empresas brasileiras e estrangeiras (muitas pagam em dólar e pedem inglês).
/// </summary>
public class HimalayasFonte(HttpClient http, IOptions<BuscaOptions> opcoes, ILogger<HimalayasFonte> log) : IFonteVagas
{
    public string Nome => "Himalayas";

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
                    var url = "https://himalayas.app/jobs/api/search" +
                              $"?q={Uri.EscapeDataString(termo)}&country=Brazil&page={pagina}";
                    var resposta = await http.GetFromJsonAsync<HimalayasResposta>(url, ct);
                    var itens = resposta?.Jobs ?? [];

                    foreach (var item in itens.Where(i => !string.IsNullOrWhiteSpace(i.Guid)))
                    {
                        var vaga = Converter(item);
                        vagas.TryAdd(vaga.IdExterno, vaga);
                    }

                    if (itens.Count < 20) break; // a API devolve 20 por página
                    await Task.Delay(300, ct);
                }
                catch (Exception ex) when (ex is not OperationCanceledException)
                {
                    log.LogWarning(ex, "Falha ao buscar '{Termo}' (página {Pagina}) na Himalayas", termo, pagina);
                    break;
                }
            }
        }

        log.LogInformation("Himalayas: {Total} vagas encontradas", vagas.Count);
        return [.. vagas.Values];
    }

    internal static VagaColetada Converter(HimalayasVaga item)
    {
        var paises = item.LocationRestrictions ?? [];
        var local = paises.Count switch
        {
            0 => "Remoto (qualquer país)",
            1 when paises[0] == "Brazil" => "Remoto (Brasil)",
            _ => "Remoto (vários países, inclui Brasil)",
        };

        return new VagaColetada(
            Fonte: "Himalayas",
            IdExterno: item.Guid,
            Titulo: item.Title.Trim(),
            Empresa: item.CompanyName?.Trim() ?? "",
            Url: item.Guid,
            Descricao: TextoNormalizado.RemoverHtml(item.Description ?? item.Excerpt ?? ""),
            Local: local,
            Modelo: ModeloTrabalho.Remoto,
            Etiquetas: item.Seniority ?? [],
            PublicadaEm: DeUnix(item.PubDate),
            PrazoInscricao: DeUnix(item.ExpiryDate));
    }

    /// <summary>As datas vêm em segundos desde 1970, às vezes como número e às vezes como texto.</summary>
    private static DateTime? DeUnix(JsonElement valor)
    {
        long? segundos = valor.ValueKind switch
        {
            JsonValueKind.Number when valor.TryGetInt64(out var n) => n,
            JsonValueKind.String when long.TryParse(valor.GetString(), out var s) => s,
            _ => null,
        };
        return segundos is { } seg ? DateTimeOffset.FromUnixTimeSeconds(seg).UtcDateTime : null;
    }

    internal record HimalayasResposta(int TotalCount, List<HimalayasVaga>? Jobs);

    internal record HimalayasVaga(
        string Title,
        string? CompanyName,
        string? Description,
        string? Excerpt,
        List<string>? Seniority,
        List<string>? LocationRestrictions,
        JsonElement PubDate,
        JsonElement ExpiryDate,
        string Guid);
}
