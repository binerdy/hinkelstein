using System.IO.Pipes;
using System.Runtime.InteropServices;
using System.Security.Cryptography;
using System.Text;

namespace Hinkelstein.Cli.Running;

// Looks like a file to the program but never touches the disk, and is gone once it has been read.
internal sealed partial class OneTimeFile : IAsyncDisposable
{
    private readonly byte[] content;
    private readonly CancellationTokenSource stop = new();
    private readonly string? folder;
    private readonly Task serving;

    public OneTimeFile(string content)
    {
        this.content = Encoding.UTF8.GetBytes(content);
        var name = $"hink-{Convert.ToHexString(RandomNumberGenerator.GetBytes(16))}";
        if (OperatingSystem.IsWindows())
        {
            this.Path = $@"\\.\pipe\{name}";
            this.serving = this.ServePipeAsync(name);
        }
        else
        {
            this.folder = Directory.CreateTempSubdirectory(name).FullName;
            this.Path = System.IO.Path.Combine(this.folder, "secret");
            this.serving = this.ServeFifoAsync();
        }
    }

    public string Path { get; }

    public async ValueTask DisposeAsync()
    {
        await this.stop.CancelAsync();
        if (OperatingSystem.IsWindows())
        {
            await this.serving.ConfigureAwait(ConfigureAwaitOptions.SuppressThrowing);
        }

        CryptographicOperations.ZeroMemory(this.content);
        if (this.folder is not null)
        {
            Directory.Delete(this.folder, recursive: true);
        }

        this.stop.Dispose();
    }

    [LibraryImport("libc", EntryPoint = "mkfifo", StringMarshalling = StringMarshalling.Utf8)]
    [DefaultDllImportSearchPaths(DllImportSearchPath.SafeDirectories)]
    private static partial int MakeFifo(string path, uint mode);

    // Programs often look whether the file exists before they read it. Only a complete read ends the offer.
    private async Task ServePipeAsync(string name)
    {
        var isRead = false;
        while (!isRead)
        {
            await using var pipe = new NamedPipeServerStream(name, PipeDirection.Out, 1, PipeTransmissionMode.Byte, PipeOptions.Asynchronous | PipeOptions.CurrentUserOnly);
            await pipe.WaitForConnectionAsync(this.stop.Token);
            try
            {
                await pipe.WriteAsync(this.content, this.stop.Token);
                if (OperatingSystem.IsWindows())
                {
                    await Task.Run(pipe.WaitForPipeDrain, this.stop.Token);
                }

                isRead = true;
            }
            catch (IOException)
            {
                isRead = false;
            }
        }
    }

    private Task ServeFifoAsync()
    {
        const uint OwnerOnly = 0x180;
        if (MakeFifo(this.Path, OwnerOnly) != 0)
        {
            throw new IOException("The one-time file could not be created.");
        }

        return Task.Run(this.ServeFifo, CancellationToken.None);
    }

    // Opening waits for a reader. Whoever opens the file after the first one would wait forever, so it has to go.
    private void ServeFifo()
    {
        var isRead = false;
        while (!isRead)
        {
            try
            {
                using var fifo = new FileStream(this.Path, FileMode.Open, FileAccess.Write, FileShare.ReadWrite, bufferSize: 0);
                fifo.Write(this.content);
                File.Delete(this.Path);
                isRead = true;
            }
            catch (IOException) when (File.Exists(this.Path))
            {
                isRead = false;
            }
        }
    }
}
