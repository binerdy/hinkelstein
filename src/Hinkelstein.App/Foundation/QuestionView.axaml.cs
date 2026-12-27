using Avalonia;
using Avalonia.Controls;
using Avalonia.Threading;

namespace Hinkelstein.App.Foundation;

public sealed partial class QuestionView : UserControl
{
    public QuestionView() => this.InitializeComponent();

    protected override void OnAttachedToVisualTree(VisualTreeAttachmentEventArgs e)
    {
        base.OnAttachedToVisualTree(e);
        Dispatcher.UIThread.Post(() =>
        {
            if (this.InputBox.IsEffectivelyVisible)
            {
                this.InputBox.Focus();
                this.InputBox.SelectAll();
            }
        });
    }
}
