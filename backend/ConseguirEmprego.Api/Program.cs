using System.Text.Json.Serialization;
using ConseguirEmprego.Api.Configuracao;
using ConseguirEmprego.Api.Data;
using ConseguirEmprego.Api.Servicos;
using ConseguirEmprego.Api.Servicos.Fontes;
using Microsoft.EntityFrameworkCore;

var builder = WebApplication.CreateBuilder(args);

// Configurações só suas (ex.: token do GitHub) ficam aqui e não vão pro Git.
builder.Configuration.AddJsonFile("appsettings.Local.json", optional: true, reloadOnChange: true);

builder.Services
    .AddControllers()
    .AddJsonOptions(o => o.JsonSerializerOptions.Converters.Add(new JsonStringEnumConverter()));
builder.Services.AddOpenApi();

builder.Services.Configure<PerfilOptions>(builder.Configuration.GetSection("Perfil"));
builder.Services.Configure<BuscaOptions>(builder.Configuration.GetSection("Busca"));

builder.Services.AddDbContext<AppDbContext>(o =>
    o.UseSqlite(builder.Configuration.GetConnectionString("Banco") ?? "Data Source=vagas.db"));

// Fontes de vagas: pra adicionar um site novo, crie uma classe que implementa IFonteVagas e registre aqui.
static void ConfigurarHttp(HttpClient c)
{
    c.DefaultRequestHeaders.UserAgent.ParseAdd("ConseguirEmprego/1.0");
    c.Timeout = TimeSpan.FromSeconds(30);
}
builder.Services.AddHttpClient<GupyFonte>(ConfigurarHttp);
builder.Services.AddHttpClient<GitHubFonte>(ConfigurarHttp);
builder.Services.AddHttpClient<SolidesFonte>(ConfigurarHttp);
builder.Services.AddHttpClient<HimalayasFonte>(ConfigurarHttp);
// A ordem importa: se a mesma vaga estiver em dois sites, fica a da fonte registrada primeiro.
builder.Services.AddTransient<IFonteVagas>(sp => sp.GetRequiredService<GupyFonte>());
builder.Services.AddTransient<IFonteVagas>(sp => sp.GetRequiredService<GitHubFonte>());
builder.Services.AddTransient<IFonteVagas>(sp => sp.GetRequiredService<SolidesFonte>());
builder.Services.AddTransient<IFonteVagas>(sp => sp.GetRequiredService<HimalayasFonte>());

builder.Services.AddSingleton<AnalisadorVagas>();
builder.Services.AddSingleton<GeradorMensagem>();
builder.Services.AddSingleton<EstadoColeta>();
builder.Services.AddScoped<ColetaService>();
builder.Services.AddHostedService<ColetaAgendada>();

var app = builder.Build();

using (var scope = app.Services.CreateScope())
{
    var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
    db.Database.EnsureCreated();
    EsquemaBanco.Atualizar(db);
}

if (app.Environment.IsDevelopment())
{
    app.MapOpenApi();
}

app.MapControllers();

app.Run();

public partial class Program;
