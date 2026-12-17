using System.Text;
using ConseguirEmprego.Api.Configuracao;
using ConseguirEmprego.Api.Models;
using Microsoft.Extensions.Options;

namespace ConseguirEmprego.Api.Servicos;

/// <summary>Monta uma mensagem de apresentação pronta pra colar, adaptada a cada vaga.</summary>
public class GeradorMensagem(IOptions<PerfilOptions> perfilOptions)
{
    public string Gerar(Vaga vaga)
    {
        var perfil = perfilOptions.Value;
        var sb = new StringBuilder();

        sb.AppendLine(string.IsNullOrWhiteSpace(vaga.Empresa)
            ? "Olá, pessoal! Tudo bem?"
            : $"Olá, pessoal da {vaga.Empresa}! Tudo bem?");
        sb.AppendLine();

        sb.Append($"Me chamo {perfil.Nome}, {perfil.Titulo}. ");
        sb.Append($"Vi a vaga \"{vaga.Titulo}\" e me interessei bastante");
        if (vaga.Tecnologias.Count > 0)
            sb.Append($", porque ela pede {Juntar(vaga.Tecnologias)}, tecnologias que uso no meu trabalho atual");
        sb.AppendLine(" desenvolvendo sistemas corporativos: APIs REST, telas em Angular, banco SQL Server e integrações entre sistemas.");
        sb.AppendLine();

        if (vaga.NivelIA == NivelIA.Libera)
        {
            sb.AppendLine("Também gostei de ver que o time usa IA no desenvolvimento. Já trabalho assim no dia a dia: " +
                          "uso IA para acelerar entregas, revisar código e escrever testes, sempre revisando o que vai para produção.");
            sb.AppendLine();
        }

        var links = new List<string>();
        if (!string.IsNullOrWhiteSpace(perfil.GitHub)) links.Add($"meus projetos estão no GitHub ({perfil.GitHub})");
        if (!string.IsNullOrWhiteSpace(perfil.LinkedIn)) links.Add($"meu LinkedIn é {perfil.LinkedIn}");
        if (links.Count > 0) sb.AppendLine($"{Capitalizar(Juntar(links))}.");

        sb.AppendLine("Fico à disposição para conversar!");
        sb.AppendLine();
        sb.AppendLine("Abraços,");
        sb.Append(perfil.Nome);

        return sb.ToString();
    }

    private static string Juntar(IReadOnlyList<string> itens) => itens.Count switch
    {
        0 => "",
        1 => itens[0],
        _ => $"{string.Join(", ", itens.Take(itens.Count - 1))} e {itens[^1]}",
    };

    private static string Capitalizar(string s) => s.Length == 0 ? s : char.ToUpper(s[0]) + s[1..];
}
