using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Platform;

namespace Hinkelstein.App.Frame;

// Keeps its content clear of the status bar, the navigation bar and the keyboard of a phone.
public sealed class SafeArea : Decorator
{
    private TopLevel? window;

    protected override void OnAttachedToVisualTree(VisualTreeAttachmentEventArgs e)
    {
        base.OnAttachedToVisualTree(e);
        this.window = TopLevel.GetTopLevel(this);
        if (this.window?.InsetsManager is { } bars)
        {
            bars.SafeAreaChanged += this.OnBarsChanged;
        }

        if (this.window?.InputPane is { } keyboard)
        {
            keyboard.StateChanged += this.OnKeyboardChanged;
        }

        // The sizes of the bars are wrong until the phone has told how dense its screen is.
        this.window?.ScalingChanged += this.OnScalingChanged;

        this.Update();
    }

    protected override void OnDetachedFromVisualTree(VisualTreeAttachmentEventArgs e)
    {
        if (this.window?.InsetsManager is { } bars)
        {
            bars.SafeAreaChanged -= this.OnBarsChanged;
        }

        if (this.window?.InputPane is { } keyboard)
        {
            keyboard.StateChanged -= this.OnKeyboardChanged;
        }

        this.window?.ScalingChanged -= this.OnScalingChanged;
        this.window = null;
        base.OnDetachedFromVisualTree(e);
    }

    private void OnBarsChanged(object? sender, SafeAreaChangedArgs e) => this.Update();

    private void OnKeyboardChanged(object? sender, InputPaneStateEventArgs e) => this.Update();

    private void OnScalingChanged(object? sender, EventArgs e) => this.Update();

    private void Update()
    {
        var bars = this.window?.InsetsManager?.SafeAreaPadding ?? default;
        var keyboard = this.window?.InputPane is { State: InputPaneState.Open } open ? open.OccludedRect.Height : 0;
        this.Padding = new Thickness(bars.Left, bars.Top, bars.Right, Math.Max(bars.Bottom, keyboard));
    }
}
