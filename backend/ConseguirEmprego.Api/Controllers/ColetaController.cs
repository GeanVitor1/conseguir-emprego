using ConseguirEmprego.Api.Servicos;
using Microsoft.AspNetCore.Mvc;

namespace ConseguirEmprego.Api.Controllers;

[ApiController]
[Route("api/coleta")]
public class ColetaController(ColetaService coleta, EstadoColeta estado) : ControllerBase
{
    /// <summary>Busca vagas agora, sem esperar o horário agendado.</summary>
    [HttpPost]
    public async Task<ActionResult<ResultadoColeta>> ColetarAgora(CancellationToken ct)
    {
        var resultado = await coleta.ColetarAsync(ct);
        return resultado is null
            ? Conflict(new { mensagem = "Já existe uma busca em andamento. Aguarde alguns segundos." })
            : resultado;
    }

    [HttpGet]
    public ActionResult<ResultadoColeta> Ultima() => estado.Ultima is { } ultima ? ultima : NoContent();
}
