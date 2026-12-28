using AVFoundation;
using CoreFoundation;
using Hinkelstein.App.Foundation;

namespace Hinkelstein.IPhone;

// Shows the camera until a QR code is in sight or the user closes it.
[System.Diagnostics.CodeAnalysis.SuppressMessage("Design", "CA1010", Justification = "The list is part of every iOS view controller.")]
internal sealed class CodeScanner : UIViewController, IAVCaptureMetadataOutputObjectsDelegate
{
    private readonly AVCaptureSession session = new();
    private readonly TaskCompletionSource<string?> found = new(TaskCreationOptions.RunContinuationsAsynchronously);
    private AVCaptureVideoPreviewLayer? preview;

    public static async Task<string?> ScanAsync(CancellationToken cancellation)
    {
        if (!await AVCaptureDevice.RequestAccessForMediaTypeAsync(AVAuthorizationMediaType.Video))
        {
            throw new IOException(Texts.Get("problem.camera"));
        }

        using var scanner = new CodeScanner();
        await using var stop = cancellation.Register(() => scanner.found.TrySetResult(null));
        var owner = Screen.Window?.RootViewController ?? throw new IOException(Texts.Get("problem.camera"));
        await owner.PresentViewControllerAsync(scanner, animated: true);
        try
        {
            return await scanner.found.Task;
        }
        finally
        {
            scanner.session.StopRunning();
            if (owner.PresentedViewController == scanner)
            {
                await owner.DismissViewControllerAsync(animated: true);
            }
        }
    }

    public override void ViewDidLoad()
    {
        base.ViewDidLoad();
        if (AVCaptureDevice.GetDefaultDevice(AVMediaTypes.Video) is not { } camera || AVCaptureDeviceInput.FromDevice(camera) is not { } input)
        {
            this.found.TrySetException(new IOException(Texts.Get("problem.camera")));
            return;
        }

        this.session.AddInput(input);
        var codes = new AVCaptureMetadataOutput();
        this.session.AddOutput(codes);
        codes.SetDelegate(this, DispatchQueue.MainQueue);
        codes.MetadataObjectTypes = AVMetadataObjectType.QRCode;
        this.preview = new AVCaptureVideoPreviewLayer(this.session) { VideoGravity = AVLayerVideoGravity.ResizeAspectFill };
        this.View!.Layer.AddSublayer(this.preview);

        // Starting takes a moment, and iOS wants it off the main thread.
        DispatchQueue.GetGlobalQueue(DispatchQualityOfService.UserInitiated).DispatchAsync(this.session.StartRunning);
    }

    public override void ViewDidLayoutSubviews()
    {
        base.ViewDidLayoutSubviews();
        this.preview?.Frame = this.View!.Bounds;
    }

    // The user pulled the camera down.
    public override void ViewDidDisappear(bool animated)
    {
        base.ViewDidDisappear(animated);
        this.found.TrySetResult(null);
    }

    [Export("captureOutput:didOutputMetadataObjects:fromConnection:")]
    public void DidOutputMetadataObjects(AVCaptureMetadataOutput captureOutput, AVMetadataObject[] metadataObjects, AVCaptureConnection connection)
    {
        if (metadataObjects.OfType<AVMetadataMachineReadableCodeObject>().FirstOrDefault()?.StringValue is { } text)
        {
            this.found.TrySetResult(text);
        }
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing)
        {
            this.preview?.Dispose();
            this.session.Dispose();
        }

        base.Dispose(disposing);
    }
}
