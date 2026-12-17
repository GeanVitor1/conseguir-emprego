using ConseguirEmprego.Api.Configuracao;
using ConseguirEmprego.Api.Models;
using ConseguirEmprego.Api.Servicos;
using ConseguirEmprego.Api.Servicos.Fontes;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Options;

namespace ConseguirEmprego.Tests;

public class AnalisadorVagasTests
{
    // Usa o appsettings.json de verdade da API, pra testar a mesma configuração que roda no app.
    private static readonly PerfilOptions Perfil = new ConfigurationBuilder()
        .AddJsonFile("appsettings.json")
        .Build()
        .GetSection("Perfil")
        .Get<PerfilOptions>()!;

    private readonly AnalisadorVagas _analisador = new(Options.Create(Perfil));

    private static VagaColetada Vaga(
        string titulo,
        string descricao,
        ModeloTrabalho modelo = ModeloTrabalho.NaoInformado,
        params string[] etiquetas) =>
        new("Teste", "1", titulo, "Empresa X", "https://exemplo.com", descricao, null, modelo, etiquetas, null, null);

    [Fact]
    public void Vaga_remota_junior_com_a_stack_toda_tem_nota_alta()
    {
        var vaga = Vaga("Desenvolvedor Júnior .NET", "Buscamos dev com C#, ASP.NET Core, Angular e SQL Server.",
            ModeloTrabalho.Remoto);

        var r = _analisador.Analisar(vaga);

        Assert.Equal(NivelVaga.Junior, r.Nivel);
        Assert.Equal(ModeloTrabalho.Remoto, r.Modelo);
        Assert.Contains("C#", r.Tecnologias);
        Assert.Contains(".NET", r.Tecnologias);
        Assert.Contains("Angular", r.Tecnologias);
        Assert.True(r.Pontuacao >= 80, $"Nota foi {r.Pontuacao}");
    }

    [Fact]
    public void Vaga_senior_presencial_de_java_tem_nota_baixa_e_nao_pontua_stack()
    {
        var vaga = Vaga("Desenvolvedor Java Sênior", "Spring Boot, Kafka e Docker.", ModeloTrabalho.Presencial);

        var r = _analisador.Analisar(vaga);

        Assert.Equal(NivelVaga.Senior, r.Nivel);
        Assert.True(r.PontosStack < 12, "Só Docker não deveria bastar pra entrar na lista");
        Assert.True(r.Pontuacao < 20, $"Nota foi {r.Pontuacao}");
    }

    [Theory]
    [InlineData("Nosso time usa GitHub Copilot no dia a dia.", "Copilot")]
    [InlineData("Usamos o Cursor e o Claude Code para programar.", "Cursor")]
    [InlineData("Usamos o Cursor e o Claude Code para programar.", "Claude")]
    [InlineData("Incentivamos o uso de ferramentas de IA no desenvolvimento.", "ferramentas de IA")]
    [InlineData("Ambiente AI-first, com agentes ajudando o time.", "desenvolvimento com IA")]
    public void Detecta_vaga_que_libera_IA(string descricao, string termoEsperado)
    {
        var r = _analisador.Analisar(Vaga("Dev .NET", descricao));

        Assert.Equal(NivelIA.Libera, r.NivelIA);
        Assert.Contains(termoEsperado, r.TermosIA);
    }

    [Fact]
    public void Cursor_de_SQL_nao_conta_como_IA()
    {
        var r = _analisador.Analisar(Vaga("Dev .NET", "Experiência com procedures, triggers e uso de cursor no SQL Server."));

        Assert.Equal(NivelIA.NaoMenciona, r.NivelIA);
    }

    [Fact]
    public void Empresa_que_so_vende_produto_de_IA_conta_como_menciona_e_nao_como_libera()
    {
        var r = _analisador.Analisar(Vaga("Dev .NET", "Somos uma empresa de inteligência artificial para varejo."));

        Assert.Equal(NivelIA.Menciona, r.NivelIA);
    }

    [Fact]
    public void Usa_etiquetas_do_GitHub_pra_descobrir_nivel_e_modelo()
    {
        var r = _analisador.Analisar(Vaga("Dev Angular na Empresa X", "Angular e TypeScript.",
            ModeloTrabalho.NaoInformado, "Pleno", "CLT"));

        Assert.Equal(NivelVaga.Pleno, r.Nivel);
    }

    [Fact]
    public void Detecta_remoto_pelo_titulo_quando_a_fonte_nao_informa()
    {
        var r = _analisador.Analisar(Vaga("[Remoto] Dev C# Pleno", "C# e .NET"));

        Assert.Equal(ModeloTrabalho.Remoto, r.Modelo);
    }

    [Theory]
    [InlineData("[Remoto] Desenvolvedor .NET Pleno - Acme Tecnologia", "Acme Tecnologia")]
    [InlineData("[São Paulo] Dev Angular @ Beta Labs", "Beta Labs")]
    [InlineData("Desenvolvedor Full Stack na Gama", "Gama")]
    [InlineData("Vaga de desenvolvedor", "")]
    public void Extrai_nome_da_empresa_do_titulo_do_GitHub(string titulo, string esperado)
    {
        Assert.Equal(esperado, GitHubFonte.ExtrairEmpresa(titulo));
    }
}
