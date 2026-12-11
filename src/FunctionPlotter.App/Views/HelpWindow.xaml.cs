using System.Windows;

namespace FunctionPlotter.App.Views;

/// <summary>Вікно довідки: синтаксис формул та короткі теоретичні відомості.</summary>
public partial class HelpWindow : Window
{
    public HelpWindow()
    {
        InitializeComponent();
    }

    private void OnCloseClick(object sender, RoutedEventArgs e) => Close();
}
