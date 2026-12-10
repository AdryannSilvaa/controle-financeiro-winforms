using System.Drawing.Drawing2D;
using Financas.Core;

namespace Financas.WinForms;

/// <summary>
/// Gráfico de barras desenhado com GDI+: receitas x despesas por mês.
/// Controle próprio, sem bibliotecas externas.
/// </summary>
public sealed class GraficoBarras : Control
{
    private IReadOnlyList<ResumoMensal> _dados = Array.Empty<ResumoMensal>();

    private static readonly Color CorReceita = Color.FromArgb(46, 160, 67);
    private static readonly Color CorDespesa = Color.FromArgb(218, 54, 51);
    private static readonly Color CorGrade = Color.FromArgb(230, 230, 230);

    public GraficoBarras()
    {
        DoubleBuffered = true;
        ResizeRedraw = true;
        BackColor = Color.White;
        Font = new Font("Segoe UI", 8.5f);
    }

    public IReadOnlyList<ResumoMensal> Dados
    {
        get => _dados;
        set { _dados = value ?? Array.Empty<ResumoMensal>(); Invalidate(); }
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        base.OnPaint(e);
        Graphics g = e.Graphics;
        g.SmoothingMode = SmoothingMode.AntiAlias;

        const int margemEsq = 64, margemDir = 12, margemTopo = 28, margemBase = 26;
        var area = new Rectangle(margemEsq, margemTopo, Width - margemEsq - margemDir, Height - margemTopo - margemBase);
        if (area.Width < 50 || area.Height < 30) return;

        using var fonteTitulo = new Font(Font, FontStyle.Bold);
        g.DrawString("Receitas x Despesas (últimos meses)", fonteTitulo, Brushes.DimGray, 8, 6);
        DesenharLegenda(g, Width - 170, 8);

        if (_dados.Count == 0) return;

        decimal maximo = Math.Max(1, _dados.Max(d => Math.Max(d.Receitas, d.Despesas)));
        maximo = ArredondarEscala(maximo);

        // Linhas de grade e rótulos do eixo Y
        using var penGrade = new Pen(CorGrade);
        for (int i = 0; i <= 4; i++)
        {
            int y = area.Bottom - (int)(area.Height * i / 4.0);
            g.DrawLine(penGrade, area.Left, y, area.Right, y);
            string rotulo = (maximo * i / 4).ToString("C0");
            SizeF tam = g.MeasureString(rotulo, Font);
            g.DrawString(rotulo, Font, Brushes.Gray, area.Left - tam.Width - 4, y - tam.Height / 2);
        }

        float larguraGrupo = area.Width / (float)_dados.Count;
        float larguraBarra = Math.Min(28, larguraGrupo * 0.32f);

        using var pincelReceita = new SolidBrush(CorReceita);
        using var pincelDespesa = new SolidBrush(CorDespesa);

        for (int i = 0; i < _dados.Count; i++)
        {
            ResumoMensal d = _dados[i];
            float centro = area.Left + larguraGrupo * i + larguraGrupo / 2;

            float hReceita = (float)(d.Receitas / maximo) * area.Height;
            float hDespesa = (float)(d.Despesas / maximo) * area.Height;

            g.FillRectangle(pincelReceita, centro - larguraBarra - 2, area.Bottom - hReceita, larguraBarra, hReceita);
            g.FillRectangle(pincelDespesa, centro + 2, area.Bottom - hDespesa, larguraBarra, hDespesa);

            SizeF tam = g.MeasureString(d.Rotulo, Font);
            g.DrawString(d.Rotulo, Font, Brushes.DimGray, centro - tam.Width / 2, area.Bottom + 4);
        }
    }

    private void DesenharLegenda(Graphics g, int x, int y)
    {
        using var r = new SolidBrush(CorReceita);
        using var d = new SolidBrush(CorDespesa);
        g.FillRectangle(r, x, y + 3, 10, 10);
        g.DrawString("Receitas", Font, Brushes.DimGray, x + 14, y);
        g.FillRectangle(d, x + 80, y + 3, 10, 10);
        g.DrawString("Despesas", Font, Brushes.DimGray, x + 94, y);
    }

    /// <summary>Arredonda o máximo para um valor "redondo" (ex.: 3.870 → 4.000).</summary>
    private static decimal ArredondarEscala(decimal valor)
    {
        double magnitude = Math.Pow(10, Math.Floor(Math.Log10((double)valor)));
        return (decimal)(Math.Ceiling((double)valor / magnitude) * magnitude);
    }
}
