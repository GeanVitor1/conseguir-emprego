using System.Globalization;
using System.Net;
using System.Text;
using System.Text.RegularExpressions;

namespace ConseguirEmprego.Api.Servicos;

public static partial class TextoNormalizado
{
    /// <summary>Tira acentos e deixa tudo minúsculo, pra "Sênior" e "senior" serem iguais.</summary>
    public static string Normalizar(string texto)
    {
        var decomposto = texto.Normalize(NormalizationForm.FormD);
        var sb = new StringBuilder(decomposto.Length);
        foreach (var c in decomposto)
        {
            if (CharUnicodeInfo.GetUnicodeCategory(c) != UnicodeCategory.NonSpacingMark)
                sb.Append(char.ToLowerInvariant(c));
        }
        return sb.ToString().Normalize(NormalizationForm.FormC);
    }

    /// <summary>Transforma a descrição em HTML de alguns sites em texto simples, mantendo as quebras de linha.</summary>
    public static string RemoverHtml(string html)
    {
        if (string.IsNullOrWhiteSpace(html)) return "";

        var texto = QuebraDeLinha().Replace(html, "\n");
        texto = ItemDeLista().Replace(texto, "\n• ");
        texto = Tags().Replace(texto, "");
        texto = WebUtility.HtmlDecode(texto).Replace(' ', ' ');
        texto = EspacosNoFimDaLinha().Replace(texto, "\n");
        texto = LinhasEmBranco().Replace(texto, "\n\n");
        return texto.Trim();
    }

    private static readonly HashSet<string> PalavrasIngles =
        ["the", "and", "you", "with", "our", "will", "are", "we", "your", "of", "to", "for", "is", "experience"];

    private static readonly HashSet<string> PalavrasPortugues =
        ["de", "que", "com", "para", "voce", "uma", "nos", "sua", "em", "experiencia", "nosso", "nossa", "e", "da", "do"];

    /// <summary>Conta palavras comuns de cada idioma pra saber se a vaga está escrita em inglês.</summary>
    public static bool EstaEmIngles(string texto)
    {
        int ingles = 0, portugues = 0;
        foreach (Match palavra in Palavras().Matches(Normalizar(texto)))
        {
            if (PalavrasIngles.Contains(palavra.Value)) ingles++;
            else if (PalavrasPortugues.Contains(palavra.Value)) portugues++;
        }
        return ingles >= 8 && ingles > portugues * 1.5;
    }

    [GeneratedRegex(@"<\s*(br|/p|/div|/h[1-6]|/ul|/ol)\s*/?>", RegexOptions.IgnoreCase)]
    private static partial Regex QuebraDeLinha();

    [GeneratedRegex(@"<\s*li[^>]*>", RegexOptions.IgnoreCase)]
    private static partial Regex ItemDeLista();

    [GeneratedRegex(@"<[^>]+>")]
    private static partial Regex Tags();

    [GeneratedRegex(@"[ \t]+\n")]
    private static partial Regex EspacosNoFimDaLinha();

    [GeneratedRegex(@"\n{3,}")]
    private static partial Regex LinhasEmBranco();

    [GeneratedRegex(@"[a-z]+")]
    private static partial Regex Palavras();
}
