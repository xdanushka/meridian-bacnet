using System;
using System.Threading.Tasks;
using Bacnet.Core.Apdu;

namespace Bacnet.Core;

public interface IBacnetServiceHandler
{
    string Name { get; }
    Task<bool> HandleIncomingMessageAsync(IBacnetSender sender, BacnetAddress source, BacnetPduType pduType, ReadOnlyMemory<byte> apdu);
}
