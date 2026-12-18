using System.Text.Json;
using ConseguirEmprego.Api.Models;
using ConseguirEmprego.Api.Servicos;
using ConseguirEmprego.Api.Servicos.Fontes;

namespace ConseguirEmprego.Tests;

public class FontesTests
{
    private static readonly JsonSerializerOptions Web = new(JsonSerializerDefaults.Web);

    [Fact]
    public void Converte_vaga_da_Solides()
    {
        const string json = """
        {
          "id": "968003",
          "title": " Desenvolvedor C# Pleno ",
          "description": "<p>Trabalhe com <strong>C#</strong> &amp; Angular</p><ul><li>Remoto</li></ul>",
          "companyName": "Grupo Fácil",
          "redirectLink": "https://grupofacil.vagas.solides.com.br/vaga/968003",
          "jobType": "remoto",
          "city": { "id": 1, "name": "Belo Horizonte" },
          "state": { "id": 17, "name": "Minas Gerais", "code": "MG" },
          "seniority": [ { "id": 5, "name": "Pleno" } ],
          "createdAt": "2026-12-15",
          "date": { "due": "2027-01-29", "show": false }
        }
        """;
        var item = JsonSerializer.Deserialize<SolidesFonte.SolidesVaga>(json, Web)!;

        var vaga = SolidesFonte.Converter(item);

        Assert.Equal("968003", vaga.IdExterno);
        Assert.Equal("Desenvolvedor C# Pleno", vaga.Titulo);
        Assert.Equal(ModeloTrabalho.Remoto, vaga.Modelo);
        Assert.Equal("Belo Horizonte - MG", vaga.Local);
        Assert.Contains("Pleno", vaga.Etiquetas);
        Assert.Equal(new DateTime(2026, 12, 15), vaga.PublicadaEm);
        Assert.Contains("C# & Angular", vaga.Descricao);
        Assert.DoesNotContain("<", vaga.Descricao);
    }

    [Theory]
    [InlineData("1797512895")]
    [InlineData("1797512895", true)]
    public void Converte_vaga_da_Himalayas_com_data_em_texto_ou_numero(string data, bool comoNumero = false)
    {
        var valorData = comoNumero ? data : $"\"{data}\"";
        var json = $$"""
        {
          "title": "Backend C#/.NET Developer",
          "companyName": "Acme",
          "description": "<p>We are hiring</p>",
          "seniority": ["Mid-level"],
          "locationRestrictions": ["Brazil"],
          "pubDate": {{valorData}},
          "expiryDate": null,
          "guid": "https://himalayas.app/companies/acme/jobs/backend"
        }
        """;
        var item = JsonSerializer.Deserialize<HimalayasFonte.HimalayasVaga>(json, Web)!;

        var vaga = HimalayasFonte.Converter(item);

        Assert.Equal(ModeloTrabalho.Remoto, vaga.Modelo);
        Assert.Equal("Remoto (Brasil)", vaga.Local);
        Assert.Equal(DateTimeOffset.FromUnixTimeSeconds(1797512895).UtcDateTime, vaga.PublicadaEm);
        Assert.Null(vaga.PrazoInscricao);
        Assert.Equal("We are hiring", vaga.Descricao);
    }

    [Fact]
    public void Detecta_vaga_em_ingles()
    {
        const string ingles = "We are looking for a developer with experience in C# and .NET. You will work with our team " +
                              "to build the platform and you are expected to own your work. The role is remote.";
        const string portugues = "Estamos buscando uma pessoa desenvolvedora com experiência em C# e .NET para atuar com o " +
                                 "nosso time na construção da plataforma. Você vai trabalhar de forma remota.";

        Assert.True(TextoNormalizado.EstaEmIngles(ingles));
        Assert.False(TextoNormalizado.EstaEmIngles(portugues));
    }
}
