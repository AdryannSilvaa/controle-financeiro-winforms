using Dapper;
using Microsoft.Data.Sqlite;

namespace Financas.Core;

/// <summary>Cria a estrutura do banco SQLite e abre conexões.</summary>
public sealed class BancoDeDados
{
    private readonly string _connectionString;

    public BancoDeDados(string connectionString)
    {
        _connectionString = connectionString;
    }

    public static BancoDeDados Arquivo(string caminho) => new($"Data Source={caminho}");

    public SqliteConnection Abrir()
    {
        var conexao = new SqliteConnection(_connectionString);
        conexao.Open();
        conexao.Execute("PRAGMA foreign_keys = ON;");
        return conexao;
    }

    public void Inicializar()
    {
        using SqliteConnection c = Abrir();
        c.Execute("""
            CREATE TABLE IF NOT EXISTS categorias (
                id               INTEGER PRIMARY KEY AUTOINCREMENT,
                nome             TEXT    NOT NULL,
                tipo             INTEGER NOT NULL CHECK (tipo IN (1, 2)),
                orcamento_mensal INTEGER NULL CHECK (orcamento_mensal IS NULL OR orcamento_mensal > 0),
                UNIQUE (nome, tipo)
            );

            CREATE TABLE IF NOT EXISTS lancamentos (
                id             INTEGER PRIMARY KEY AUTOINCREMENT,
                data           TEXT    NOT NULL,
                descricao      TEXT    NOT NULL,
                categoria_id   INTEGER NOT NULL REFERENCES categorias (id),
                valor_centavos INTEGER NOT NULL CHECK (valor_centavos > 0)
            );

            CREATE INDEX IF NOT EXISTS ix_lancamentos_data ON lancamentos (data);
            """);

        long qtd = c.ExecuteScalar<long>("SELECT COUNT(*) FROM categorias");
        if (qtd == 0)
        {
            c.Execute("""
                INSERT INTO categorias (nome, tipo, orcamento_mensal) VALUES
                    ('Salário', 1, NULL),
                    ('Freelance', 1, NULL),
                    ('Moradia', 2, 150000),
                    ('Alimentação', 2, 90000),
                    ('Transporte', 2, 40000),
                    ('Lazer', 2, 30000),
                    ('Saúde', 2, NULL),
                    ('Educação', 2, NULL);
                """);
        }
    }
}
