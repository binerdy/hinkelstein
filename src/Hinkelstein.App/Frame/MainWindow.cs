using Avalonia.Controls;

namespace Hinkelstein.App.Frame;

public sealed class MainWindow : Window
{
    public MainWindow()
    {
        this.Title = "Hinkelstein";
        this.Width = 1040;
        this.Height = 740;
        this.MinWidth = 360;
        this.MinHeight = 520;
        this.WindowStartupLocation = WindowStartupLocation.CenterScreen;
    }
}
