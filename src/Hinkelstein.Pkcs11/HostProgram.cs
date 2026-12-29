using System.Text;

namespace Hinkelstein.Pkcs11;

internal static class HostProgram
{
    private const string LinuxCommandLine = "/proc/self/cmdline";

    // .NET does not know the command line on Linux when it runs as a library.
    public static string CommandLine =>
        File.Exists(LinuxCommandLine) ? Encoding.UTF8.GetString(File.ReadAllBytes(LinuxCommandLine)).Replace('\0', ' ').Trim() : Environment.CommandLine;
}
