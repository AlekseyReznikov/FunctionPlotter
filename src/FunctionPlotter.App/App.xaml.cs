using System.Globalization;
using System.Windows;
using System.Windows.Threading;

namespace FunctionPlotter.App;

public partial class App : Application
{
    protected override void OnStartup(StartupEventArgs e)
    {
        // Українська локаль: десяткова кома у підписах та таблицях.
        var culture = new CultureInfo("uk-UA");
        CultureInfo.DefaultThreadCurrentCulture = culture;
        CultureInfo.DefaultThreadCurrentUICulture = culture;
        Thread.CurrentThread.CurrentCulture = culture;
        Thread.CurrentThread.CurrentUICulture = culture;

        base.OnStartup(e);
    }

    /// <summary>Глобальний обробник непередбачених винятків: програма не «падає», а повідомляє про помилку.</summary>
    private void OnDispatcherUnhandledException(object sender, DispatcherUnhandledExceptionEventArgs e)
    {
        MessageBox.Show(
            "Сталася непередбачена помилка:\n\n" + e.Exception.Message +
            "\n\nПрограма продовжить роботу.",
            "Помилка", MessageBoxButton.OK, MessageBoxImage.Error);
        e.Handled = true;
    }
}
