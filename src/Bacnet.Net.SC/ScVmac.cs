using System.Globalization;
using System.Text;

namespace Bacnet.Net.SC;

public readonly struct ScVmac : IEquatable<ScVmac>
{
    public static ScVmac Broadcast { get; } = new(0xFF, 0xFF, 0xFF, 0xFF, 0xFF, 0xFF);

    public ScVmac(byte b0, byte b1, byte b2, byte b3, byte b4, byte b5)
    {
        B0 = b0;
        B1 = b1;
        B2 = b2;
        B3 = b3;
        B4 = b4;
        B5 = b5;
    }

    public ScVmac(ReadOnlySpan<byte> bytes)
    {
        if (bytes.Length < ScConstants.VmacLength)
        {
            throw new ArgumentException("VMAC must be exactly 6 bytes.", nameof(bytes));
        }

        B0 = bytes[0];
        B1 = bytes[1];
        B2 = bytes[2];
        B3 = bytes[3];
        B4 = bytes[4];
        B5 = bytes[5];
    }

    public byte B0 { get; }
    public byte B1 { get; }
    public byte B2 { get; }
    public byte B3 { get; }
    public byte B4 { get; }
    public byte B5 { get; }

    public bool IsBroadcast => B0 == 0xFF && B1 == 0xFF && B2 == 0xFF && B3 == 0xFF && B4 == 0xFF && B5 == 0xFF;

    public static bool TryParse(string value, out ScVmac vmac)
    {
        vmac = default;
        if (string.IsNullOrWhiteSpace(value))
        {
            return false;
        }

        var hex = value.Replace(":", string.Empty, StringComparison.Ordinal)
            .Replace("-", string.Empty, StringComparison.Ordinal)
            .Replace(" ", string.Empty, StringComparison.Ordinal);

        if (hex.Length != 12)
        {
            return false;
        }

        var bytes = new byte[ScConstants.VmacLength];
        for (var i = 0; i < ScConstants.VmacLength; i++)
        {
            if (!byte.TryParse(hex.AsSpan(i * 2, 2), NumberStyles.HexNumber, CultureInfo.InvariantCulture, out bytes[i]))
            {
                return false;
            }
        }

        vmac = new ScVmac(bytes);
        return true;
    }

    public void WriteTo(Span<byte> destination)
    {
        if (destination.Length < ScConstants.VmacLength)
        {
            throw new ArgumentException("Destination span is too small for VMAC.", nameof(destination));
        }

        destination[0] = B0;
        destination[1] = B1;
        destination[2] = B2;
        destination[3] = B3;
        destination[4] = B4;
        destination[5] = B5;
    }

    public byte[] ToArray()
    {
        var bytes = new byte[ScConstants.VmacLength];
        WriteTo(bytes);
        return bytes;
    }

    public bool Equals(ScVmac other) =>
        B0 == other.B0 && B1 == other.B1 && B2 == other.B2 &&
        B3 == other.B3 && B4 == other.B4 && B5 == other.B5;

    public override bool Equals(object? obj) => obj is ScVmac other && Equals(other);

    public override int GetHashCode() => HashCode.Combine(B0, B1, B2, B3, B4, B5);

    public override string ToString() =>
        $"{B0:X2}:{B1:X2}:{B2:X2}:{B3:X2}:{B4:X2}:{B5:X2}";

    public static bool operator ==(ScVmac left, ScVmac right) => left.Equals(right);

    public static bool operator !=(ScVmac left, ScVmac right) => !left.Equals(right);
}
