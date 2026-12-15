using System;
using System.Threading.Tasks;

namespace Bacnet.Core;

public interface IBacnetSender
{
    Task SendAsync(BacnetAddress destination, ReadOnlyMemory<byte> payload);
}
