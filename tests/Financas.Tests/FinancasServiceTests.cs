using Financas.Core;
using Microsoft.Data.Sqlite;
using Xunit;

namespace Financas.Tests;

public sealed class FinancasServiceTests : IDisposable
{
    // Banco em memória compartilhado: fica vivo enquanto esta conexão estiver aberta.
    private readonly SqliteConnection _mantemVivo;
    private readonly FinancasService _s;

    public FinancasServiceTests()
    {
        string cs = $"Data Source=teste-{Guid.NewGuid()};Mode=Memory;Cache=Shared";
        _mantemVivo = new SqliteConnection(cs);
        _mantemVivo.Open();
        var banco = new BancoDeDados(cs);
        banco.Inicializar();
        _s = new FinancasService(banco);
    }

    public void Dispose() => _mantemVivo.Dispose();

    private long Categoria(string nome) => _s.Categorias().Single(c => c.Nome == nome).Id;

    [Fact]
    public void Banco_novo_ja_tem_categorias_padrao()
    {
        Assert.Contains(_s.Categorias(TipoLancamento.Receita), c => c.Nome == "Salário");
        Assert.Equal(900m, _s.Categorias().Single(c => c.Nome == "Alimentação").OrcamentoMensal);
    }

    [Fact]
    public void Adiciona_e_lista_lancamentos_do_periodo()
    {
        _s.Adicionar(new DateTime(2026, 11, 5), "Salário novembro", Categoria("Salário"), 5000m);
        _s.Adicionar(new DateTime(2026, 11, 10), "Mercado", Categoria("Alimentação"), 432.18m);
        _s.Adicionar(new DateTime(2026, 12, 1), "Aluguel", Categoria("Moradia"), 1500m);

        var novembro = _s.Listar(new DateTime(2026, 11, 1), new DateTime(2026, 11, 30));

        Assert.Equal(2, novembro.Count);
        Assert.Equal("Mercado", novembro[0].Descricao); // mais recente primeiro
        Assert.Equal(-432.18m, novembro[0].ValorComSinal);
    }

    [Fact]
    public void Valores_em_centavos_nao_perdem_precisao()
    {
        for (int i = 0; i < 10; i++)
            _s.Adicionar(new DateTime(2026, 11, 1), "Café", Categoria("Alimentação"), 0.10m);

        var resumo = _s.ResumoUltimosMeses(new DateTime(2026, 11, 15), 1).Single();
        Assert.Equal(1.00m, resumo.Despesas);
    }

    [Theory]
    [InlineData("", 10)]
    [InlineData("Teste", 0)]
    [InlineData("Teste", -5)]
    public void Validacoes_de_lancamento(string descricao, int valor)
    {
        Assert.Throws<RegraNegocioException>(() =>
            _s.Adicionar(DateTime.Today, descricao, Categoria("Lazer"), valor));
    }

    [Fact]
    public void Busca_por_descricao_ou_categoria_e_filtro_por_tipo()
    {
        _s.Adicionar(new DateTime(2026, 11, 3), "Uber", Categoria("Transporte"), 25m);
        _s.Adicionar(new DateTime(2026, 11, 4), "Projeto site", Categoria("Freelance"), 800m);
        var ini = new DateTime(2026, 11, 1);
        var fim = new DateTime(2026, 11, 30);

        Assert.Single(_s.Listar(ini, fim, "uber"));
        Assert.Single(_s.Listar(ini, fim, "transp"));
        Assert.Equal("Projeto site", Assert.Single(_s.Listar(ini, fim, tipo: TipoLancamento.Receita)).Descricao);
    }

    [Fact]
    public void Resumo_inclui_meses_sem_movimento()
    {
        _s.Adicionar(new DateTime(2026, 9, 5), "Salário", Categoria("Salário"), 4000m);
        _s.Adicionar(new DateTime(2026, 11, 5), "Salário", Categoria("Salário"), 4000m);
        _s.Adicionar(new DateTime(2026, 11, 7), "Aluguel", Categoria("Moradia"), 1500m);

        var resumo = _s.ResumoUltimosMeses(new DateTime(2026, 11, 20), 3);

        Assert.Equal(3, resumo.Count);
        Assert.Equal(new[] { 9, 10, 11 }, resumo.Select(r => r.Mes));
        Assert.Equal(0m, resumo[1].Receitas);
        Assert.Equal(2500m, resumo[2].Saldo);
    }

    [Fact]
    public void Gastos_por_categoria_indicam_orcamento_estourado()
    {
        _s.Adicionar(new DateTime(2026, 11, 2), "Restaurante", Categoria("Alimentação"), 600m);
        _s.Adicionar(new DateTime(2026, 11, 20), "Mercado", Categoria("Alimentação"), 450m);
        _s.Adicionar(new DateTime(2026, 11, 21), "Cinema", Categoria("Lazer"), 60m);

        var gastos = _s.GastosPorCategoria(2026, 11);
        GastoCategoria alimentacao = gastos.Single(g => g.Categoria == "Alimentação");
        GastoCategoria lazer = gastos.Single(g => g.Categoria == "Lazer");

        Assert.Equal(1050m, alimentacao.Total);
        Assert.True(alimentacao.Estourou);
        Assert.Equal(116.7m, alimentacao.PercentualDoOrcamento);
        Assert.False(lazer.Estourou);
        Assert.Equal(gastos.Max(g => g.Total), gastos[0].Total); // ordenado do maior para o menor
    }

    [Fact]
    public void Orcamento_so_vale_para_despesas()
    {
        _s.DefinirOrcamento(Categoria("Saúde"), 300m);
        Assert.Equal(300m, _s.Categorias().Single(c => c.Nome == "Saúde").OrcamentoMensal);

        Assert.Throws<RegraNegocioException>(() => _s.DefinirOrcamento(Categoria("Salário"), 100m));
    }

    [Fact]
    public void Importa_csv_simples_e_reporta_linhas_com_erro()
    {
        string csv = """
            Data;Descrição;Categoria;Valor
            01/11/2026;Salário;Salário;5.000,00
            03/11/2026;Feira;Alimentação;-123,45
            32/11/2026;Data errada;Lazer;-10,00
            04/11/2026;Categoria inexistente;Viagem;-50,00
            """;

        var (importados, erros) = _s.ImportarCsv(csv);

        Assert.Equal(2, importados);
        Assert.Equal(2, erros.Count);
        Assert.Contains("Linha 4", erros[0]);
        Assert.Equal(-123.45m, _s.Listar(new DateTime(2026, 11, 1), new DateTime(2026, 11, 30), "feira").Single().ValorComSinal);
    }

    [Fact]
    public void Csv_exportado_pode_ser_importado_novamente()
    {
        _s.Adicionar(new DateTime(2026, 11, 5), "Salário", Categoria("Salário"), 5000m);
        _s.Adicionar(new DateTime(2026, 11, 6), "Farmácia", Categoria("Saúde"), 89.90m);
        var periodo = (ini: new DateTime(2026, 11, 1), fim: new DateTime(2026, 11, 30));

        string csv = _s.ExportarCsv(_s.Listar(periodo.ini, periodo.fim));
        var (importados, erros) = _s.ImportarCsv(csv);

        Assert.Empty(erros);
        Assert.Equal(2, importados);
        var todos = _s.Listar(periodo.ini, periodo.fim);
        Assert.Equal(4, todos.Count);
        Assert.Equal(2, todos.Count(l => l.Descricao == "Farmácia" && l.Tipo == TipoLancamento.Despesa));
    }

    [Theory]
    [InlineData("10.005", 1001)]
    [InlineData("0.015", 2)]
    [InlineData("19.99", 1999)]
    public void Converte_para_centavos_arredondando(string valor, long esperado) =>
        Assert.Equal(esperado, FinancasService.ParaCentavos(decimal.Parse(valor, System.Globalization.CultureInfo.InvariantCulture)));
}
