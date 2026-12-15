using System;

namespace Bacnet.Core;

/// <summary>
/// Represents the result of a BACnet ReadProperty or ReadPropertyMultiple response.
/// Maps to the ASN.1 ReadAccessResult SEQUENCE.
/// </summary>
public sealed class ReadAccessResult
{
    /// <summary>
    /// [0] The object identifier whose properties were read.
    /// </summary>
    public BacnetObjectId ObjectIdentifier { get; }

    /// <summary>
    /// [1] The list of per-property results.
    /// Each entry contains the property identifier, optional array index, and either the value or an error.
    /// </summary>
    public ReadOnlyMemory<BacnetPropertyResult> Results { get; }

    /// <summary>
    /// Initializes a new ReadAccessResult.
    /// </summary>
    /// <param name="objectIdentifier">The object being described.</param>
    /// <param name="results">The array of property results.</param>
    public ReadAccessResult(BacnetObjectId objectIdentifier, BacnetPropertyResult[] results)
    {
        ObjectIdentifier = objectIdentifier;
        Results = results;
    }
}
