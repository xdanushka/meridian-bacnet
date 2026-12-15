using System;
using Bacnet.Core;
using Bacnet.Core.Apdu;
using Bacnet.Core.Services;
using Xunit;

namespace Bacnet.Core.Tests;

/// <summary>
/// Regression tests for the Bacnet.Core audit fixes.
/// </summary>
public class AuditRegressionTests
{
    // ---------------- BacnetPropertyStatesChoice ----------------

    [Theory]
    [InlineData(BacnetPropertyStatesChoice.TimerState, 43)]
    [InlineData(BacnetPropertyStatesChoice.TimerTransition, 44)]
    [InlineData(BacnetPropertyStatesChoice.BacnetIpMode, 45)]
    [InlineData(BacnetPropertyStatesChoice.NetworkPortCommand, 46)]
    [InlineData(BacnetPropertyStatesChoice.NetworkType, 47)]
    [InlineData(BacnetPropertyStatesChoice.NetworkNumberQuality, 48)]
    [InlineData(BacnetPropertyStatesChoice.LiftFault, 57)]
    [InlineData(BacnetPropertyStatesChoice.AuditOperation, 60)]
    public void PropertyStatesChoice_MatchesStandardContextTags(BacnetPropertyStatesChoice choice, byte expectedTag)
    {
        Assert.Equal(expectedTag, (byte)choice);
    }

    [Fact]
    public void PropertyStates_FromRaw_KeepsChoice()
    {
        var state = BacnetPropertyStates.FromRaw(BacnetPropertyStatesChoice.LiftCarMode, 3);
        Assert.Equal(BacnetPropertyStatesChoice.LiftCarMode, state.Choice);
        Assert.Equal(3u, state.RawUintValue);
        Assert.Throws<ArgumentException>(() => BacnetPropertyStates.FromRaw(BacnetPropertyStatesChoice.IntegerValue, 1));
    }

    // ---------------- BacnetPropertyIdentifier ----------------

    [Fact]
    public void PropertyIdentifier_HoldsFullProprietaryRange()
    {
        var id = (BacnetPropertyIdentifier)4194303u;
        Assert.Equal(4194303u, (uint)id);
    }

    // ---------------- BacnetTime ----------------

    [Fact]
    public void Time_Hour24_IsRejected()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => new BacnetTime(24, 0, 0, 0));
        _ = new BacnetTime(23, 59, 59, 99);
    }

    [Fact]
    public void Time_FromTimeSpan_RejectsOutOfDayValues()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => BacnetTime.FromTimeSpan(TimeSpan.FromMinutes(-1)));
        Assert.Throws<ArgumentOutOfRangeException>(() => BacnetTime.FromTimeSpan(TimeSpan.FromHours(24)));
        Assert.Equal(new BacnetTime(13, 5, 7, 12), BacnetTime.FromTimeSpan(new TimeSpan(0, 13, 5, 7, 120)));
    }

    // ---------------- BacnetDate ----------------

    [Fact]
    public void Date_AnyMonday_IsNotUnspecified()
    {
        var anyMonday = new BacnetDate(255, 255, 255, 1);
        Assert.False(anyMonday.IsUnspecified);
        Assert.True(new BacnetDate(255, 255, 255, 255).IsUnspecified);
        Assert.Contains("Monday", anyMonday.ToString());
    }

    [Theory]
    [InlineData(BacnetDate.OddDays)]
    [InlineData(BacnetDate.EvenDays)]
    [InlineData(BacnetDate.LastDayOfMonth)]
    public void Date_SpecialDayValues_AreAccepted(byte day)
    {
        var date = new BacnetDate(255, 255, day, 255);
        Assert.Equal(day, date.Day);
    }

    [Fact]
    public void Date_ZeroAndOutOfRangeFields_AreRejected()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => new BacnetDate(126, 0, 1, 1));
        Assert.Throws<ArgumentOutOfRangeException>(() => new BacnetDate(126, 1, 0, 1));
        Assert.Throws<ArgumentOutOfRangeException>(() => new BacnetDate(126, 1, 1, 0));
        Assert.Throws<ArgumentOutOfRangeException>(() => new BacnetDate(126, 1, 35, 1));
    }

    [Fact]
    public void Date_FromDateTime_MapsSundayTo7_AndRejectsOutOfRangeYears()
    {
        var sunday = BacnetDate.FromDateTime(new DateTime(2026, 6, 28));
        Assert.Equal(7, sunday.DayOfWeek);
        Assert.Throws<ArgumentOutOfRangeException>(() => BacnetDate.FromDateTime(new DateTime(1899, 12, 31)));
        Assert.Throws<ArgumentOutOfRangeException>(() => BacnetDate.FromDateTime(new DateTime(2155, 1, 1)));
    }

    // ---------------- BacnetDateTime ----------------

    [Fact]
    public void DateTime_TryToDateTime_RejectsWildcardYear()
    {
        var dt = new BacnetDateTime(new BacnetDate(255, 5, 10, 255), new BacnetTime(10, 0, 0, 0));
        Assert.False(dt.TryToDateTime(out _));
    }

    [Fact]
    public void DateTime_TryToDateTime_RejectsPatternsAndWildcardTime()
    {
        Assert.False(new BacnetDateTime(new BacnetDate(126, BacnetDate.OddMonths, 1, 255), new BacnetTime(1, 0, 0, 0)).TryToDateTime(out _));
        Assert.False(new BacnetDateTime(new BacnetDate(126, 1, BacnetDate.LastDayOfMonth, 255), new BacnetTime(1, 0, 0, 0)).TryToDateTime(out _));
        Assert.False(new BacnetDateTime(new BacnetDate(126, 1, 1, 255), new BacnetTime(255, 0, 0, 0)).TryToDateTime(out _));
    }

    [Fact]
    public void DateTime_TryToDateTime_AcceptsUnspecifiedHundredths()
    {
        var dt = new BacnetDateTime(new BacnetDate(126, 3, 15, 255), new BacnetTime(8, 30, 0, 255));
        Assert.True(dt.TryToDateTime(out var result));
        Assert.Equal(new DateTime(2026, 3, 15, 8, 30, 0), result);
    }

    // ---------------- BacnetBitString ----------------

    [Fact]
    public void BitString_FromWireBytes_RejectsUnusedBitsAbove7()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => BacnetBitString.FromWireBytes(8, new byte[] { 0xFF, 0xFF }));
    }

    [Fact]
    public void BitString_65Bits_RoundTripsThroughWireBytes()
    {
        // 65 bits: 9 data bytes, 7 unused bits. Set bits 0, 63 and 64.
        var original = BacnetBitString.CreateEmpty(65).WithBitSet(0).WithBitSet(63).WithBitSet(64);
        Assert.Equal(9, original.ByteCount);
        Assert.Equal(7, original.UnusedBits);

        var wire = new byte[original.ByteCount];
        original.CopyWireBytesTo(wire);
        Assert.Equal(0x80, wire[0]);
        Assert.Equal(0x01, wire[7]);
        Assert.Equal(0x80, wire[8]);

        var decoded = BacnetBitString.FromWireBytes(original.UnusedBits, wire);
        Assert.Equal(original, decoded);
        Assert.Equal(original.GetHashCode(), decoded.GetHashCode());
        Assert.True(decoded[64]);
        Assert.False(decoded[1]);
    }

    [Fact]
    public void BitString_LongForm_IgnoresPaddingBitsForEquality()
    {
        var clean = new byte[9];
        clean[8] = 0x80;
        var dirty = (byte[])clean.Clone();
        dirty[8] |= 0x7F; // padding bits set by a sloppy sender

        Assert.Equal(BacnetBitString.FromWireBytes(7, clean), BacnetBitString.FromWireBytes(7, dirty));
    }

    [Fact]
    public void BitString_LongForm_WithBitCleared_DoesNotMutateOriginal()
    {
        var original = BacnetBitString.CreateEmpty(70).WithBitSet(68);
        var cleared = original.WithBitCleared(68);
        Assert.True(original[68]);
        Assert.False(cleared[68]);
    }

    [Fact]
    public void BitString_Parse_RejectsInvalidCharacters()
    {
        Assert.Equal(BacnetBitString.FromBits([true, false, true]), BacnetBitString.Parse("[1, 0, 1]"));
        Assert.Throws<FormatException>(() => BacnetBitString.Parse("abc"));
    }

    [Fact]
    public void ToBitString_WithMoreThan64Bits_DoesNotWrap()
    {
        var bs = BacnetObjectTypesSupported.AnalogInput.ToBitString(bitCount: 65);
        Assert.Equal(65, bs.BitCount);
        Assert.True(bs[0]);
        Assert.False(bs[64]);
    }

    // ---------------- BacnetObjectId ----------------

    [Fact]
    public void ObjectId_RejectsTypeAbove1023()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => new BacnetObjectId((BacnetObjectType)1024, 1));
        var proprietary = new BacnetObjectId((BacnetObjectType)1023, BacnetObjectId.MaxInstance);
        Assert.Equal(1023u, (uint)proprietary.Type);
        Assert.Equal(BacnetObjectId.MaxInstance, proprietary.Instance);
    }

    [Fact]
    public void ObjectId_Parse_RoundTripsAndRejectsBadInput()
    {
        var id = new BacnetObjectId(BacnetObjectType.ColorTemperature, 7);
        Assert.Equal(id, BacnetObjectId.Parse(id.ToString()));
        Assert.Equal(new BacnetObjectId((BacnetObjectType)130, 5), BacnetObjectId.Parse("130:5"));
        Assert.Throws<FormatException>(() => BacnetObjectId.Parse("NotAType:1"));
        Assert.Throws<FormatException>(() => BacnetObjectId.Parse("AnalogInput:-1"));
        Assert.Throws<ArgumentOutOfRangeException>(() => BacnetObjectId.Parse("2000:1"));
    }

    // ---------------- BacnetOptional ----------------

    [Fact]
    public void Optional_Default_IsNull()
    {
        Assert.True(default(BacnetOptional<uint>).IsNull);
        Assert.True(default(BacnetOptionalUnsigned).IsNull);
        Assert.True(default(BacnetOptionalReal).IsNull);
        Assert.Equal(BacnetOptionalUnsigned.Null, default(BacnetOptionalUnsigned));
        Assert.False(BacnetOptionalUnsigned.FromValue(0).IsNull);
        Assert.NotEqual(BacnetOptionalUnsigned.Null, BacnetOptionalUnsigned.FromValue(0));
    }

    // ---------------- BacnetValue ----------------

    [Fact]
    public void Value_FromUnsigned64_KeepsUintWhenItFits()
    {
        Assert.IsType<uint>(BacnetValue.FromUnsigned(5UL).RawValue);
        var big = BacnetValue.FromUnsigned(ulong.MaxValue);
        Assert.IsType<ulong>(big.RawValue);
        Assert.True(big.TryGetUnsigned(out var value));
        Assert.Equal(ulong.MaxValue, value);
    }

    [Fact]
    public void Value_FromSigned64_KeepsIntWhenItFits()
    {
        Assert.IsType<int>(BacnetValue.FromSigned(-5L).RawValue);
        var big = BacnetValue.FromSigned(long.MinValue);
        Assert.IsType<long>(big.RawValue);
        Assert.True(big.TryGetSigned(out var value));
        Assert.Equal(long.MinValue, value);
    }

    // ---------------- Services ----------------

    [Fact]
    public void WriteProperty_FromMultipleValues_CarriesAList()
    {
        var pv = new BacnetPropertyValue(
            new BacnetPropertyReference(BacnetPropertyIdentifier.StateText),
            new[] { BacnetValue.FromString("Off"), BacnetValue.FromString("On") },
            BacnetPriority.None);

        var request = new BacnetConfirmedServiceRequest.WriteProperty(new BacnetObjectId(BacnetObjectType.MultiStateValue, 1), pv);

        Assert.Equal(BacnetApplicationTags.ContextSpecificEncoded, request.PropertyValue.Tag);
        var values = Assert.IsType<BacnetValue[]>(request.PropertyValue.RawValue);
        Assert.Equal(2, values.Length);
        Assert.Null(request.Priority);
    }

    [Fact]
    public void WriteGroup_RejectsPriorityNone()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() =>
            new BacnetUnconfirmedServiceRequest.WriteGroup(1, BacnetPriority.None, Array.Empty<BacnetGroupChannelValue>()));
    }

    // ---------------- Error PDU ----------------

    [Fact]
    public void ErrorPdu_CarriesElementError()
    {
        var error = new BacnetElementError(new BacnetError(BacnetErrorClass.Property, BacnetErrorCode.WriteAccessDenied), 3);
        var pdu = new BacnetPdu.ErrorPdu(9, BacnetConfirmedServiceChoice.AddListElement, error);

        Assert.Equal(error.Error, pdu.Error);
        Assert.Equal(3u, pdu.ElementError!.Value.FirstFailedElementNumber);
        Assert.Throws<ArgumentException>(() => new BacnetPdu.ErrorPdu(9, BacnetConfirmedServiceChoice.ReadProperty, error));
    }

    [Fact]
    public void ErrorCode_IncludesSecureConnectCodes()
    {
        Assert.Equal(143, (int)BacnetErrorCode.BvlcFunctionUnknown);
        Assert.Equal(205, (int)BacnetErrorCode.ReferencedPortInError);
        Assert.Equal(229, (int)BacnetErrorCode.InvalidToken);
    }
}
