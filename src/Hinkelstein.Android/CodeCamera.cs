using Android.Content;
using Android.Graphics;
using Android.Provider;
using Hinkelstein.App.Foundation;
using ZXing;
using ZXing.Common;
using Result = Android.App.Result;

namespace Hinkelstein.Android;

// Borrows the camera app, so Hinkelstein itself never needs permission to use the camera.
internal sealed class CodeCamera(Foreground foreground)
{
    private const int RequestCode = 4711;
    private const int LargestSide = 2000;

    public async Task<string?> ScanAsync(CancellationToken cancellation)
    {
        if (foreground.Activity is not { } activity)
        {
            return null;
        }

        var photo = SharedFiles.PathOf(activity, "code.jpg");
        var taken = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
        var receive = new Action<int, Result, Intent?>((request, result, _) =>
        {
            if (request == RequestCode)
            {
                taken.TrySetResult(result == Result.Ok);
            }
        });

        activity.ActivityResult += receive;
        try
        {
            using var intent = new Intent(MediaStore.ActionImageCapture);
            intent.PutExtra(MediaStore.ExtraOutput, SharedFiles.AddressOf(activity, photo));
            intent.AddFlags(ActivityFlags.GrantWriteUriPermission);
            activity.StartActivityForResult(intent, RequestCode);
            return await taken.Task.WaitAsync(cancellation)
                ? await Task.Run(() => Read(photo), cancellation) ?? throw new IOException(Texts.Get("link.notACode"))
                : null;
        }
        catch (ActivityNotFoundException exception)
        {
            throw new IOException(exception.Message, exception);
        }
        finally
        {
            activity.ActivityResult -= receive;
            File.Delete(photo);
        }
    }

    private static string? Read(string photo)
    {
        using var size = new BitmapFactory.Options { InJustDecodeBounds = true };
        BitmapFactory.DecodeFile(photo, size);
        using var options = new BitmapFactory.Options { InSampleSize = Math.Max(1, Math.Max(size.OutWidth, size.OutHeight) / LargestSide) };
        using var picture = BitmapFactory.DecodeFile(photo, options);
        if (picture is null)
        {
            return null;
        }

        var pixels = new int[picture.Width * picture.Height];
        picture.GetPixels(pixels, 0, picture.Width, 0, 0, picture.Width, picture.Height);
        var colors = new byte[pixels.Length * sizeof(int)];
        Buffer.BlockCopy(pixels, 0, colors, 0, colors.Length);
        var reader = new BarcodeReaderGeneric { AutoRotate = true, Options = new DecodingOptions { TryHarder = true, PossibleFormats = [BarcodeFormat.QR_CODE] } };
        return reader.Decode(new RGBLuminanceSource(colors, picture.Width, picture.Height, RGBLuminanceSource.BitmapFormat.BGRA32))?.Text;
    }
}
