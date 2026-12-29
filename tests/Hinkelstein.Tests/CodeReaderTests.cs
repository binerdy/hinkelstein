using Hinkelstein.Android;
using QRCoder;

namespace Hinkelstein.Tests;

public sealed class CodeReaderTests
{
    private const int Width = 1280;
    private const int Height = 720;
    private const int BytesPerRow = 1344;
    private const string LongCode = "HINKELSTEIN1/192.168.178.100+172.25.160.100+10.107.131.139/54321/ABCDEFGH-IJKLMNOP-QRSTUVWX-YZ234567/ABCDEFGHIJKLMNOPQRSTUVWXYZ234567ABCDEFGHIJKLMNOPQRST";

    [Theory]
    [InlineData(0, 520)]
    [InlineData(17, 420)]
    [InlineData(90, 360)]
    [InlineData(200, 300)]
    public void A_code_is_found_in_a_noisy_and_tilted_camera_picture(int degrees, int size) =>
        Assert.Equal(LongCode, new CodeReader().Read(Photograph(LongCode, degrees, size), BytesPerRow, Width, Height));

    [Fact]
    public void A_picture_without_a_code_gives_nothing() =>
        Assert.Null(new CodeReader().Read(new byte[BytesPerRow * Height], BytesPerRow, Width, Height));

    private static int ShadowAt(int x) => x * 40 / Width;

    private static int NoiseAt(int x, int y) => (((x * 7919) ^ (y * 104729)) % 31) - 15;

    private static byte[] Photograph(string text, int degrees, int size)
    {
        using var data = QRCodeGenerator.GenerateQrCode(text, QRCodeGenerator.ECCLevel.M);
        var modules = data.ModuleMatrix;
        var (sin, cos) = Math.SinCos(degrees * Math.PI / 180);
        var picture = new byte[BytesPerRow * Height];
        for (var y = 0; y < Height; y++)
        {
            for (var x = 0; x < Width; x++)
            {
                var (right, down) = (x - (Width / 2), y - (Height / 2));
                var column = PositionOf((right * cos) + (down * sin));
                var row = PositionOf((down * cos) - (right * sin));
                picture[(y * BytesPerRow) + x] = (byte)(BrightnessAt(row, column) + ShadowAt(x) + NoiseAt(x, y));
            }
        }

        return picture;

        int PositionOf(double distance) => (int)Math.Floor(((distance / size) + 0.5) * modules.Count);

        int BrightnessAt(int row, int column)
        {
            if (row < 0 || column < 0 || row >= modules.Count || column >= modules.Count)
            {
                return 110;
            }

            return modules[row][column] ? 50 : 190;
        }
    }
}
