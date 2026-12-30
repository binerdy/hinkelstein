using System.Security.Cryptography;
using Hinkelstein.Core.Shell.Signing;
using Hinkelstein.Pkcs11.Native;
using Hinkelstein.Pkcs11.Objects;

namespace Hinkelstein.Pkcs11;

// The smart card that programs believe to see. Its keys are in the running Hinkelstein app.
internal sealed class Token : IDisposable
{
    private readonly Dictionary<uint, Session> sessions = [];
    private SigningClient? client;
    private List<TokenObject> objects = [];
    private uint lastSession;

    // Like SSH_AUTH_SOCK, for tests and for more than one Hinkelstein on a computer.
    public static string AgentName { get; set; } = Environment.GetEnvironmentVariable("HINKELSTEIN_SIGNING_AGENT") ?? SigningAgent.DefaultName;

    // SHA-256 of the one certificate the program may see. Titles can change, and many programs cannot choose between keys.
    public static string? OnlyCertificate { get; set; } = Environment.GetEnvironmentVariable("HINKELSTEIN_SIGNING_CERTIFICATE");

    public bool IsOpen => this.client is not null;

    public Session this[uint session] => this.sessions.GetValueOrDefault(session) ?? throw new Pkcs11Exception(ReturnValue.SessionHandleInvalid);

    public uint OpenSession(bool canWrite)
    {
        this.sessions.Add(++this.lastSession, new Session(canWrite));
        return this.lastSession;
    }

    public void CloseSession(uint session)
    {
        if (!this.sessions.Remove(session))
        {
            throw new Pkcs11Exception(ReturnValue.SessionHandleInvalid);
        }

        if (this.sessions.Count == 0)
        {
            this.LogOut();
        }
    }

    public void CloseAllSessions()
    {
        this.sessions.Clear();
        this.LogOut();
    }

    // The app asks for the YubiKey itself, so nobody needs the PIN that the program may send.
    public void LogIn()
    {
        if (this.IsOpen)
        {
            throw new Pkcs11Exception(ReturnValue.UserAlreadyLoggedIn);
        }

        this.client = Ask(() => SigningClient.OpenAsync(HostProgram.CommandLine, AgentName, CancellationToken.None))
            ?? throw new Pkcs11Exception(ReturnValue.FunctionCanceled);
        this.objects = [.. Choose(this.client.Keys).SelectMany(ObjectCatalog.Describe)];
    }

    public void LogOut()
    {
        this.client?.Dispose();
        this.client = null;
        this.objects = [];
    }

    public TokenObject Find(uint handle) =>
        handle > 0 && handle <= this.objects.Count ? this.objects[(int)handle - 1] : throw new Pkcs11Exception(ReturnValue.ObjectHandleInvalid);

    public IEnumerable<uint> Search(Predicate<TokenObject> isWanted) =>
        this.objects.Index().Where(entry => isWanted(entry.Item)).Select(entry => (uint)entry.Index + 1);

    public byte[] Sign(SignatureRequest request)
    {
        var agent = this.client ?? throw new Pkcs11Exception(ReturnValue.UserNotLoggedIn);
        return Ask(() => agent.SignAsync(request, CancellationToken.None))?.ToArray() ?? throw new Pkcs11Exception(ReturnValue.FunctionRejected);
    }

    public void Dispose() => this.CloseAllSessions();

    private static IEnumerable<OfferedKey> Choose(IReadOnlyList<OfferedKey> keys) =>
        string.IsNullOrEmpty(OnlyCertificate) ? keys : keys.Where(IsWanted).Take(1);

    private static bool IsWanted(OfferedKey key) =>
        Convert.ToHexString(SHA256.HashData(key.Certificates[0].Span)).Equals(OnlyCertificate!.Replace(":", string.Empty, StringComparison.Ordinal), StringComparison.OrdinalIgnoreCase);

    private static T Ask<T>(Func<Task<T>> question)
    {
        try
        {
            return Task.Run(question).GetAwaiter().GetResult();
        }
        catch (TimeoutException exception)
        {
            throw new Pkcs11Exception(ReturnValue.TokenNotPresent, exception);
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException or InvalidDataException)
        {
            throw new Pkcs11Exception(ReturnValue.DeviceError, exception);
        }
    }
}
