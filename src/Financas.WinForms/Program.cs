using System.Globalization;
using Financas.Core;

namespace Financas.WinForms;

internal static class Program
{
    [STAThread]
    private static void Main()
    {
        // Valores em R$ e datas dd/MM/aaaa independentemente do idioma do Windows.
        CultureInfo.DefaultThreadCurrentCulture = new CultureInfo("pt-BR");
        CultureInfo.DefaultThreadCurrentUICulture = new CultureInfo("pt-BR");

        ApplicationConfiguration.Initialize();

        string pasta = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "ControleFinanceiro");
        Directory.CreateDirectory(pasta);
        BancoDeDados banco = BancoDeDados.Arquivo(Path.Combine(pasta, "financas.db"));
        banco.Inicializar();

        Application.Run(new FormPrincipal(new FinancasService(banco)));
    }
}
