using Microsoft.EntityFrameworkCore;

namespace ConseguirEmprego.Api.Data;

/// <summary>
/// Adiciona colunas novas num banco que já existe, sem apagar suas vagas e anotações.
/// (EnsureCreated só cria o banco do zero; não altera um banco antigo.)
/// </summary>
public static class EsquemaBanco
{
    private static readonly (string Coluna, string Definicao)[] ColunasNovas =
    [
        ("EmIngles", "INTEGER NOT NULL DEFAULT 0"),
    ];

    public static void Atualizar(AppDbContext db)
    {
        var conexao = db.Database.GetDbConnection();
        conexao.Open();
        try
        {
            foreach (var (coluna, definicao) in ColunasNovas)
            {
                using var comando = conexao.CreateCommand();
                comando.CommandText = $"SELECT COUNT(*) FROM pragma_table_info('Vagas') WHERE name = '{coluna}'";
                if (Convert.ToInt64(comando.ExecuteScalar()) == 0)
                {
#pragma warning disable EF1002 // nomes fixos definidos acima, sem entrada do usuário
                    db.Database.ExecuteSqlRaw($"ALTER TABLE Vagas ADD COLUMN {coluna} {definicao}");
#pragma warning restore EF1002
                }
            }
        }
        finally
        {
            conexao.Close();
        }
    }
}
