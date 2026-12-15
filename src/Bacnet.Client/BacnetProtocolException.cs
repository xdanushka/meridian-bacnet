using System;
using Bacnet.Core;

namespace Bacnet.Client;

public class BacnetProtocolException : Exception
{
    public BacnetError? Error { get; }

    public BacnetProtocolException(string message) : base(message)
    {
    }

    public BacnetProtocolException(string message, BacnetError error) : base(message)
    {
        Error = error;
    }
}
