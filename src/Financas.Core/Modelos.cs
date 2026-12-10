namespace Financas.Core;

public enum TipoLancamento
{
    Receita = 1,
    Despesa = 2,
}

public sealed class Categoria
{
    public long Id { get; set; }
    public string Nome { get; set; } = string.Empty;
    public TipoLancamento Tipo { get; set; }

    /// <summary>Limite mensal de gastos (só para despesas). Null = sem orçamento definido.</summary>
    public decimal? OrcamentoMensal { get; set; }

    public override string ToString() => Nome;
}

public sealed class Lancamento
{
    public long Id { get; set; }
    public DateTime Data { get; set; }
    public string Descricao { get; set; } = string.Empty;
    public long CategoriaId { get; set; }
    public string CategoriaNome { get; set; } = string.Empty;
    public TipoLancamento Tipo { get; set; }

    /// <summary>
    /// Valor em centavos. Guardar dinheiro como inteiro evita erros de arredondamento
    /// de ponto flutuante (ex.: 0,1 + 0,2 ≠ 0,3 em double).
    /// </summary>
    public long ValorCentavos { get; set; }

    public decimal Valor => ValorCentavos / 100m;

    /// <summary>Valor com sinal: positivo para receitas, negativo para despesas.</summary>
    public decimal ValorComSinal => Tipo == TipoLancamento.Receita ? Valor : -Valor;
}

public sealed record ResumoMensal(int Ano, int Mes, decimal Receitas, decimal Despesas)
{
    public decimal Saldo => Receitas - Despesas;
    public string Rotulo => new DateTime(Ano, Mes, 1).ToString("MMM/yy");
}

public sealed record GastoCategoria(string Categoria, decimal Total, decimal? Orcamento)
{
    public decimal? PercentualDoOrcamento => Orcamento is > 0 ? Math.Round(Total / Orcamento.Value * 100, 1) : null;
    public bool Estourou => Orcamento.HasValue && Total > Orcamento.Value;
}

public sealed class RegraNegocioException : Exception
{
    public RegraNegocioException(string mensagem) : base(mensagem) { }
}
