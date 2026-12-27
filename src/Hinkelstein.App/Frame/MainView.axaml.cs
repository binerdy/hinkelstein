using Avalonia.Controls;
using Avalonia.Interactivity;

namespace Hinkelstein.App.Frame;

public sealed partial class MainView : UserControl
{
    private const double NarrowestWithSideBar = 760;

    public MainView()
    {
        this.InitializeComponent();
        this.AddHandler(PointerPressedEvent, (_, _) => this.NoteActivity(), RoutingStrategies.Tunnel, handledEventsToo: true);
        this.AddHandler(PointerMovedEvent, (_, _) => this.NoteActivity(), RoutingStrategies.Tunnel, handledEventsToo: true);
        this.AddHandler(KeyDownEvent, (_, _) => this.NoteActivity(), RoutingStrategies.Tunnel, handledEventsToo: true);
    }

    protected override void OnSizeChanged(SizeChangedEventArgs e)
    {
        base.OnSizeChanged(e);
        if (this.DataContext is MainFrame frame)
        {
            frame.IsWide = e.NewSize.Width >= NarrowestWithSideBar;
        }
    }

    private void NoteActivity() => (this.DataContext as MainFrame)?.NoteActivity();
}
