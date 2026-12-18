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
    int Antigas,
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
            int encontradas = 0, novas = 0, atualizadas = 0, foraDaStack = 0, repetidas = 0, antigas = 0;
            var limiteIdade = DateTime.UtcNow.AddDays(-Math.Max(1, opcoes.Value.IdadeMaximaDias));

            // A mesma vaga pode aparecer com IDs diferentes (uma por cidade) ou em mais de um site
            // (ex.: Gupy e Himalayas). Pela empresa + título, guardamos só a primeira.
            var todas = await db.Vagas.ToListAsync(ct);
            todas = RemoverRepetidasDoBanco(todas);
            var chavesNoBanco = todas
                .GroupBy(Chave)
                .ToDictionary(g => g.Key, g => (g.First().Fonte, g.First().IdExterno));
            var vistas = new HashSet<string>();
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
                var existentes = todas
                    .Where(v => v.Fonte == fonte.Nome)
                    .ToDictionary(v => v.IdExterno);

                foreach (var coletada in coletadas)
                {
                    var chave = Chave(coletada.Empresa, coletada.Titulo);
                    var repetida = !vistas.Add(chave) ||
                        (chavesNoBanco.TryGetValue(chave, out var noBanco) && noBanco != (coletada.Fonte, coletada.IdExterno));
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

                    // Vaga nova mas publicada há muito tempo: provavelmente já foi preenchida.
                    // (Se ela já está no banco, continua sendo atualizada pra não perder seu status.)
                    if (vaga is null && coletada.PublicadaEm is { } publicada && publicada < limiteIdade)
                    {
                        antigas++;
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

            var resultado = new ResultadoColeta(inicio, DateTime.UtcNow, encontradas, novas, atualizadas, foraDaStack, repetidas, antigas, erros);
            estado.Ultima = resultado;
            log.LogInformation("Coleta concluída: {Novas} novas, {Atualizadas} atualizadas, {Fora} fora da stack, {Antigas} antigas",
                novas, atualizadas, foraDaStack, antigas);
            return resultado;
        }
        finally
        {
            estado.Trava.Release();
        }
    }

    private static string Chave(Vaga v) => Chave(v.Empresa, v.Titulo);

    /// <summary>
    /// Apaga do banco cópias da mesma vaga que ainda estão como "Nova". Fica a que você já marcou
    /// (se tiver) ou a mais antiga no banco.
    /// </summary>
    private List<Vaga> RemoverRepetidasDoBanco(List<Vaga> todas)
    {
        var remover = todas
            .GroupBy(Chave)
            .Where(g => g.Count() > 1)
            .SelectMany(g => g
                .OrderByDescending(v => v.Status != StatusVaga.Nova)
                .ThenBy(v => v.Id)
                .Skip(1)
                .Where(v => v.Status == StatusVaga.Nova && string.IsNullOrEmpty(v.Observacoes)))
            .ToList();

        if (remover.Count == 0) return todas;
        db.Vagas.RemoveRange(remover);
        log.LogInformation("Removendo {Total} vagas repetidas do banco", remover.Count);
        return todas.Except(remover).ToList();
    }

    /// <summary>
    /// Identifica a "mesma vaga" pelo título + primeira palavra da empresa, porque cada site escreve o nome
    /// de um jeito ("Stefanini" e "Stefanini Group").
    /// </summary>
    internal static string Chave(string empresa, string titulo)
    {
        var primeiraPalavra = TextoNormalizado.Normalizar(empresa).Split(' ', StringSplitOptions.RemoveEmptyEntries)
            .FirstOrDefault() ?? "";
        var tituloLimpo = string.Join(' ', TextoNormalizado.Normalizar(titulo).Split(' ', StringSplitOptions.RemoveEmptyEntries));
        return $"{primeiraPalavra}|{tituloLimpo}";
    }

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
        vaga.EmIngles = a.EmIngles;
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
