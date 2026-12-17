using ConseguirEmprego.Api.Configuracao;
using ConseguirEmprego.Api.Models;
using ConseguirEmprego.Api.Servicos;
using Microsoft.Extensions.Options;

namespace ConseguirEmprego.Tests;

public class GeradorMensagemTests
{
    private readonly GeradorMensagem _gerador = new(Options.Create(new PerfilOptions
    {
        Nome = "Fulano de Tal",
        Titulo = "desenvolvedor Full Stack",
        LinkedIn = "https://linkedin.com/in/fulano",
    }));

    [Fact]
    public void Mensagem_cita_empresa_vaga_e_tecnologias()
    {
        var vaga = new Vaga { Empresa = "Acme", Titulo = "Dev .NET Pleno", Tecnologias = ["C#", ".NET", "Angular"] };

        var texto = _gerador.Gerar(vaga);

        Assert.Contains("Olá, pessoal da Acme!", texto);
        Assert.Contains("\"Dev .NET Pleno\"", texto);
        Assert.Contains("C#, .NET e Angular", texto);
        Assert.Contains("https://linkedin.com/in/fulano", texto);
        Assert.DoesNotContain("IA", texto);
    }

    [Fact]
    public void Quando_a_vaga_libera_IA_a_mensagem_fala_disso()
    {
        var vaga = new Vaga { Titulo = "Dev", NivelIA = NivelIA.Libera };

        var texto = _gerador.Gerar(vaga);

        Assert.StartsWith("Olá, pessoal! Tudo bem?", texto);
        Assert.Contains("usa IA no desenvolvimento", texto);
    }
}
