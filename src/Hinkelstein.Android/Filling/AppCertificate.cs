using System.Security.Cryptography;
using Android.Content.PM;

namespace Hinkelstein.Android.Filling;

// Anyone can give an app the name of another one, but nobody can copy its signature.
internal static class AppCertificate
{
    // Written like Google's digital asset links, so addresses imported from Chrome fit too.
    public static string? FingerprintOf(PackageManager packages, string package)
    {
        try
        {
            var signers = packages.GetPackageInfo(package, PackageInfoFlags.SigningCertificates)?.SigningInfo?.GetApkContentsSigners();
            return signers is [{ } signer, ..] && signer.ToByteArray() is { } certificate
                ? Convert.ToBase64String(SHA512.HashData(certificate)).Replace('+', '-').Replace('/', '_')
                : null;
        }
        catch (PackageManager.NameNotFoundException)
        {
            return null;
        }
    }

    public static bool Is(PackageManager packages, string package, string sha256) =>
        packages.HasSigningCertificate(package, Convert.FromHexString(sha256), CertificateType.Sha256);
}
