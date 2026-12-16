using System;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Bacnet.Core;
namespace Bacnet.Client;
public partial class ClientTransactionHandler
{
    /// <summary>
    /// M15: reads Protocol_Services_Supported, Max_APDU_Length_Accepted and Segmentation_Supported
    /// (one ReadPropertyMultiple, or three ReadProperty requests) and stores them on <paramref name="device"/>.
    /// </summary>
    public async Task<BacnetResponse> ReadDeviceCapabilitiesAsync(
        BacnetDevice device,
        BacnetRequestOptions? options = null,
        CancellationToken cancellationToken = default)
    {
        var deviceObject = new BacnetObjectId(BacnetObjectType.Device, device.Instance);
        BacnetPropertyIdentifier[] properties =
        [
            BacnetPropertyIdentifier.ProtocolServicesSupported,
            BacnetPropertyIdentifier.MaxApduLengthAccepted,
            BacnetPropertyIdentifier.SegmentationSupported
        ];
        var values = new System.Collections.Generic.Dictionary<BacnetPropertyIdentifier, BacnetValue>();
        var rpm = await ReadPropertyMultipleAsync(device, deviceObject, properties, options, cancellationToken).ConfigureAwait(false);
        if (rpm.IsOk)
        {
            foreach (var p in rpm.Value!.SelectMany(r => r.Results.ToArray()).Where(p => p.ReadResult.IsSuccess))
            {
                values[p.PropertyIdentifier] = p.ReadResult.PropertyValue;
            }
        }
        else if (rpm.Status is BacnetResponseStatus.Timeout or BacnetResponseStatus.NoRoute or BacnetResponseStatus.Cancelled)
        {
            return rpm.WithoutValue();
        }
        else
        {
            foreach (var property in properties)
            {
                var single = await ReadPropertyAsync(device, deviceObject, property, null, options, cancellationToken).ConfigureAwait(false);
                if (single.IsOk)
                {
                    values[property] = single.Value;
                }
                else if (single.Status is BacnetResponseStatus.Timeout or BacnetResponseStatus.NoRoute or BacnetResponseStatus.Cancelled)
                {
                    return single.WithoutValue();
                }
            }
        }
        if (values.TryGetValue(BacnetPropertyIdentifier.ProtocolServicesSupported, out var services) && services.RawValue is BacnetBitString bits)
        {
            device.ServicesSupported = bits;
        }
        if (values.TryGetValue(BacnetPropertyIdentifier.MaxApduLengthAccepted, out var maxApdu) && maxApdu.RawValue != null)
        {
            device.MaxApdu = (ushort)Math.Min(Convert.ToUInt32(maxApdu.RawValue), ushort.MaxValue);
        }
        if (values.TryGetValue(BacnetPropertyIdentifier.SegmentationSupported, out var segmentation) && segmentation.RawValue != null)
        {
            device.Segmentation = (BacnetSegmentation)Convert.ToUInt32(segmentation.RawValue);
        }
        return values.Count > 0
            ? BacnetResponse.Ok()
            : new BacnetResponse { Status = BacnetResponseStatus.Error, Message = "The device returned none of its capability properties." };
    }
}