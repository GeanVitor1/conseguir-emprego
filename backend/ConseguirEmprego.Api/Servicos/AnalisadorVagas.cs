using System.Text.RegularExpressions;
using ConseguirEmprego.Api.Configuracao;
using ConseguirEmprego.Api.Models;
using ConseguirEmprego.Api.Servicos.Fontes;
using Microsoft.Extensions.Options;

namespace ConseguirEmprego.Api.Servicos;

public record ResultadoAnalise(
    ModeloTrabalho Modelo,
    NivelVaga Nivel,
    NivelIA NivelIA,
    List<string> TermosIA,
    List<string> Tecnologias,
    List<string> Motivos,
    int Pontuacao,
    int PontosStack,
    bool EmIngles);

/// <summary>
/// Lê a vaga e decide: combina com a sua stack? É remota? Qual o nível? Libera IA?
/// No fim dá uma nota de 0 a 100 e explica de onde veio cada ponto ("Motivos").
/// </summary>
public class AnalisadorVagas
{
    private const int MaximoPontosTecnologia = 50;

    private readonly List<(string Nome, Regex Padrao, int Peso)> _tecnologias;

    // Sinais de que o time USA ferramentas de IA pra programar (o que você procura).
    private static readonly (string Rotulo, Regex Padrao)[] SinaisIAForte =
    [
        ("Copilot", Criar(@"copilot")),
        ("Claude", Criar(@"\bclaude\b")),
        ("ChatGPT", Criar(@"chat\s?gpt")),
        ("Gemini", Criar(@"\bgemini\b")),
        ("Windsurf", Criar(@"\bwindsurf\b")),
        ("Codex", Criar(@"\bcodex\b")),
        ("ferramentas de IA", Criar(@"ferramentas (de|com) (ia|inteligencia artificial)|ai tools")),
        ("assistentes de IA", Criar(@"assistentes? (de|com) (ia|codigo|programacao)|ai (coding )?assistants?")),
        ("desenvolvimento com IA", Criar(@"ai[- ](assisted|first|native|powered development)|assistid[oa] por ia|desenvolvimento (com|assistido por) ia")),
        ("uso de IA no dia a dia", Criar(@"(uso|usar|utilizar|utilizacao|utilizamos|usamos) (de |intensivo de |ativo de )?(ferramentas de )?ia\b|ia (no|para o|para) (dia a dia|desenvolvimento|codigo|programar)")),
        ("engenharia de prompt", Criar(@"engenharia de prompts?|prompt engineering")),
    ];

    // "Cursor" (o editor) só conta com C maiúsculo, pra não confundir com cursor de SQL.
    private static readonly Regex CursorEditor = new(@"\bCursor\b", RegexOptions.Compiled);

    // Sinais de que a vaga fala de IA de forma geral (pode ser só o produto da empresa).
    private static readonly (string Rotulo, Regex Padrao)[] SinaisIAFraco =
    [
        ("IA", Criar(@"\bia\b|inteligencia artificial|\bai\b")),
        ("IA generativa", Criar(@"ia generativa|genai|generative ai")),
        ("LLM", Criar(@"\bllms?\b")),
    ];

    private static readonly Regex Estagio = Criar(@"estagi");
    private static readonly Regex Junior = Criar(@"\b(junior|jr)\b|entry[- ]level");
    private static readonly Regex Pleno = Criar(@"\b(pleno|pl|mid[- ]level)\b");
    private static readonly Regex Senior = Criar(@"\b(senior|sr)\b");
    private static readonly Regex Especialista = Criar(@"especialista|tech lead|lider tecnico|\bstaff\b|\bprincipal\b|arquitet");
    private static readonly Regex Remoto = Criar(@"remot[oa]|\bremote\b|home ?office|anywhere");
    private static readonly Regex Hibrido = Criar(@"hibrid[oa]|\bhybrid\b");
    private static readonly Regex Presencial = Criar(@"presencial|on[- ]?site");

    public AnalisadorVagas(IOptions<PerfilOptions> perfil)
    {
        _tecnologias = perfil.Value.Tecnologias
            .Select(t => (t.Nome, Criar(t.Padrao), t.Peso))
            .ToList();
    }

    public ResultadoAnalise Analisar(VagaColetada vaga)
    {
        var textoOriginal = $"{vaga.Titulo}\n{vaga.Descricao}";
        var texto = TextoNormalizado.Normalizar(textoOriginal);
        var tituloEEtiquetas = TextoNormalizado.Normalizar($"{vaga.Titulo} {string.Join(' ', vaga.Etiquetas)}");
        var motivos = new List<string>();
        var pontos = 0;

        // 1) Sua stack
        var tecnologias = new List<string>();
        var pontosTec = 0;
        foreach (var (nome, padrao, peso) in _tecnologias)
        {
            if (!padrao.IsMatch(texto)) continue;
            tecnologias.Add(nome);
            pontosTec += peso;
        }
        pontosTec = Math.Min(pontosTec, MaximoPontosTecnologia);
        if (tecnologias.Count > 0)
        {
            pontos += pontosTec;
            motivos.Add($"+{pontosTec} pede {string.Join(", ", tecnologias)}");
        }
        else
        {
            motivos.Add("0 não pede nenhuma tecnologia da sua stack");
        }

        // 2) Remoto, híbrido ou presencial
        var modelo = vaga.Modelo != ModeloTrabalho.NaoInformado ? vaga.Modelo : DetectarModelo(tituloEEtiquetas);
        (int p, string m) = modelo switch
        {
            ModeloTrabalho.Remoto => (25, "remoto"),
            ModeloTrabalho.Hibrido => (5, "híbrido (precisa ir ao escritório às vezes)"),
            ModeloTrabalho.Presencial => (-10, "presencial"),
            _ => (0, "modelo de trabalho não informado"),
        };
        pontos += p;
        motivos.Add($"{Sinal(p)} {m}");

        // 3) Nível
        var nivel = DetectarNivel(tituloEEtiquetas);
        (p, m) = nivel switch
        {
            NivelVaga.Junior => (15, "vaga júnior"),
            NivelVaga.Pleno => (10, "vaga pleno"),
            NivelVaga.Estagio => (-10, "estágio (salário costuma ser menor)"),
            NivelVaga.Senior => (-10, "vaga sênior (pedem mais experiência)"),
            NivelVaga.Especialista => (-20, "vaga de especialista/liderança"),
            _ => (5, "nível não informado (vale tentar)"),
        };
        pontos += p;
        motivos.Add($"{Sinal(p)} {m}");

        // 4) IA
        var termosIA = SinaisIAForte.Where(s => s.Padrao.IsMatch(texto)).Select(s => s.Rotulo).ToList();
        if (CursorEditor.IsMatch(textoOriginal)) termosIA.Insert(0, "Cursor");

        NivelIA nivelIA;
        if (termosIA.Count > 0)
        {
            nivelIA = NivelIA.Libera;
            pontos += 10;
            motivos.Add($"+10 usa IA no trabalho ({string.Join(", ", termosIA)})");
        }
        else
        {
            termosIA = SinaisIAFraco.Where(s => s.Padrao.IsMatch(texto)).Select(s => s.Rotulo).ToList();
            nivelIA = termosIA.Count > 0 ? NivelIA.Menciona : NivelIA.NaoMenciona;
            if (nivelIA == NivelIA.Menciona)
            {
                pontos += 3;
                motivos.Add($"+3 fala de IA ({string.Join(", ", termosIA)}), mas não diz se o time usa pra programar");
            }
        }

        // 5) Idioma (não tira pontos, só avisa)
        var emIngles = TextoNormalizado.EstaEmIngles(textoOriginal);
        if (emIngles) motivos.Add("0 vaga em inglês (costuma pagar mais, mas a entrevista é em inglês)");

        return new ResultadoAnalise(modelo, nivel, nivelIA, termosIA, tecnologias, motivos, Math.Clamp(pontos, 0, 100),
            pontosTec, emIngles);
    }

    private static ModeloTrabalho DetectarModelo(string texto)
    {
        if (Remoto.IsMatch(texto)) return ModeloTrabalho.Remoto;
        if (Hibrido.IsMatch(texto)) return ModeloTrabalho.Hibrido;
        if (Presencial.IsMatch(texto)) return ModeloTrabalho.Presencial;
        return ModeloTrabalho.NaoInformado;
    }

    private static NivelVaga DetectarNivel(string texto)
    {
        if (Estagio.IsMatch(texto)) return NivelVaga.Estagio;
        if (Especialista.IsMatch(texto)) return NivelVaga.Especialista;
        if (Senior.IsMatch(texto)) return NivelVaga.Senior;
        if (Pleno.IsMatch(texto)) return NivelVaga.Pleno;
        if (Junior.IsMatch(texto)) return NivelVaga.Junior;
        return NivelVaga.NaoInformado;
    }

    private static string Sinal(int pontos) => pontos > 0 ? $"+{pontos}" : pontos.ToString();

    private static Regex Criar(string padrao) => new(padrao, RegexOptions.Compiled | RegexOptions.CultureInvariant);
}
