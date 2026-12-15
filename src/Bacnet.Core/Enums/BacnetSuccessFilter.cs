namespace Bacnet.Core;


/// <summary>Filter used for audit and log entries based on success/failure.</summary>
public enum BacnetSuccessFilter : byte
{
    All = 0,
    SuccessesOnly = 1,
    FailuresOnly = 2
}

