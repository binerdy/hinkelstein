using Avalonia.Controls;
using Hinkelstein.App.Frame;

namespace Hinkelstein.App.Requests;

// Shown over the app that asks for a login; the vault itself stays out of sight.
public sealed partial class FillView : UserControl
{
    public FillView() => this.InitializeComponent();

    // Names whoever asks before the YubiKey is touched, so a wrong site or app is noticed in time.
    public static FillView For(Workspace workspace, string asking)
    {
        var view = new FillView { DataContext = new MainFrame(workspace) };
        view.Asking.Text = asking;
        return view;
    }
}
