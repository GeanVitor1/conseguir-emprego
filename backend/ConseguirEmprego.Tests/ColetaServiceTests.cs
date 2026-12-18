using ConseguirEmprego.Api.Servicos;

namespace ConseguirEmprego.Tests;

public class ColetaServiceTests
{
    [Theory]
    [InlineData("Stefanini Group", "Desenvolvedor(a) Java/.NET", "Stefanini", "Desenvolvedor(a)  Java/.NET")]
    [InlineData("Hitss Brasil", "Desenvolvedor .NET", "HITSS", "desenvolvedor .net")]
    public void Mesma_vaga_em_sites_diferentes_gera_a_mesma_chave(string empresaA, string tituloA, string empresaB, string tituloB)
    {
        Assert.Equal(ColetaService.Chave(empresaA, tituloA), ColetaService.Chave(empresaB, tituloB));
    }

    [Fact]
    public void Vagas_diferentes_da_mesma_empresa_geram_chaves_diferentes()
    {
        Assert.NotEqual(ColetaService.Chave("Acme", "Dev .NET Pleno"), ColetaService.Chave("Acme", "Dev .NET Sênior"));
    }
}
