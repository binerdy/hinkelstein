using System.Diagnostics;
using System.IO.Compression;
using System.Runtime.InteropServices;
using System.Security.Cryptography;
using System.Security.Cryptography.X509Certificates;
using System.Text;
using Hinkelstein.Core.Passwords;
using Hinkelstein.Core.Shell.Signing;
using Hinkelstein.Core.Vaults;
using Hinkelstein.Pkcs11;
using Hinkelstein.Pkcs11.Native;
using Hinkelstein.Pkcs11.Objects;
using Hinkelstein.Tests.Support;
using Org.BouncyCastle.Crypto.Parameters;
using Org.BouncyCastle.Crypto.Signers;
using Org.BouncyCastle.Security;

namespace Hinkelstein.Tests;

public sealed class SigningTests : IDisposable
{
    private const uint RsaRaw = 0x0001;
    private const uint RsaSha256 = 0x0040;
    private const uint PssRaw = 0x000D;
    private const uint CurveSha256 = 0x1044;
    private const uint Edwards = 0x1057;

    private static readonly byte[] Message = Encoding.UTF8.GetBytes("Ils sont fous ces Romains");

    private readonly TestPerson obelix = TestPerson.WithNewVault("Obelix").GetAwaiter().GetResult();

    private Database Dev => this.obelix.Open.Databases.All.First(database => database.Name == "dev");

    public void Dispose()
    {
        Token.OnlyCertificate = null;
        this.obelix.Dispose();
    }

    [Fact]
    public async Task An_RSA_key_signs_in_every_way_programs_use()
    {
        var pair = this.AddKey(KeyPairKind.Rsa4096, "release");
        await using var agent = this.StartAgent(out var approval);
        using var program = new SigningProgram();

        Assert.Equal(ReturnValue.Ok, program.LogIn());
        var key = Assert.Single(program.FindPrivateKeys());
        var hash = SHA256.HashData(Message);
        var hashed = program.Sign(key, RsaSha256, Message).Signature;
        var raw = program.Sign(key, RsaRaw, [.. Convert.FromHexString("3031300D060960864801650304020105000420"), .. hash]).Signature;
        var pss = program.Sign(key, PssRaw, hash, new PssParameters { Hash = new CULong(0x250), MaskGeneration = new CULong(2), SaltLength = new CULong(32) }).Signature;

        using var rsa = RSA.Create();
        rsa.ImportFromPem(pair.PublicKey);
        Assert.True(rsa.VerifyHash(hash, hashed, HashAlgorithmName.SHA256, RSASignaturePadding.Pkcs1));
        Assert.Equal(hashed, raw);
        Assert.True(rsa.VerifyHash(hash, pss, HashAlgorithmName.SHA256, RSASignaturePadding.Pss));
        Assert.Equal(["release"], approval.Asked);
        Assert.Equal(3, this.Dev.UsesOf(this.Dev.Entries[0].Id).Count(use => use.Kind == UseKind.UsedToSign));
    }

    [Fact]
    public async Task Curve_keys_sign_too()
    {
        var curve = this.AddKey(KeyPairKind.P256, "curve");
        var edwards = this.AddKey(KeyPairKind.Ed25519, "edwards");
        await using var agent = this.StartAgent(out _);
        using var program = new SigningProgram();

        Assert.Equal(ReturnValue.Ok, program.LogIn());
        var keys = program.FindPrivateKeys().ToDictionary(key => Encoding.UTF8.GetString(program.Read(key, AttributeType.Label).Value));
        var curveSignature = program.Sign(keys["curve"], CurveSha256, Message).Signature;
        var edwardsSignature = program.Sign(keys["edwards"], Edwards, Message).Signature;

        using var verifier = ECDsa.Create();
        verifier.ImportFromPem(curve.PublicKey);
        Assert.True(verifier.VerifyData(Message, curveSignature, HashAlgorithmName.SHA256));
        var signer = new Ed25519Signer();
        signer.Init(forSigning: false, (Ed25519PublicKeyParameters)PublicKeyFactory.CreateKey(PemContent(edwards.PublicKey)));
        signer.BlockUpdate(Message);
        Assert.True(signer.VerifySignature(edwardsSignature));
    }

    [Fact]
    public async Task The_private_key_itself_cannot_be_read()
    {
        this.AddKey(KeyPairKind.Rsa4096, "release");
        await using var agent = this.StartAgent(out _);
        using var program = new SigningProgram();
        program.LogIn();
        var key = Assert.Single(program.FindPrivateKeys());

        Assert.Equal(ReturnValue.AttributeSensitive, program.Read(key, AttributeType.PrivateExponent).Result);
        Assert.Equal(ReturnValue.AttributeSensitive, program.Read(key, AttributeType.Value).Result);
        Assert.Equal([0], program.Read(key, AttributeType.Extractable).Value);
    }

    [Fact]
    public async Task A_key_without_its_own_certificate_stays_out_of_reach()
    {
        var pair = KeyPair.Create(KeyPairKind.P256);
        var foreign = KeyPair.Create(KeyPairKind.P256);
        var dev = this.obelix.Open.Databases.Create("dev");
        dev.Add(new EntryDraft { Kind = EntryKind.KeyPair, Title = "server", PrivateKey = pair.PrivateKey });
        dev.Add(new EntryDraft { Kind = EntryKind.KeyPair, Title = "mixed up", PrivateKey = pair.PrivateKey, Certificate = KeyPair.CreateCertificate(foreign.PrivateKey, "foreign", TimeProvider.System.GetUtcNow()) });
        await using var agent = this.StartAgent(out _);
        using var program = new SigningProgram();

        Assert.Equal(ReturnValue.Ok, program.LogIn());
        Assert.Empty(program.FindPrivateKeys());
    }

    [Fact]
    public async Task Nothing_is_visible_or_signed_without_consent()
    {
        this.AddKey(KeyPairKind.P256, "release");
        await using var agent = this.StartAgent(out var approval);
        using var program = new SigningProgram();

        Assert.Empty(program.FindPrivateKeys());
        approval.Opens = false;
        Assert.Equal(ReturnValue.FunctionCanceled, program.LogIn());
        Assert.Empty(program.FindPrivateKeys());
        (approval.Opens, approval.Allows) = (true, false);
        Assert.Equal(ReturnValue.Ok, program.LogIn());
        Assert.Equal(ReturnValue.FunctionRejected, program.Sign(Assert.Single(program.FindPrivateKeys()), CurveSha256, Message).Result);
        Assert.Empty(this.Dev.UsesOf(this.Dev.Entries[0].Id));
    }

    [Fact]
    public async Task A_program_may_ask_again_right_after_a_refusal()
    {
        await using var agent = this.StartAgent(out var approval);
        using var program = new SigningProgram();
        approval.Opens = false;

        Assert.All(Enumerable.Range(0, 200), _ => Assert.Equal(ReturnValue.FunctionCanceled, program.LogIn()));
    }

    [Fact]
    public async Task One_touch_does_not_last_forever()
    {
        this.AddKey(KeyPairKind.P256, "release");
        await using var agent = this.StartAgent(out var approval);
        using var program = new SigningProgram();
        program.LogIn();
        var key = Assert.Single(program.FindPrivateKeys());

        var results = Enumerable.Range(0, 21).Select(_ => program.Sign(key, CurveSha256, Message).Result).ToList();

        Assert.All(results[..20], result => Assert.Equal(ReturnValue.Ok, result));
        Assert.Equal(ReturnValue.DeviceError, results[20]);
        Assert.Equal(["release"], approval.Asked);
    }

    [Fact]
    public async Task Outdated_hashes_and_anything_that_is_not_a_hash_are_refused()
    {
        this.AddKey(KeyPairKind.Rsa4096, "release");
        await using var agent = this.StartAgent(out var approval);
        using var program = new SigningProgram();
        program.LogIn();
        var key = Assert.Single(program.FindPrivateKeys());
        byte[] sha1 = [.. Convert.FromHexString("3021300906052B0E03021A05000414"), .. new byte[20]];

        Assert.Equal(ReturnValue.DataInvalid, program.Sign(key, RsaRaw, sha1).Result);
        Assert.Equal(ReturnValue.DataInvalid, program.Sign(key, RsaRaw, Message).Result);
        Assert.Equal(ReturnValue.MechanismInvalid, program.Sign(key, 0x0006, Message).Result);
        Assert.Equal(ReturnValue.KeyTypeInconsistent, program.Sign(key, CurveSha256, Message).Result);
        Assert.Empty(approval.Asked);
    }

    [Fact]
    public async Task A_program_can_ask_for_the_key_of_one_certificate()
    {
        this.AddKey(KeyPairKind.P256, "other");
        var pair = this.AddKey(KeyPairKind.P256, "release");
        var wanted = this.Dev.Entries.Single(entry => entry.Title == "release");
        this.Dev.Add(new EntryDraft { Kind = EntryKind.KeyPair, Title = "copy", PrivateKey = wanted.PrivateKey, Certificate = wanted.Certificate });
        await using var agent = this.StartAgent(out _);
        using var program = new SigningProgram();
        Token.OnlyCertificate = Fingerprint(wanted.Certificate);

        program.LogIn();
        var key = Assert.Single(program.FindPrivateKeys());

        using var verifier = ECDsa.Create();
        verifier.ImportFromPem(pair.PublicKey);
        Assert.True(verifier.VerifyData(Message, program.Sign(key, CurveSha256, Message).Signature, HashAlgorithmName.SHA256));
    }

    [Fact]
    public async Task A_certificate_that_is_missing_brings_no_other_key()
    {
        this.AddKey(KeyPairKind.P256, "other");
        await using var agent = this.StartAgent(out _);
        using var program = new SigningProgram();
        Token.OnlyCertificate = new string('0', 64);

        Assert.Equal(ReturnValue.Ok, program.LogIn());
        Assert.Empty(program.FindPrivateKeys());
    }

    [Fact]
    public void Without_the_app_a_program_finds_no_token()
    {
        Token.AgentName = $"hink-{Guid.NewGuid():N}";
        using var program = new SigningProgram();

        Assert.Equal("Hinkelstein", program.ReadTokenName());
        Assert.Equal(ReturnValue.TokenNotPresent, program.LogIn());
    }

    [Fact]
    public void A_keystore_comes_in_with_key_and_certificate()
    {
        using var rsa = RSA.Create(2048);
        using var certificate = new CertificateRequest("CN=Hinkelstein", rsa, HashAlgorithmName.SHA256, RSASignaturePadding.Pkcs1)
            .CreateSelfSigned(TimeProvider.System.GetUtcNow(), TimeProvider.System.GetUtcNow().AddYears(1));
        var file = certificate.ExportPkcs12(Pkcs12ExportPbeParameters.Pbes2Aes256Sha256, "menhir");

        var pair = KeyPair.Import(file, "menhir");

        Assert.Equal(rsa.ExportSubjectPublicKeyInfoPem(), pair.PublicKey);
        Assert.Equal(certificate.ExportCertificatePem(), pair.Certificate);
        Assert.Throws<CryptographicException>(() => KeyPair.Import(file, "wrong"));
        Assert.Throws<CryptographicException>(() => KeyPair.Import("nonsense"u8, "menhir"));
    }

    [Fact]
    public async Task Java_signs_through_the_native_library()
    {
        this.AddKey(KeyPairKind.Rsa4096, "release");
        this.AddKey(KeyPairKind.P256, "curve");
        await using var agent = this.StartAgent(out var approval);
        var (archive, settings) = await this.PrepareJavaAsync();

        var listed = await RunAsync("keytool", $"-list -keystore NONE -storetype PKCS11 -protected -providerClass sun.security.pkcs11.SunPKCS11 -providerArg {settings}");
        var signed = await RunAsync("jarsigner", $"-keystore NONE -storetype PKCS11 -protected -providerClass sun.security.pkcs11.SunPKCS11 -providerArg {settings} {archive} release");
        var signedAgain = await RunAsync("jarsigner", $"-keystore NONE -storetype PKCS11 -protected -providerClass sun.security.pkcs11.SunPKCS11 -providerArg {settings} {archive} curve");
        var verified = await RunAsync("jarsigner", $"-verify -verbose -certs {archive}");

        Assert.Contains("release, PrivateKeyEntry", listed, StringComparison.Ordinal);
        Assert.Contains("curve, PrivateKeyEntry", listed, StringComparison.Ordinal);
        Assert.Contains("jar signed", signed, StringComparison.Ordinal);
        Assert.Contains("jar signed", signedAgain, StringComparison.Ordinal);
        Assert.Contains("jar verified", verified, StringComparison.Ordinal);
        Assert.Equal(["release", "curve"], approval.Asked);
    }

    [Fact]
    public async Task Java_sees_the_same_key_in_two_entries_or_only_the_one_it_asks_for()
    {
        this.AddKey(KeyPairKind.P256, "other");
        this.AddKey(KeyPairKind.P256, "release");
        var release = this.Dev.Entries.Single(entry => entry.Title == "release");
        this.Dev.Add(new EntryDraft { Kind = EntryKind.KeyPair, Title = "copy", PrivateKey = release.PrivateKey, Certificate = release.Certificate });
        await using var agent = this.StartAgent(out _);
        var (_, settings) = await this.PrepareJavaAsync();
        var list = $"-list -keystore NONE -storetype PKCS11 -protected -providerClass sun.security.pkcs11.SunPKCS11 -providerArg {settings}";

        var all = await RunAsync("keytool", list);
        Token.OnlyCertificate = Fingerprint(release.Certificate);
        var one = await RunAsync("keytool", list);

        Assert.All(["other", "release", "copy"], title => Assert.Contains($"{title}, PrivateKeyEntry", all, StringComparison.Ordinal));
        Assert.Contains("contains 1 entry", one, StringComparison.Ordinal);
        Assert.DoesNotContain("other", one, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Android_apps_are_signed_through_the_native_library()
    {
        var tools = Path.Combine(Environment.GetEnvironmentVariable("ANDROID_HOME") ?? string.Empty, "build-tools");
        var app = Path.Combine(Repository.Folder, ".artifacts", "bin", "Hinkelstein.Android", "release", "io.github.binerdy.hinkelstein.apk");
        Assert.SkipUnless(OperatingSystem.IsWindows() && Directory.Exists(tools) && File.Exists(app), "The Android build tools for Windows or the built app are missing.");
        this.AddKey(KeyPairKind.Rsa4096, "release");
        await using var agent = this.StartAgent(out var approval);
        var (_, settings) = await this.PrepareJavaAsync();
        var target = Path.ChangeExtension(settings, ".apk");
        var providers = Path.ChangeExtension(settings, ".properties");
        await File.WriteAllTextAsync(providers, $"security.provider.13=SunPKCS11 {settings.Replace('\\', '/')}\n");
        var signer = $"-Djava.security.properties=\"{providers}\" -jar \"{Directory.GetFiles(tools, "apksigner.jar", SearchOption.AllDirectories)[^1]}\"";

        var signed = await RunAsync("java", $"{signer} sign --ks NONE --ks-type PKCS11 --ks-pass pass:none --ks-key-alias release --out {target} {app}");
        var verified = await RunAsync("java", $"{signer} verify --verbose {target}");

        Assert.True(verified.Contains("Verified using v3 scheme (APK Signature Scheme v3): true", StringComparison.Ordinal), signed + verified);
        Assert.Equal(["release"], approval.Asked);
    }

    private static async Task<string> RunAsync(string program, string arguments)
    {
        var start = new ProcessStartInfo(program, arguments) { RedirectStandardOutput = true, RedirectStandardError = true };
        start.Environment["HINKELSTEIN_SIGNING_AGENT"] = Token.AgentName;
        start.Environment["HINKELSTEIN_SIGNING_CERTIFICATE"] = Token.OnlyCertificate;
        using var process = Process.Start(start)!;
        var output = process.StandardOutput.ReadToEndAsync(TestContext.Current.CancellationToken);
        var errors = process.StandardError.ReadToEndAsync(TestContext.Current.CancellationToken);
        await process.WaitForExitAsync(TestContext.Current.CancellationToken).WaitAsync(TimeSpan.FromSeconds(40), TestContext.Current.CancellationToken);
        return await output + await errors;
    }

    private static string Fingerprint(string certificate)
    {
        using var read = X509Certificate2.CreateFromPem(certificate);
        return read.GetCertHashString(HashAlgorithmName.SHA256);
    }

    private static byte[] PemContent(string pem)
    {
        var fields = PemEncoding.Find(pem);
        return Convert.FromBase64String(pem[fields.Base64Data]);
    }

    private KeyPair AddKey(KeyPairKind kind, string title)
    {
        var pair = KeyPair.Create(kind);
        var dev = this.obelix.Open.Databases.All.FirstOrDefault(database => database.Name == "dev") ?? this.obelix.Open.Databases.Create("dev");
        dev.Add(new EntryDraft
        {
            Kind = EntryKind.KeyPair,
            Title = title,
            PrivateKey = pair.PrivateKey,
            Certificate = KeyPair.CreateCertificate(pair.PrivateKey, title, TimeProvider.System.GetUtcNow()),
            UseOnly = true,
        });
        return pair;
    }

    private async Task<(string Archive, string Settings)> PrepareJavaAsync()
    {
        var library = Environment.GetEnvironmentVariable("HINKELSTEIN_PKCS11");
        Assert.SkipUnless(File.Exists(library), "Set HINKELSTEIN_PKCS11 to the published library.");
        var folder = Directory.CreateDirectory(Path.Combine(this.obelix.Place.Folder, "java")).FullName;
        var archive = Path.Combine(folder, "menhir.jar");
        await using (var zip = await ZipFile.OpenAsync(archive, ZipArchiveMode.Create))
        {
            await using var entry = await zip.CreateEntry("menhir.txt").OpenAsync();
            await entry.WriteAsync(Message);
        }

        var settings = Path.Combine(folder, "hinkelstein.cfg");
        await File.WriteAllTextAsync(settings, $"name = Hinkelstein\nlibrary = {library.Replace('\\', '/')}\n");
        return (archive, settings);
    }

    private SigningAgent StartAgent(out Approval approval)
    {
        Token.AgentName = $"hink-{Guid.NewGuid():N}";
        approval = new Approval(this.obelix);
        var agent = new SigningAgent(approval, Token.AgentName);
        agent.Start();
        return agent;
    }

    private sealed class Approval(TestPerson person) : ISigningApproval
    {
        public List<string> Asked { get; } = [];

        public bool Opens { get; set; } = true;

        public bool Allows { get; set; } = true;

        public async Task<bool> OpenAsync(string purpose, Func<OpenVault, Task> conversation, CancellationToken cancellation)
        {
            if (this.Opens)
            {
                await conversation(person.Open);
            }

            return this.Opens;
        }

        public Task<bool> AllowAsync(string keyTitle, CancellationToken cancellation)
        {
            this.Asked.Add(keyTitle);
            return Task.FromResult(this.Allows);
        }
    }
}
