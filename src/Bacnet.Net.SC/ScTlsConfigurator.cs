using System.Net.Security;
using System.Net.WebSockets;
using System.Security.Cryptography.X509Certificates;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;

namespace Bacnet.Net.SC;

public static class ScTlsCertificateLoader
{
    public static void ValidateCertificatePaths(BacnetScOptions options)
    {
        ArgumentNullException.ThrowIfNull(options);

        if (!string.IsNullOrWhiteSpace(options.HubCertificatePath) && !File.Exists(options.HubCertificatePath))
        {
            throw new FileNotFoundException($"BACnet/SC hub certificate file was not found: {options.HubCertificatePath}");
        }

        if (!string.IsNullOrWhiteSpace(options.ClientCertificatePath) && !File.Exists(options.ClientCertificatePath))
        {
            throw new FileNotFoundException($"BACnet/SC client certificate file was not found: {options.ClientCertificatePath}");
        }
    }

    public static X509Certificate2 LoadPublicCertificate(string path)
    {
        if (string.IsNullOrWhiteSpace(path))
        {
            throw new ArgumentException("Certificate path is required.", nameof(path));
        }

        if (!File.Exists(path))
        {
            throw new FileNotFoundException($"Certificate file was not found: {path}");
        }

        var extension = Path.GetExtension(path);
        if (extension.Equals(".pem", StringComparison.OrdinalIgnoreCase))
        {
            var pem = File.ReadAllText(path);
            return X509Certificate2.CreateFromPem(pem);
        }

        return X509CertificateLoader.LoadCertificateFromFile(path);
    }

    public static X509Certificate2 LoadClientCertificate(string path, string? password)
    {
        if (string.IsNullOrWhiteSpace(path))
        {
            throw new ArgumentException("Certificate path is required.", nameof(path));
        }

        if (!File.Exists(path))
        {
            throw new FileNotFoundException($"Certificate file was not found: {path}");
        }

        // SChannel (Windows) cannot use ephemeral keys for TLS client authentication: the certificate
        // would silently not be sent. Use ephemeral keys only on other platforms.
        var flags = OperatingSystem.IsWindows()
            ? X509KeyStorageFlags.DefaultKeySet
            : X509KeyStorageFlags.EphemeralKeySet;
        return X509CertificateLoader.LoadPkcs12FromFile(path, password ?? string.Empty, flags);
    }
}

public static class ScTlsConfigurator
{
    public static void Configure(ClientWebSocket webSocket, BacnetScOptions options, ILogger? logger = null)
    {
        ArgumentNullException.ThrowIfNull(webSocket);
        ArgumentNullException.ThrowIfNull(options);

        logger ??= NullLogger.Instance;

        var clientCertificate = options.ClientCertificate;
        if (clientCertificate == null && !string.IsNullOrWhiteSpace(options.ClientCertificatePath))
        {
            clientCertificate = ScTlsCertificateLoader.LoadClientCertificate(
                options.ClientCertificatePath,
                options.ClientCertificatePassword);
            logger.LogInformation(
                "Loaded BACnet/SC client certificate from {Path} (subject={Subject})",
                options.ClientCertificatePath,
                clientCertificate.Subject);
        }

        if (clientCertificate != null)
        {
            webSocket.Options.ClientCertificates ??= new X509CertificateCollection();
            webSocket.Options.ClientCertificates.Add(clientCertificate);
        }

        if (options.RemoteCertificateValidation != null)
        {
            webSocket.Options.RemoteCertificateValidationCallback = options.RemoteCertificateValidation;
            return;
        }

        if (options.AllowUntrustedCertificates)
        {
            logger.LogWarning(
                "BACnet/SC TLS is accepting any hub certificate (development mode). Disable AllowUntrustedCertificates for production.");
            webSocket.Options.RemoteCertificateValidationCallback = (_, _, _, _) => true;
            return;
        }

        if (!string.IsNullOrWhiteSpace(options.HubCertificatePath))
        {
            var pinnedHubCertificate = ScTlsCertificateLoader.LoadPublicCertificate(options.HubCertificatePath);
            logger.LogInformation(
                "BACnet/SC TLS will accept hub certificates matching {Path} (thumbprint={Thumbprint})",
                options.HubCertificatePath,
                pinnedHubCertificate.Thumbprint);

            webSocket.Options.RemoteCertificateValidationCallback =
                CreatePinnedCertificateValidation(pinnedHubCertificate);
            return;
        }

        if (options.TrustedCertificates is { Count: > 0 })
        {
            var trusted = options.TrustedCertificates;
            webSocket.Options.RemoteCertificateValidationCallback = (_, certificate, chain, sslPolicyErrors) =>
            {
                if (certificate == null)
                {
                    return false;
                }

                if (MatchesTrustedCertificate(certificate, trusted))
                {
                    return true;
                }

                return sslPolicyErrors == SslPolicyErrors.None;
            };
            return;
        }

        logger.LogInformation(
            "BACnet/SC TLS will use the operating system certificate trust store for hub validation.");
    }

    internal static RemoteCertificateValidationCallback CreatePinnedCertificateValidation(
        X509Certificate2 pinnedCertificate)
    {
        var expectedThumbprint = NormalizeThumbprint(pinnedCertificate.Thumbprint);

        return (_, certificate, _, _) =>
        {
            if (certificate == null)
            {
                return false;
            }

            var remoteThumbprint = NormalizeThumbprint(certificate.GetCertHashString());
            return remoteThumbprint == expectedThumbprint;
        };
    }

    private static bool MatchesTrustedCertificate(X509Certificate certificate, X509Certificate2Collection trusted)
    {
        var remoteThumbprint = NormalizeThumbprint(certificate.GetCertHashString());
        foreach (var candidate in trusted)
        {
            if (NormalizeThumbprint(candidate.Thumbprint) == remoteThumbprint)
            {
                return true;
            }
        }

        return false;
    }

    private static string NormalizeThumbprint(string thumbprint)
    {
        return thumbprint.Replace(" ", string.Empty, StringComparison.Ordinal)
            .Replace(":", string.Empty, StringComparison.Ordinal)
            .ToUpperInvariant();
    }
}
