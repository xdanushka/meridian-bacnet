using Bacnet.Core;
using Bacnet.IO;

namespace Bacnet.Client.Tests;

public class RouterStatusTests
{
    private static readonly byte[] OtherRouterMac = [192, 168, 1, 40, 0xBA, 0xC0];

    private static byte[] Frame(BacnetNpdu npdu, byte[] body)
    {
        var buffer = new byte[64 + body.Length];
        Assert.True(BacnetNpduCodec.TryEncode(buffer, npdu, out var written));
        body.CopyTo(buffer, written);
        return buffer[..(written + body.Length)];
    }

    [Theory]
    [InlineData((byte)3, BacnetResponseStatus.NoRoute)]
    [InlineData((byte)4, BacnetResponseStatus.RouterBusy)]
    public async Task A_router_message_ends_waiting_requests_to_its_network(byte messageType, BacnetResponseStatus expected)
    {
        await using var rig = new RoutedRig();
        var silentRouter = rig.Bus.Attach("other", OtherRouterMac);
        await silentRouter.StartAsync();
        await rig.StartAsync();
        rig.Client.Network.AddRoute(9, "IP", new BacnetAddress(0, OtherRouterMac));

        var pending = rig.Transactions.ReadPropertyAsync(new BacnetDevice(9001, new BacnetAddress(9, [3])), new BacnetObjectId(BacnetObjectType.Device, 9001),
            BacnetPropertyIdentifier.ObjectName, options: new BacnetRequestOptions { Timeout = TimeSpan.FromSeconds(10) });
        await Task.Delay(100);
        byte[] body = messageType == 3 ? [1, 0, 9] : [0, 9];
        await silentRouter.SendAsync(new BacnetAddress(0, RoutedRig.ClientMac), Frame(new BacnetNpdu(true, false, 0, networkMessageType: messageType), body));

        var response = await pending.WaitAsync(TimeSpan.FromSeconds(3));
        Assert.Equal(expected, response.Status);
    }

    [Fact]
    public async Task A_segmented_answer_is_reassembled_in_order()
    {
        await using var rig = new RoutedRig();
        await rig.StartAsync();
        rig.Client.Network.AddRoute(RoutedRig.RemoteNetwork, "IP", new BacnetAddress(0, RoutedRig.RouterMac));
        // Accepts only 128-byte APDUs, so the device has to segment a ReadPropertyMultiple of ALL.
        var small = new ClientTransactionHandler(Microsoft.Extensions.Logging.Abstractions.NullLogger.Instance, rig.Client,
            new BacnetDriverConfig { MaxApduChoice = 1, SegmentationSupported = true, MaxSegmentsChoice = 6 });
        rig.Client.RegisterHandler(small);
        var device = new BacnetDevice(2007, new BacnetAddress(RoutedRig.RemoteNetwork, [7]));

        var all = await small.ReadPropertyMultipleAsync(device, new BacnetObjectId(BacnetObjectType.Device, 2007), [BacnetPropertyIdentifier.All]);

        Assert.True(all.IsOk, all.ToString());
        Assert.True(all.Value![0].Results.Length > 20);
        var segments = rig.Bus.Frames.Count(f => f.From == new BacnetAddress(0, RoutedRig.RouterMac) && f.Payload.Length > 10 && IsSegmentedAck(f.Payload));
        Assert.True(segments > 1, $"expected a segmented answer, saw {segments} segment(s)");
    }

    private static bool IsSegmentedAck(byte[] frame) =>
        BacnetNpduCodec.TryDecode(frame, out var npdu, out var n) && !npdu.IsNetworkMessage && frame[n] >> 4 == 3 && (frame[n] & 0x08) != 0;
}