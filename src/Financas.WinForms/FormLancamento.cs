using Financas.Core;

namespace Financas.WinForms;

/// <summary>Janela de inclusão/edição de lançamento (layout montado em código).</summary>
public sealed class FormLancamento : Form
{
    private readonly FinancasService _servico;
    private readonly Lancamento? _existente;

    private readonly DateTimePicker _data = new() { Format = DateTimePickerFormat.Short, Width = 130 };
    private readonly ComboBox _tipo = new() { DropDownStyle = ComboBoxStyle.DropDownList, Width = 130 };
    private readonly ComboBox _categoria = new() { DropDownStyle = ComboBoxStyle.DropDownList, Width = 220 };
    private readonly TextBox _descricao = new() { Width = 300, MaxLength = 120 };
    private readonly NumericUpDown _valor = new() { DecimalPlaces = 2, Maximum = 10_000_000, Minimum = 0, Width = 130, ThousandsSeparator = true };
    private readonly Label _erro = new() { ForeColor = Color.Firebrick, AutoSize = true, MaximumSize = new Size(320, 0) };

    public FormLancamento(FinancasService servico, Lancamento? existente = null)
    {
        _servico = servico;
        _existente = existente;

        Text = existente is null ? "Novo lançamento" : "Editar lançamento";
        FormBorderStyle = FormBorderStyle.FixedDialog;
        StartPosition = FormStartPosition.CenterParent;
        MaximizeBox = MinimizeBox = false;
        AutoSize = true;
        AutoSizeMode = AutoSizeMode.GrowAndShrink;
        Padding = new Padding(16);
        Font = new Font("Segoe UI", 9.5f);

        var layout = new TableLayoutPanel { ColumnCount = 2, AutoSize = true, Dock = DockStyle.Fill };
        void Linha(string rotulo, Control controle)
        {
            layout.Controls.Add(new Label { Text = rotulo, AutoSize = true, Anchor = AnchorStyles.Left, Margin = new Padding(0, 8, 12, 0) });
            layout.Controls.Add(controle);
        }

        _tipo.Items.AddRange(new object[] { TipoLancamento.Despesa, TipoLancamento.Receita });
        _tipo.SelectedIndexChanged += (_, _) => CarregarCategorias();

        Linha("Data", _data);
        Linha("Tipo", _tipo);
        Linha("Categoria", _categoria);
        Linha("Descrição", _descricao);
        Linha("Valor (R$)", _valor);
        layout.Controls.Add(new Label());
        layout.Controls.Add(_erro);

        var salvar = new Button { Text = "Salvar", AutoSize = true, DialogResult = DialogResult.None };
        var cancelar = new Button { Text = "Cancelar", AutoSize = true, DialogResult = DialogResult.Cancel };
        salvar.Click += (_, _) => Salvar();
        var botoes = new FlowLayoutPanel { FlowDirection = FlowDirection.RightToLeft, AutoSize = true, Dock = DockStyle.Fill };
        botoes.Controls.AddRange(new Control[] { cancelar, salvar });
        layout.Controls.Add(new Label());
        layout.Controls.Add(botoes);

        Controls.Add(layout);
        AcceptButton = salvar;
        CancelButton = cancelar;

        if (existente is not null)
        {
            _data.Value = existente.Data;
            _tipo.SelectedItem = existente.Tipo;
            _descricao.Text = existente.Descricao;
            _valor.Value = existente.Valor;
            _categoria.SelectedItem = _categoria.Items.Cast<Categoria>().FirstOrDefault(c => c.Id == existente.CategoriaId);
        }
        else
        {
            _data.Value = DateTime.Today;
            _tipo.SelectedItem = TipoLancamento.Despesa;
        }
    }

    private void CarregarCategorias()
    {
        if (_tipo.SelectedItem is not TipoLancamento tipo) return;
        _categoria.Items.Clear();
        foreach (Categoria c in _servico.Categorias(tipo)) _categoria.Items.Add(c);
        if (_categoria.Items.Count > 0) _categoria.SelectedIndex = 0;
    }

    private void Salvar()
    {
        try
        {
            if (_categoria.SelectedItem is not Categoria categoria) throw new RegraNegocioException("Escolha uma categoria.");

            if (_existente is null)
                _servico.Adicionar(_data.Value.Date, _descricao.Text, categoria.Id, _valor.Value);
            else
                _servico.Atualizar(_existente.Id, _data.Value.Date, _descricao.Text, categoria.Id, _valor.Value);

            DialogResult = DialogResult.OK;
            Close();
        }
        catch (RegraNegocioException ex)
        {
            _erro.Text = ex.Message;
        }
    }
}
