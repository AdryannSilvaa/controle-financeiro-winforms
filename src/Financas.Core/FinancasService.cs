using System.Globalization;
using Dapper;
using Microsoft.Data.Sqlite;

namespace Financas.Core;

/// <summary>Regras de negócio e consultas do controle financeiro (SQL puro com Dapper).</summary>
public sealed class FinancasService
{
    private const string FormatoData = "yyyy-MM-dd";
    private readonly BancoDeDados _banco;

    public FinancasService(BancoDeDados banco) => _banco = banco;

    // Linha bruta lida do banco: a data vem como texto ISO e é convertida manualmente.
    private sealed class LinhaLancamento
    {
        public long Id { get; set; }
        public string Data { get; set; } = string.Empty;
        public string Descricao { get; set; } = string.Empty;
        public long CategoriaId { get; set; }
        public string CategoriaNome { get; set; } = string.Empty;
        public long Tipo { get; set; }
        public long ValorCentavos { get; set; }

        public Lancamento ParaModelo() => new()
        {
            Id = Id,
            Data = DateTime.ParseExact(Data, FormatoData, CultureInfo.InvariantCulture),
            Descricao = Descricao,
            CategoriaId = CategoriaId,
            CategoriaNome = CategoriaNome,
            Tipo = (TipoLancamento)Tipo,
            ValorCentavos = ValorCentavos,
        };
    }

    private const string SelectLancamentos = """
        SELECT l.id AS Id, l.data AS Data, l.descricao AS Descricao, l.categoria_id AS CategoriaId,
               c.nome AS CategoriaNome, c.tipo AS Tipo, l.valor_centavos AS ValorCentavos
        FROM lancamentos l
        JOIN categorias c ON c.id = l.categoria_id
        """;

    // ---------------- Categorias ----------------

    public IReadOnlyList<Categoria> Categorias(TipoLancamento? tipo = null)
    {
        using SqliteConnection c = _banco.Abrir();
        var linhas = c.Query<(long Id, string Nome, long Tipo, long? Orcamento)>(
            "SELECT id, nome, tipo, orcamento_mensal FROM categorias WHERE @tipo IS NULL OR tipo = @tipo ORDER BY nome",
            new { tipo = (long?)tipo });

        return linhas.Select(l => new Categoria
        {
            Id = l.Id,
            Nome = l.Nome,
            Tipo = (TipoLancamento)l.Tipo,
            OrcamentoMensal = l.Orcamento.HasValue ? l.Orcamento.Value / 100m : null,
        }).ToList();
    }

    public void DefinirOrcamento(long categoriaId, decimal? valor)
    {
        if (valor.HasValue && valor.Value <= 0) throw new RegraNegocioException("O orçamento deve ser maior que zero.");
        using SqliteConnection c = _banco.Abrir();
        int linhas = c.Execute(
            "UPDATE categorias SET orcamento_mensal = @valor WHERE id = @id AND tipo = 2",
            new { id = categoriaId, valor = valor.HasValue ? ParaCentavos(valor.Value) : (long?)null });
        if (linhas == 0) throw new RegraNegocioException("Orçamento só pode ser definido para categorias de despesa.");
    }

    // ---------------- Lançamentos ----------------

    public long Adicionar(DateTime data, string descricao, long categoriaId, decimal valor)
    {
        Validar(descricao, valor);
        using SqliteConnection c = _banco.Abrir();
        GarantirCategoria(c, categoriaId);
        return c.ExecuteScalar<long>("""
            INSERT INTO lancamentos (data, descricao, categoria_id, valor_centavos)
            VALUES (@data, @descricao, @categoriaId, @valor);
            SELECT last_insert_rowid();
            """,
            new { data = data.ToString(FormatoData), descricao = descricao.Trim(), categoriaId, valor = ParaCentavos(valor) });
    }

    public void Atualizar(long id, DateTime data, string descricao, long categoriaId, decimal valor)
    {
        Validar(descricao, valor);
        using SqliteConnection c = _banco.Abrir();
        GarantirCategoria(c, categoriaId);
        int linhas = c.Execute("""
            UPDATE lancamentos
               SET data = @data, descricao = @descricao, categoria_id = @categoriaId, valor_centavos = @valor
             WHERE id = @id
            """,
            new { id, data = data.ToString(FormatoData), descricao = descricao.Trim(), categoriaId, valor = ParaCentavos(valor) });
        if (linhas == 0) throw new RegraNegocioException("Lançamento não encontrado.");
    }

    public void Excluir(long id)
    {
        using SqliteConnection c = _banco.Abrir();
        c.Execute("DELETE FROM lancamentos WHERE id = @id", new { id });
    }

    public IReadOnlyList<Lancamento> Listar(DateTime inicio, DateTime fim, string? busca = null, TipoLancamento? tipo = null)
    {
        using SqliteConnection c = _banco.Abrir();
        string sql = SelectLancamentos + """

            WHERE l.data BETWEEN @inicio AND @fim
              AND (@busca IS NULL OR l.descricao LIKE '%' || @busca || '%' OR c.nome LIKE '%' || @busca || '%')
              AND (@tipo IS NULL OR c.tipo = @tipo)
            ORDER BY l.data DESC, l.id DESC
            """;
        return c.Query<LinhaLancamento>(sql, new
        {
            inicio = inicio.ToString(FormatoData),
            fim = fim.ToString(FormatoData),
            busca = string.IsNullOrWhiteSpace(busca) ? null : busca.Trim(),
            tipo = (long?)tipo,
        }).Select(l => l.ParaModelo()).ToList();
    }

    // ---------------- Relatórios ----------------

    /// <summary>Receitas e despesas dos últimos <paramref name="meses"/> meses (inclui meses sem movimento).</summary>
    public IReadOnlyList<ResumoMensal> ResumoUltimosMeses(DateTime referencia, int meses = 6)
    {
        var inicio = new DateTime(referencia.Year, referencia.Month, 1).AddMonths(-(meses - 1));
        var fim = new DateTime(referencia.Year, referencia.Month, 1).AddMonths(1).AddDays(-1);

        using SqliteConnection c = _banco.Abrir();
        var dados = c.Query<(string Mes, long Tipo, long Total)>("""
            SELECT substr(l.data, 1, 7) AS Mes, c.tipo AS Tipo, SUM(l.valor_centavos) AS Total
            FROM lancamentos l
            JOIN categorias c ON c.id = l.categoria_id
            WHERE l.data BETWEEN @inicio AND @fim
            GROUP BY substr(l.data, 1, 7), c.tipo
            """, new { inicio = inicio.ToString(FormatoData), fim = fim.ToString(FormatoData) })
            .ToList();

        var resultado = new List<ResumoMensal>();
        for (int i = 0; i < meses; i++)
        {
            DateTime mes = inicio.AddMonths(i);
            string chave = mes.ToString("yyyy-MM");
            long receitas = dados.Where(d => d.Mes == chave && d.Tipo == (long)TipoLancamento.Receita).Sum(d => d.Total);
            long despesas = dados.Where(d => d.Mes == chave && d.Tipo == (long)TipoLancamento.Despesa).Sum(d => d.Total);
            resultado.Add(new ResumoMensal(mes.Year, mes.Month, receitas / 100m, despesas / 100m));
        }
        return resultado;
    }

    /// <summary>Gastos por categoria no mês, comparados com o orçamento.</summary>
    public IReadOnlyList<GastoCategoria> GastosPorCategoria(int ano, int mes)
    {
        var inicio = new DateTime(ano, mes, 1);
        var fim = inicio.AddMonths(1).AddDays(-1);

        using SqliteConnection c = _banco.Abrir();
        return c.Query<(string Nome, long Total, long? Orcamento)>("""
            SELECT c.nome AS Nome, COALESCE(SUM(l.valor_centavos), 0) AS Total, c.orcamento_mensal AS Orcamento
            FROM categorias c
            LEFT JOIN lancamentos l ON l.categoria_id = c.id AND l.data BETWEEN @inicio AND @fim
            WHERE c.tipo = 2
            GROUP BY c.id, c.nome, c.orcamento_mensal
            HAVING COALESCE(SUM(l.valor_centavos), 0) > 0 OR c.orcamento_mensal IS NOT NULL
            ORDER BY Total DESC
            """, new { inicio = inicio.ToString(FormatoData), fim = fim.ToString(FormatoData) })
            .Select(r => new GastoCategoria(r.Nome, r.Total / 100m, r.Orcamento.HasValue ? r.Orcamento.Value / 100m : null))
            .ToList();
    }

    // ---------------- Importação / exportação CSV ----------------

    /// <summary>Exporta no formato usado pelo Excel em pt-BR: separador ";" e vírgula decimal.</summary>
    public string ExportarCsv(IEnumerable<Lancamento> lancamentos)
    {
        var pt = new CultureInfo("pt-BR");
        var linhas = new List<string> { "Data;Descrição;Categoria;Tipo;Valor" };
        linhas.AddRange(lancamentos.Select(l => string.Join(';',
            l.Data.ToString("dd/MM/yyyy"),
            EscaparCsv(l.Descricao),
            EscaparCsv(l.CategoriaNome),
            l.Tipo,
            l.Valor.ToString("0.00", pt))));
        return string.Join(Environment.NewLine, linhas);
    }

    /// <summary>
    /// Importa linhas "Data;Descrição;Categoria;Valor" (valor negativo = despesa)
    /// ou o próprio formato exportado "Data;Descrição;Categoria;Tipo;Valor".
    /// Retorna quantas linhas foram importadas e a lista de erros por linha.
    /// </summary>
    public (int Importados, IReadOnlyList<string> Erros) ImportarCsv(string conteudo)
    {
        var pt = new CultureInfo("pt-BR");
        var erros = new List<string>();
        int importados = 0;
        var categorias = Categorias();

        string[] linhas = conteudo.Replace("\r\n", "\n").Split('\n', StringSplitOptions.RemoveEmptyEntries);
        for (int i = 0; i < linhas.Length; i++)
        {
            string linha = linhas[i].Trim();
            if (i == 0 && linha.StartsWith("Data", StringComparison.OrdinalIgnoreCase)) continue; // cabeçalho

            string[] campos = linha.Split(';');
            int numero = i + 1;
            try
            {
                if (campos.Length < 4) throw new RegraNegocioException("esperado: Data;Descrição;Categoria;Valor");

                if (!DateTime.TryParseExact(campos[0].Trim(), "dd/MM/yyyy", pt, DateTimeStyles.None, out DateTime data))
                    throw new RegraNegocioException($"data inválida \"{campos[0]}\"");

                if (!decimal.TryParse(campos[^1].Trim(), NumberStyles.Number, pt, out decimal valor) || valor == 0)
                    throw new RegraNegocioException($"valor inválido \"{campos[^1]}\"");

                // Formato exportado tem a coluna Tipo; no formato simples o sinal do valor define o tipo.
                TipoLancamento tipo;
                if (campos.Length >= 5)
                {
                    if (!Enum.TryParse(campos[3].Trim(), ignoreCase: true, out tipo) || !Enum.IsDefined(tipo))
                        throw new RegraNegocioException($"tipo inválido \"{campos[3]}\" (use Receita ou Despesa)");
                }
                else
                {
                    tipo = valor > 0 ? TipoLancamento.Receita : TipoLancamento.Despesa;
                }
                string nomeCategoria = campos[2].Trim();
                Categoria cat = categorias.FirstOrDefault(c =>
                        c.Tipo == tipo && string.Equals(c.Nome, nomeCategoria, StringComparison.OrdinalIgnoreCase))
                    ?? throw new RegraNegocioException($"categoria de {tipo.ToString().ToLower()} \"{nomeCategoria}\" não existe");

                Adicionar(data, campos[1], cat.Id, Math.Abs(valor));
                importados++;
            }
            catch (RegraNegocioException ex)
            {
                erros.Add($"Linha {numero}: {ex.Message}");
            }
        }
        return (importados, erros);
    }

    // ---------------- Auxiliares ----------------

    public static long ParaCentavos(decimal valor) => (long)Math.Round(valor * 100m, MidpointRounding.AwayFromZero);

    private static void Validar(string descricao, decimal valor)
    {
        if (string.IsNullOrWhiteSpace(descricao)) throw new RegraNegocioException("Informe a descrição.");
        if (descricao.Trim().Length > 120) throw new RegraNegocioException("A descrição deve ter no máximo 120 caracteres.");
        if (valor <= 0) throw new RegraNegocioException("O valor deve ser maior que zero.");
        if (valor > 10_000_000) throw new RegraNegocioException("Valor muito alto. Confira o lançamento.");
    }

    private static void GarantirCategoria(SqliteConnection c, long categoriaId)
    {
        if (c.ExecuteScalar<long>("SELECT COUNT(*) FROM categorias WHERE id = @categoriaId", new { categoriaId }) == 0)
            throw new RegraNegocioException("Categoria inválida.");
    }

    private static string EscaparCsv(string texto) =>
        texto.Contains(';') || texto.Contains('"') ? $"\"{texto.Replace("\"", "\"\"")}\"" : texto;
}
