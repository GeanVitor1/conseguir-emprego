using System.Globalization;
using System.Text;

namespace ConseguirEmprego.Api.Servicos;

public static class TextoNormalizado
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
}
