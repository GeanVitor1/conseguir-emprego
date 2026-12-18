# Conseguir Emprego

![CI](../../actions/workflows/ci.yml/badge.svg)

App full stack que busca vagas de **C#/.NET e Angular** automaticamente, dá uma nota de 0 a 100
pra cada uma e destaca as empresas que **usam IA no dia a dia do desenvolvimento** (Copilot,
Cursor, Claude, ChatGPT…).

![Tela do app: lista de vagas com nota, etiquetas de IA e painel de detalhes com mensagem pronta](docs/tela.jpg)

- **Backend:** ASP.NET Core 9 (Web API), Entity Framework Core e SQLite, com testes em xUnit
- **Frontend:** Angular 20 (componentes standalone e signals)
- **CI:** GitHub Actions compila e testa o backend e compila o frontend a cada push

## Destaques técnicos

- **Coleta em segundo plano** com `BackgroundService` + `PeriodicTimer`, e trava (`SemaphoreSlim`)
  pra impedir duas coletas ao mesmo tempo (agendada e manual)
- **Fontes plugáveis**: cada site implementa `IFonteVagas` e usa um `HttpClient` tipado
  (`AddHttpClient<T>`). Uma fonte que falha não derruba as outras.
- **Options pattern**: o perfil, as tecnologias e os pesos ficam no `appsettings.json`, sem precisar recompilar
- **Análise de texto** com normalização de acentos e regex compiladas, que diferencia "Cursor" (o editor
  de IA) de "cursor" (do SQL)
- **Pontuação explicável**: cada ponto vem com o motivo, e a tela mostra tudo
- **Atualização sem perder dados**: a mesma vaga é atualizada a cada coleta, mas o status e as
  anotações do usuário são preservados. Vagas repetidas são descartadas.
- **EF Core 9** com coleções primitivas (`List<string>` salva como JSON no SQLite)
- **Angular moderno**: signals, `@if`/`@for`, `inject()`, proxy de desenvolvimento pra API

## Como funciona

1. **Coleta:** a cada 6 horas (e quando você clica em "Buscar vagas agora") a API busca vagas em:
   - **Gupy**: o portal público de vagas (portal.gupy.io)
   - **GitHub**: os repositórios `backend-br/vagas` e `frontendbr/vagas`, onde cada vaga é uma issue
   - **Sólides**: o portal público de vagas (vagas.solides.com.br)
   - **Himalayas**: vagas 100% remotas abertas pra quem mora no Brasil, pela API pública (himalayas.app).
     Inclui empresas estrangeiras, e as vagas em inglês ganham uma etiqueta "Em inglês".
2. **Filtro:** só guarda vagas que pedem algo central da stack (C#, .NET ou Angular) e que foram
   publicadas nos últimos 30 dias. Se a mesma vaga aparece em dois sites, fica só uma.
3. **Nota de 0 a 100:**

   | Critério | Pontos |
   |---|---|
   | Tecnologias da sua stack que a vaga pede | até +50 |
   | Remoto / híbrido / presencial | +25 / +5 / −10 |
   | Júnior / pleno / não informado | +15 / +10 / +5 |
   | Sênior / estágio / especialista | −10 / −10 / −20 |
   | Time usa IA pra programar / só fala de IA | +10 / +3 |

   Cada vaga mostra o motivo de cada ponto em **"Por que a nota"**.
4. **IA:** são dois níveis.
   - **"Usa IA no trabalho"**: a vaga cita ferramentas (Copilot, Cursor, Claude, ChatGPT, Gemini…) ou fala em
     "uso de IA no dia a dia", "ferramentas de IA", "AI-first" etc.
   - **"Fala de IA"**: menciona IA, mas pode ser só o produto da empresa. Leia a descrição antes de decidir.
5. **Mensagem pronta:** cada vaga já vem com um texto de apresentação adaptado (empresa, tecnologias e IA).
   É só copiar e colar.
6. **Acompanhamento:** marque o status de cada vaga (Quero me candidatar → Candidatura enviada →
   Entrevista) e anote o que quiser.

> O app **não envia candidaturas sozinho**. Robôs de candidatura em massa são bloqueados pela
> Gupy e pelo LinkedIn, e mensagem genérica quase não recebe resposta. Ele faz a parte chata e
> você revisa e envia em poucos minutos.

## Como rodar

Precisa do **.NET 9 SDK** e do **Node 20+**.

```powershell
# Terminal 1: API (http://localhost:5080)
cd backend\ConseguirEmprego.Api
dotnet run --launch-profile http
```

```powershell
# Terminal 2: tela (http://localhost:4200)
cd frontend
npm install   # só na primeira vez
npm start
```

Abra **http://localhost:4200**. Na primeira vez a API já faz uma busca sozinha alguns segundos depois de ligar.

Testes do backend:

```powershell
cd backend
dotnet test
```

## Personalizar

Tudo fica em `backend/ConseguirEmprego.Api/appsettings.json`:

- **`Perfil`**: nome, título, LinkedIn, GitHub e as tecnologias com seus pesos.
  Pra o app considerar uma tecnologia nova (ex.: Azure), adicione uma linha em `Tecnologias`.
- **`Busca.Termos`**: o que pesquisar na Gupy, na Sólides e na Himalayas.
- **`Busca.IdadeMaximaDias`**: ignora vagas mais antigas que isso (padrão: 30).
- **`Busca.RepositoriosGitHub`**: repositórios de vagas no GitHub.
- **`Busca.IntervaloHoras`**: de quanto em quanto tempo buscar.

Se o GitHub começar a limitar as buscas (limite de 60 por hora sem login), crie um token sem
nenhuma permissão em github.com → Settings → Developer settings e coloque-o num arquivo
`backend/ConseguirEmprego.Api/appsettings.Local.json` (que não vai pro Git):

```json
{ "Busca": { "GitHubToken": "seu_token_aqui" } }
```

## Estrutura

```
backend/
  ConseguirEmprego.Api/
    Controllers/       VagasController (listar, detalhar, mudar status), ColetaController
    Servicos/
      Fontes/          GupyFonte, GitHubFonte, SolidesFonte, HimalayasFonte (pra um site novo, implemente IFonteVagas)
      AnalisadorVagas  nota, nível, modelo e detecção de IA
      GeradorMensagem  mensagem de apresentação
      ColetaService    coleta, filtro, remoção de repetidas e gravação; ColetaAgendada roda sozinho
    Models/Vaga.cs
    Data/AppDbContext.cs
  ConseguirEmprego.Tests/   testes do analisador e da mensagem
frontend/
  src/app/           app.ts/html/css (tela), vagas.service.ts (chamadas à API), models.ts
```
