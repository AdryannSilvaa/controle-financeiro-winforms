using System.Text;
using Financas.Core;

namespace Financas.WinForms;

/// <summary>Tela principal: lançamentos do mês, totais, gráfico e orçamento por categoria.</summary>
public sealed class FormPrincipal : Form
{
    private readonly FinancasService _servico;
    private DateTime _mes = new(DateTime.Today.Year, DateTime.Today.Month, 1);
    private List<Lancamento> _lancamentos = new();

    private readonly Label _rotuloMes = new() { AutoSize = true, Font = new Font("Segoe UI", 12f, FontStyle.Bold), Margin = new Padding(8, 6, 8, 0) };
    private readonly TextBox _busca = new() { Width = 200, PlaceholderText = "Buscar descrição ou categoria" };
    private readonly ComboBox _filtroTipo = new() { DropDownStyle = ComboBoxStyle.DropDownList, Width = 110 };
    private readonly Label _receitas = CriarCartao(Color.FromArgb(46, 160, 67));
    private readonly Label _despesas = CriarCartao(Color.FromArgb(218, 54, 51));
    private readonly Label _saldo = CriarCartao(Color.FromArgb(30, 102, 245));
    private readonly DataGridView _grade = new();
    private readonly GraficoBarras _grafico = new() { Dock = DockStyle.Fill };
    private readonly ListView _orcamentos = new() { Dock = DockStyle.Fill, View = View.Details, FullRowSelect = true, HeaderStyle = ColumnHeaderStyle.Nonclickable };

    public FormPrincipal(FinancasService servico)
    {
        _servico = servico;
        Text = "Controle Financeiro";
        Width = 1200;
        Height = 760;
        MinimumSize = new Size(980, 620);
        StartPosition = FormStartPosition.CenterScreen;
        Font = new Font("Segoe UI", 9.5f);
        BackColor = Color.FromArgb(244, 245, 247);

        MontarTela();
        Recarregar();
    }

    // ------------------------------------------------------------------ layout

    private static Label CriarCartao(Color cor) => new()
    {
        AutoSize = false,
        Size = new Size(190, 56),
        BackColor = Color.White,
        ForeColor = cor,
        Font = new Font("Segoe UI", 12f, FontStyle.Bold),
        TextAlign = ContentAlignment.MiddleCenter,
        Margin = new Padding(0, 0, 12, 0),
    };

    private void MontarTela()
    {
        // Barra superior
        var barra = new FlowLayoutPanel { Dock = DockStyle.Top, Height = 44, Padding = new Padding(8), WrapContents = false };
        var anterior = new Button { Text = "◀", Width = 36 };
        var proximo = new Button { Text = "▶", Width = 36 };
        anterior.Click += (_, _) => { _mes = _mes.AddMonths(-1); Recarregar(); };
        proximo.Click += (_, _) => { _mes = _mes.AddMonths(1); Recarregar(); };

        _filtroTipo.Items.AddRange(new object[] { "Todos", TipoLancamento.Receita, TipoLancamento.Despesa });
        _filtroTipo.SelectedIndex = 0;
        _filtroTipo.SelectedIndexChanged += (_, _) => Recarregar();
        _busca.TextChanged += (_, _) => Recarregar();

        Button Botao(string texto, Action acao)
        {
            var b = new Button { Text = texto, AutoSize = true, Margin = new Padding(4, 0, 0, 0) };
            b.Click += (_, _) => acao();
            return b;
        }

        barra.Controls.AddRange(new Control[]
        {
            anterior, _rotuloMes, proximo,
            new Label { Width = 16 }, _busca, _filtroTipo,
            new Label { Width = 16 },
            Botao("➕ Novo", Novo), Botao("✏️ Editar", Editar), Botao("🗑️ Excluir", Excluir),
            Botao("📥 Importar CSV", ImportarCsv), Botao("📤 Exportar CSV", ExportarCsv),
        });

        // Cartões de totais
        var cartoes = new FlowLayoutPanel { Dock = DockStyle.Top, Height = 72, Padding = new Padding(12, 8, 12, 8) };
        cartoes.Controls.AddRange(new Control[] { _receitas, _despesas, _saldo });

        // Grade de lançamentos
        _grade.Dock = DockStyle.Fill;
        _grade.ReadOnly = true;
        _grade.AllowUserToAddRows = false;
        _grade.AllowUserToDeleteRows = false;
        _grade.SelectionMode = DataGridViewSelectionMode.FullRowSelect;
        _grade.MultiSelect = false;
        _grade.RowHeadersVisible = false;
        _grade.AutoGenerateColumns = false;
        _grade.BackgroundColor = Color.White;
        _grade.BorderStyle = BorderStyle.None;
        _grade.AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.Fill;
        _grade.Columns.AddRange(
            new DataGridViewTextBoxColumn { HeaderText = "Data", DataPropertyName = nameof(Lancamento.Data), FillWeight = 15, DefaultCellStyle = { Format = "dd/MM/yyyy" } },
            new DataGridViewTextBoxColumn { HeaderText = "Descrição", DataPropertyName = nameof(Lancamento.Descricao), FillWeight = 40 },
            new DataGridViewTextBoxColumn { HeaderText = "Categoria", DataPropertyName = nameof(Lancamento.CategoriaNome), FillWeight = 25 },
            new DataGridViewTextBoxColumn
            {
                HeaderText = "Valor", DataPropertyName = nameof(Lancamento.ValorComSinal), FillWeight = 20,
                DefaultCellStyle = { Format = "C2", Alignment = DataGridViewContentAlignment.MiddleRight },
            });
        _grade.CellFormatting += (_, e) =>
        {
            if (e.ColumnIndex == 3 && e.Value is decimal v && e.CellStyle is not null)
                e.CellStyle.ForeColor = v < 0 ? Color.Firebrick : Color.ForestGreen;
        };
        _grade.CellDoubleClick += (_, e) => { if (e.RowIndex >= 0) Editar(); };

        // Painel direito: gráfico + orçamento
        _orcamentos.Columns.Add("Categoria", 130);
        _orcamentos.Columns.Add("Gasto", 100, HorizontalAlignment.Right);
        _orcamentos.Columns.Add("Orçamento", 100, HorizontalAlignment.Right);
        _orcamentos.Columns.Add("% usado", 70, HorizontalAlignment.Right);

        var direita = new TableLayoutPanel { Dock = DockStyle.Fill, RowCount = 3, ColumnCount = 1, Padding = new Padding(8, 0, 0, 0) };
        direita.RowStyles.Add(new RowStyle(SizeType.Percent, 55));
        direita.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        direita.RowStyles.Add(new RowStyle(SizeType.Percent, 45));
        direita.Controls.Add(_grafico, 0, 0);
        direita.Controls.Add(new Label { Text = "Orçamento do mês por categoria", AutoSize = true, Font = new Font(Font, FontStyle.Bold), Margin = new Padding(0, 10, 0, 4) }, 0, 1);
        direita.Controls.Add(_orcamentos, 0, 2);

        // A ordem importa: o SplitContainer valida SplitterDistance/MinSize contra o tamanho atual,
        // então o tamanho é definido antes (o padrão de 150x100 lançaria InvalidOperationException).
        var divisao = new SplitContainer { Size = new Size(1180, 600) };
        divisao.Panel1MinSize = 400;
        divisao.Panel2MinSize = 300;
        divisao.SplitterDistance = 640;
        divisao.Dock = DockStyle.Fill;
        divisao.Panel1.Padding = new Padding(12, 0, 0, 12);
        divisao.Panel2.Padding = new Padding(0, 0, 12, 12);
        divisao.Panel1.Controls.Add(_grade);
        divisao.Panel2.Controls.Add(direita);

        Controls.Add(divisao);
        Controls.Add(cartoes);
        Controls.Add(barra);
    }

    // ------------------------------------------------------------------ dados

    private void Recarregar()
    {
        _rotuloMes.Text = _mes.ToString("MMMM 'de' yyyy");
        DateTime fim = _mes.AddMonths(1).AddDays(-1);
        TipoLancamento? tipo = _filtroTipo.SelectedItem as TipoLancamento?;

        _lancamentos = _servico.Listar(_mes, fim, _busca.Text, tipo).ToList();
        _grade.DataSource = null;
        _grade.DataSource = _lancamentos;

        // Totais do mês sempre consideram todos os lançamentos (sem filtro de busca/tipo)
        IReadOnlyList<Lancamento> doMes = _servico.Listar(_mes, fim);
        decimal receitas = doMes.Where(l => l.Tipo == TipoLancamento.Receita).Sum(l => l.Valor);
        decimal despesas = doMes.Where(l => l.Tipo == TipoLancamento.Despesa).Sum(l => l.Valor);
        _receitas.Text = $"Receitas\n{receitas:C2}";
        _despesas.Text = $"Despesas\n{despesas:C2}";
        _saldo.Text = $"Saldo\n{receitas - despesas:C2}";
        _saldo.ForeColor = receitas - despesas < 0 ? Color.Firebrick : Color.FromArgb(30, 102, 245);

        _grafico.Dados = _servico.ResumoUltimosMeses(_mes, 6);

        _orcamentos.Items.Clear();
        foreach (GastoCategoria g in _servico.GastosPorCategoria(_mes.Year, _mes.Month))
        {
            var item = new ListViewItem(new[]
            {
                g.Categoria,
                g.Total.ToString("C2"),
                g.Orcamento?.ToString("C2") ?? "—",
                g.PercentualDoOrcamento is decimal p ? $"{p}%" : "—",
            });
            if (g.Estourou) item.ForeColor = Color.Firebrick;
            _orcamentos.Items.Add(item);
        }
    }

    private Lancamento? Selecionado() =>
        _grade.CurrentRow?.Index is int i && i >= 0 && i < _lancamentos.Count ? _lancamentos[i] : null;

    // ------------------------------------------------------------------ ações

    private void Novo()
    {
        using var form = new FormLancamento(_servico);
        if (form.ShowDialog(this) == DialogResult.OK) Recarregar();
    }

    private void Editar()
    {
        if (Selecionado() is not Lancamento l) return;
        using var form = new FormLancamento(_servico, l);
        if (form.ShowDialog(this) == DialogResult.OK) Recarregar();
    }

    private void Excluir()
    {
        if (Selecionado() is not Lancamento l) return;
        if (MessageBox.Show(this, $"Excluir \"{l.Descricao}\" ({l.Valor:C2})?", "Confirmar exclusão",
                MessageBoxButtons.YesNo, MessageBoxIcon.Question) != DialogResult.Yes) return;
        _servico.Excluir(l.Id);
        Recarregar();
    }

    private void ExportarCsv()
    {
        using var dialogo = new SaveFileDialog
        {
            Filter = "CSV (*.csv)|*.csv",
            FileName = $"lancamentos-{_mes:yyyy-MM}.csv",
        };
        if (dialogo.ShowDialog(this) != DialogResult.OK) return;
        // UTF-8 com BOM para o Excel reconhecer os acentos
        File.WriteAllText(dialogo.FileName, _servico.ExportarCsv(_lancamentos), new UTF8Encoding(true));
        MessageBox.Show(this, "Arquivo exportado.", Text, MessageBoxButtons.OK, MessageBoxIcon.Information);
    }

    private void ImportarCsv()
    {
        using var dialogo = new OpenFileDialog { Filter = "CSV (*.csv)|*.csv" };
        if (dialogo.ShowDialog(this) != DialogResult.OK) return;

        var (importados, erros) = _servico.ImportarCsv(File.ReadAllText(dialogo.FileName));
        Recarregar();

        string mensagem = $"{importados} lançamento(s) importado(s).";
        if (erros.Count > 0)
            mensagem += $"\n\n{erros.Count} linha(s) com erro:\n" + string.Join("\n", erros.Take(15));
        MessageBox.Show(this, mensagem, "Importação", MessageBoxButtons.OK,
            erros.Count > 0 ? MessageBoxIcon.Warning : MessageBoxIcon.Information);
    }
}
