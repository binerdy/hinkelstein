using Avalonia.Controls;
using Hinkelstein.App.Frame;

namespace Hinkelstein.App.Requests;

// Shown over the app that asks for a login; the vault itself stays out of sight.
public sealed partial class FillView : UserControl
{
    public FillView() => this.InitializeComponent();

    public static FillView For(Workspace workspace) => new() { DataContext = new MainFrame(workspace) };
}
