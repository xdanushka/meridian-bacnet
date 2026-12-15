using Bacnet.Core;

namespace Bacnet.Client.Database.EventEnrollment;

public static class EventEnrollmentTypeMapper
{
    public static BacnetEventType ToEventType(BacnetEventParameter parameters) =>
        parameters.Choice switch
        {
            BacnetEventParameterChoice.ChangeOfBitstring => BacnetEventType.ChangeOfBitstring,
            BacnetEventParameterChoice.ChangeOfState => BacnetEventType.ChangeOfState,
            BacnetEventParameterChoice.ChangeOfValue => BacnetEventType.ChangeOfValue,
            BacnetEventParameterChoice.CommandFailure => BacnetEventType.CommandFailure,
            BacnetEventParameterChoice.FloatingLimit => BacnetEventType.FloatingLimit,
            BacnetEventParameterChoice.OutOfRange => BacnetEventType.OutOfRange,
            BacnetEventParameterChoice.ChangeOfLifeSafety => BacnetEventType.ChangeOfLifeSafety,
            BacnetEventParameterChoice.Extended => BacnetEventType.Extended,
            BacnetEventParameterChoice.BufferReady => BacnetEventType.BufferReady,
            BacnetEventParameterChoice.UnsignedRange => BacnetEventType.UnsignedRange,
            BacnetEventParameterChoice.AccessEvent => BacnetEventType.AccessEvent,
            BacnetEventParameterChoice.DoubleOutOfRange => BacnetEventType.DoubleOutOfRange,
            BacnetEventParameterChoice.SignedOutOfRange => BacnetEventType.SignedOutOfRange,
            BacnetEventParameterChoice.UnsignedOutOfRange => BacnetEventType.UnsignedOutOfRange,
            BacnetEventParameterChoice.ChangeOfCharacterstring => BacnetEventType.ChangeOfCharacterstring,
            BacnetEventParameterChoice.ChangeOfStatusFlags => BacnetEventType.ChangeOfStatusFlags,
            BacnetEventParameterChoice.None => BacnetEventType.None,
            BacnetEventParameterChoice.ChangeOfDiscreteValue => BacnetEventType.ChangeOfDiscreteValue,
            BacnetEventParameterChoice.ChangeOfTimer => BacnetEventType.ChangeOfTimer,
            _ => BacnetEventType.None
        };

    public static BacnetFaultType ToFaultType(BacnetFaultParameter parameters) =>
        parameters.Choice switch
        {
            BacnetFaultType.None => BacnetFaultType.None,
            BacnetFaultType.FaultCharacterstring => BacnetFaultType.FaultCharacterstring,
            BacnetFaultType.FaultExtended => BacnetFaultType.FaultExtended,
            BacnetFaultType.FaultLifeSafety => BacnetFaultType.FaultLifeSafety,
            BacnetFaultType.FaultState => BacnetFaultType.FaultState,
            BacnetFaultType.FaultStatusFlags => BacnetFaultType.FaultStatusFlags,
            BacnetFaultType.FaultOutOfRange => BacnetFaultType.FaultOutOfRange,
            BacnetFaultType.FaultListed => BacnetFaultType.FaultListed,
            _ => BacnetFaultType.None
        };
}
