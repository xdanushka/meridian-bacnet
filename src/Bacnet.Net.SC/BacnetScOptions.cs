using System.Net.Security;
using System.Security.Cryptography.X509Certificates;

namespace Bacnet.Net.SC;

public sealed class BacnetScOptions
{
    /// <summary>
    /// Primary BACnet/SC hub URI (WSS).
    /// </summary>
    public string PrimaryHubUri { get; set; } = "wss://127.0.0.1:47820";

    /// <summary>
    /// Optional failover hub URI tried when the primary hub is unreachable.
    /// </summary>
    public string? FailoverHubUri { get; set; }

    /// <summary>
    /// Backward-compatible alias for <see cref="PrimaryHubUri"/>.
    /// </summary>
    public string HubUri
    {
        get => PrimaryHubUri;
        set => PrimaryHubUri = value;
    }

    /// <summary>
    /// 6-byte BACnet/SC VMAC for this node.
    /// </summary>
    public byte[] Vmac { get; set; } = new byte[] { 0xBA, 0xC0, 0xDE, 0x00, 0x01, 0x01 };

    public Guid DeviceUuid { get; set; } = Guid.NewGuid();

    public ushort MaxBvlcLength { get; set; } = ScConstants.DefaultMaxBvlcLength;

    public ushort MaxNpduLength { get; set; } = ScConstants.DefaultMaxNpduLength;

    public bool AllowUntrustedCertificates { get; set; } = true;

    /// <summary>
    /// Optional path to the hub's public certificate (.cer/.pem). Used when
    /// <see cref="AllowUntrustedCertificates"/> is false to pin the expected hub certificate.
    /// </summary>
    public string? HubCertificatePath { get; set; }

    /// <summary>
    /// Optional path to this node's client certificate (.pfx/.p12) for mutual TLS.
    /// </summary>
    public string? ClientCertificatePath { get; set; }

    public string? ClientCertificatePassword { get; set; }

    public X509Certificate2? ClientCertificate { get; set; }

    public X509Certificate2Collection? TrustedCertificates { get; set; }

    public RemoteCertificateValidationCallback? RemoteCertificateValidation { get; set; }

    public TimeSpan HeartbeatInterval { get; set; } = TimeSpan.FromSeconds(30);

    public TimeSpan ConnectTimeout { get; set; } = TimeSpan.FromSeconds(15);

    /// <summary>
    /// When true, automatically reconnect using primary then failover after an established session drops.
    /// </summary>
    public bool EnableAutoReconnect { get; set; } = true;

    /// <summary>
    /// Base delay before retrying hub connections after all candidates fail.
    /// </summary>
    public TimeSpan ReconnectInterval { get; set; } = TimeSpan.FromSeconds(5);

    /// <summary>
    /// Maximum backoff delay between reconnect attempts.
    /// </summary>
    public TimeSpan MaxReconnectDelay { get; set; } = TimeSpan.FromSeconds(60);
}
