using Velopack;

namespace Notch;

static class Program
{
    [STAThread]
    static void Main()
    {
        // Debe ir antes que nada: atiende los ganchos de instalación, actualización y desinstalación y sale.
        VelopackApp.Build()
            .OnBeforeUninstallFastCallback(_ =>
            {
                Startup.Set(false); // no dejar la entrada de inicio huérfana
                App.AskRunningInstanceToExit(); // si sigue abierta, bloquearía su carpeta
            })
            .OnBeforeUpdateFastCallback(_ => App.AskRunningInstanceToExit())
            .Run();

        var app = new App();
        app.InitializeComponent();
        app.Run();
    }
}
