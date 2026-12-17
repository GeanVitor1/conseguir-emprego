using ConseguirEmprego.Api.Data;
using ConseguirEmprego.Api.Models;
using ConseguirEmprego.Api.Servicos.Fontes;
using ConseguirEmprego.Api.Configuracao;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;

namespace ConseguirEmprego.Api.Servicos;

public record ResultadoColeta(
    DateTime Inicio,
    DateTime Fim,
    int Encontradas,
    int Novas,
    int Atualizadas,
    int ForaDaStack,
    int Repetidas,
    List<string> Erros);

/// <summary>Guarda o resultado da última coleta e impede duas coletas ao mesmo tempo.</summary>
public class EstadoColeta
{
    public SemaphoreSlim Trava { get; } = new(1, 1);
    public ResultadoColeta? Ultima { get; set; }
    public bool EmAndamento => Trava.CurrentCount == 0;
}

/// <summary>Busca vagas em todas as fontes, analisa e salva no banco (sem perder o status que você marcou).</summary>
public class ColetaService(
    AppDbContext db,
    IEnumerable<IFonteVagas> fontes,
    AnalisadorVagas analisador,
    EstadoColeta estado,
    IOptions<BuscaOptions> opcoes,
    ILogger<ColetaService> log)
{
    public async Task<ResultadoColeta?> ColetarAsync(CancellationToken ct)
    {
        if (!await estado.Trava.WaitAsync(0, ct))
        {
            log.LogInformation("Já existe uma coleta em andamento");
            return null;
        }

        try
        {
            var inicio = DateTime.UtcNow;
            int encontradas = 0, novas = 0, atualizadas = 0, foraDaStack = 0, repetidas = 0;
            var erros = new List<string>();

            foreach (var fonte in fontes)
            {
                IReadOnlyList<VagaColetada> coletadas;
                try
                {
                    coletadas = await fonte.ColetarAsync(ct);
                }
                catch (Exception ex) when (ex is not OperationCanceledException)
                {
                    log.LogError(ex, "Erro na fonte {Fonte}", fonte.Nome);
                    erros.Add($"{fonte.Nome}: {ex.Message}");
                    continue;
                }

                encontradas += coletadas.Count;
                var existentes = await db.Vagas
                    .Where(v => v.Fonte == fonte.Nome)
                    .ToDictionaryAsync(v => v.IdExterno, ct);

                // A mesma vaga às vezes aparece com IDs diferentes (ex.: uma por cidade). Guardamos só uma.
                var chavesNoBanco = existentes.Values
                    .GroupBy(Chave)
                    .ToDictionary(g => g.Key, g => g.First().IdExterno);
                var vistas = new HashSet<string>();

                foreach (var coletada in coletadas)
                {
                    var chave = Chave(coletada.Empresa, coletada.Titulo);
                    var repetida = !vistas.Add(chave) ||
                        (chavesNoBanco.TryGetValue(chave, out var idNoBanco) && idNoBanco != coletada.IdExterno);
                    if (repetida)
                    {
                        repetidas++;
                        continue;
                    }

                    var analise = analisador.Analisar(coletada);
                    existentes.TryGetValue(coletada.IdExterno, out var vaga);

                    // Só guarda vagas que pedem algo central da sua stack (ex.: C#, .NET ou Angular),
                    // pra não encher a lista de vagas de Java/PHP que só citam "Docker".
                    if (analise.PontosStack < opcoes.Value.PontosMinimosStack)
                    {
                        foraDaStack++;
                        continue;
                    }

                    if (vaga is null)
                    {
                        vaga = new Vaga { Fonte = coletada.Fonte, IdExterno = coletada.IdExterno };
                        db.Vagas.Add(vaga);
                        existentes[coletada.IdExterno] = vaga;
                        novas++;
                    }
                    else
                    {
                        atualizadas++;
                    }

                    Aplicar(vaga, coletada, analise);
                }

                await db.SaveChangesAsync(ct);
            }

            var resultado = new ResultadoColeta(inicio, DateTime.UtcNow, encontradas, novas, atualizadas, foraDaStack, repetidas, erros);
            estado.Ultima = resultado;
            log.LogInformation("Coleta concluída: {Novas} novas, {Atualizadas} atualizadas, {Fora} fora da stack",
                novas, atualizadas, foraDaStack);
            return resultado;
        }
        finally
        {
            estado.Trava.Release();
        }
    }

    private static string Chave(Vaga v) => Chave(v.Empresa, v.Titulo);

    private static string Chave(string empresa, string titulo) =>
        $"{TextoNormalizado.Normalizar(empresa).Trim()}|{TextoNormalizado.Normalizar(titulo).Trim()}";

    private static void Aplicar(Vaga vaga, VagaColetada c, ResultadoAnalise a)
    {
        vaga.Titulo = c.Titulo;
        vaga.Empresa = c.Empresa;
        vaga.Url = c.Url;
        vaga.Descricao = c.Descricao;
        vaga.Local = c.Local;
        vaga.PublicadaEm = c.PublicadaEm;
        vaga.PrazoInscricao = c.PrazoInscricao;
        vaga.ColetadaEm = DateTime.UtcNow;
        vaga.Modelo = a.Modelo;
        vaga.Nivel = a.Nivel;
        vaga.NivelIA = a.NivelIA;
        vaga.TermosIA = a.TermosIA;
        vaga.Tecnologias = a.Tecnologias;
        vaga.Motivos = a.Motivos;
        vaga.Pontuacao = a.Pontuacao;
    }
}

/// <summary>Roda a coleta sozinho quando a API liga e depois a cada X horas.</summary>
public class ColetaAgendada(IServiceScopeFactory scopes, IConfiguration config, ILogger<ColetaAgendada> log) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        var horas = Math.Max(1, config.GetValue("Busca:IntervaloHoras", 6));
        await Task.Delay(TimeSpan.FromSeconds(3), stoppingToken);

        using var timer = new PeriodicTimer(TimeSpan.FromHours(horas));
        do
        {
            try
            {
                using var scope = scopes.CreateScope();
                await scope.ServiceProvider.GetRequiredService<ColetaService>().ColetarAsync(stoppingToken);
            }
            catch (Exception ex) when (ex is not OperationCanceledException)
            {
                log.LogError(ex, "Erro na coleta agendada");
            }
        } while (await timer.WaitForNextTickAsync(stoppingToken));
    }
}
