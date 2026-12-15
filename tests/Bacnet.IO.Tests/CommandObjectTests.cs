using System;
using System.Linq;
using System.Threading.Tasks;
using Bacnet.Core;
using Bacnet.Client.Database;
using Bacnet.Client.Database.Properties;
using Bacnet.IO;
using Bacnet.IO.Codecs;
using Xunit;

namespace Bacnet.IO.Tests;

public class CommandObjectTests
{
    [Fact]
    public void Codec_ActionCommandRoundtrip_ShouldWork()
    {
        var targetObj = new BacnetObjectId(BacnetObjectType.AnalogValue, 1);
        var targetValue = BacnetValue.FromReal(25.5f);
        
        var command = new BacnetActionCommand(
            objectIdentifier: targetObj,
            propertyIdentifier: BacnetPropertyIdentifier.PresentValue,
            propertyValue: targetValue,
            quitOnFailure: true,
            writeSuccessful: false,
            deviceIdentifier: new BacnetObjectId(BacnetObjectType.Device, 100),
            propertyArrayIndex: 1,
            priority: BacnetPriority.ManualOperator,
            postDelay: 5
        );

        byte[] buffer = new byte[512];
        var writer = new BacnetWriter(buffer);
        Assert.True(BacnetActionCommandCodec.TryEncode(ref writer, command));

        var reader = new BacnetReader(buffer.AsSpan(0, writer.WrittenBytes));
        Assert.True(BacnetActionCommandCodec.TryDecode(ref reader, out var decoded));

        Assert.Equal(command.ObjectIdentifier, decoded.ObjectIdentifier);
        Assert.Equal(command.PropertyIdentifier, decoded.PropertyIdentifier);
        Assert.Equal(command.PropertyValue.RawValue, decoded.PropertyValue.RawValue);
        Assert.Equal(command.QuitOnFailure, decoded.QuitOnFailure);
        Assert.Equal(command.WriteSuccessful, decoded.WriteSuccessful);
        Assert.Equal(command.DeviceIdentifier, decoded.DeviceIdentifier);
        Assert.Equal(command.PropertyArrayIndex, decoded.PropertyArrayIndex);
        Assert.Equal(command.Priority, decoded.Priority);
        Assert.Equal(command.PostDelay, decoded.PostDelay);
    }

    [Fact]
    public void Codec_ActionListRoundtrip_ShouldWork()
    {
        var targetObj = new BacnetObjectId(BacnetObjectType.AnalogValue, 1);
        var targetValue = BacnetValue.FromReal(25.5f);
        
        var command1 = new BacnetActionCommand(
            objectIdentifier: targetObj,
            propertyIdentifier: BacnetPropertyIdentifier.PresentValue,
            propertyValue: targetValue,
            quitOnFailure: true,
            writeSuccessful: false
        );

        var command2 = new BacnetActionCommand(
            objectIdentifier: new BacnetObjectId(BacnetObjectType.BinaryValue, 2),
            propertyIdentifier: BacnetPropertyIdentifier.PresentValue,
            propertyValue: BacnetValue.FromBoolean(true),
            quitOnFailure: false,
            writeSuccessful: true
        );

        var actionList = new BacnetActionList(new[] { command1, command2 });
        var actionLists = new[] { actionList };

        byte[] buffer = new byte[1024];
        var writer = new BacnetWriter(buffer);
        
        // Encode Action property as context-specific [0] wrapped array
        Assert.True(writer.TryWriteOpeningTag(0));
        Assert.True(BacnetActionListCodec.TryEncode(ref writer, actionList));
        Assert.True(writer.TryWriteClosingTag(0));

        var reader = new BacnetReader(buffer.AsSpan(0, writer.WrittenBytes));
        Assert.True(reader.TryReadOpeningTag(0));
        Assert.True(BacnetActionListCodec.TryDecode(ref reader, out var decodedList));
        Assert.True(reader.TryReadClosingTag(0));

        Assert.Equal(actionList.Commands.Length, decodedList.Commands.Length);
        Assert.Equal(actionList.Commands[0].ObjectIdentifier, decodedList.Commands[0].ObjectIdentifier);
        Assert.Equal(actionList.Commands[1].ObjectIdentifier, decodedList.Commands[1].ObjectIdentifier);
    }

    [Fact]
    public async Task CommandObject_Execution_ShouldExecuteCommandsInSequence()
    {
        var database = new BacnetObjectDatabase(new BacnetObjectFactory());
        
        // 1. Create a Device Object and Analog Value Object to target
        var devId = new BacnetObjectId(BacnetObjectType.Device, 100);
        database.AddOrUpdateObject(devId, "Local Device");
        
        var avId = new BacnetObjectId(BacnetObjectType.AnalogValue, 1);
        database.AddOrUpdateObject(avId, "Target AV");
        var avObj = database.GetObject(avId) as AnalogValueObject;
        Assert.NotNull(avObj);

        // 2. Create the Command Object directly (not registered in simulator factory)
        var cmdId = new BacnetObjectId(BacnetObjectType.Command, 1);
        var cmdObj = new CommandObject(cmdId, database);
        database.AddOrUpdateObject(cmdObj);

        // Define a sequence to write 42.0 to target AV, and wait 0 delay
        var cmd1 = new BacnetActionCommand(
            objectIdentifier: avId,
            propertyIdentifier: BacnetPropertyIdentifier.PresentValue,
            propertyValue: BacnetValue.FromReal(42.0f),
            quitOnFailure: true,
            writeSuccessful: false,
            postDelay: 0
        );

        var actionList = new BacnetActionList(new[] { cmd1 });
        cmdObj.SetProperty(BacnetPropertyIdentifier.Action, new BacnetValue(BacnetApplicationTags.ContextSpecificEncoded, new[] { actionList }));

        // 3. Trigger command sequence by writing Present_Value = 1
        cmdObj.WriteProperty(BacnetPropertyIdentifier.PresentValue, BacnetValue.FromUnsigned(1));

        // Wait a short time for background task to execute
        await Task.Delay(100);

        // Check if value was updated
        var val = avObj.GetPropertyValue(BacnetPropertyIdentifier.PresentValue);
        Assert.NotNull(val);
        Assert.Equal(42.0f, (float)val.Value.RawValue!);

        // Verify status flags
        Assert.False((bool)cmdObj.GetPropertyValue(BacnetPropertyIdentifier.InProcess)!.Value.RawValue!);
        Assert.True((bool)cmdObj.GetPropertyValue(BacnetPropertyIdentifier.AllWritesSuccessful)!.Value.RawValue!);
    }

    [Fact]
    public async Task CommandObject_QuitOnFailure_ShouldAbortSequence()
    {
        var database = new BacnetObjectDatabase(new BacnetObjectFactory());
        var devId = new BacnetObjectId(BacnetObjectType.Device, 100);
        database.AddOrUpdateObject(devId, "Local Device");

        // Target AV (readonly present value? No, AV present value is commandable but writable in simulator)
        var avId = new BacnetObjectId(BacnetObjectType.AnalogValue, 1);
        database.AddOrUpdateObject(avId, "Target AV");
        var avObj = database.GetObject(avId) as AnalogValueObject;
        
        var cmdId = new BacnetObjectId(BacnetObjectType.Command, 1);
        var cmdObj = new CommandObject(cmdId, database);
        database.AddOrUpdateObject(cmdObj);

        // Command 1 writes to a non-existent object (will fail)
        var cmd1 = new BacnetActionCommand(
            objectIdentifier: new BacnetObjectId(BacnetObjectType.AnalogInput, 999), // missing
            propertyIdentifier: BacnetPropertyIdentifier.PresentValue,
            propertyValue: BacnetValue.FromReal(10f),
            quitOnFailure: true, // should quit immediately on failure
            writeSuccessful: false
        );

        // Command 2 writes 42.0 to existing AV
        var cmd2 = new BacnetActionCommand(
            objectIdentifier: avId,
            propertyIdentifier: BacnetPropertyIdentifier.PresentValue,
            propertyValue: BacnetValue.FromReal(42f),
            quitOnFailure: false,
            writeSuccessful: false
        );

        var actionList = new BacnetActionList(new[] { cmd1, cmd2 });
        cmdObj.SetProperty(BacnetPropertyIdentifier.Action, new BacnetValue(BacnetApplicationTags.ContextSpecificEncoded, new[] { actionList }));

        // Trigger sequence
        cmdObj.WriteProperty(BacnetPropertyIdentifier.PresentValue, BacnetValue.FromUnsigned(1));

        await Task.Delay(100);

        // Target AV should NOT be updated because sequence was aborted
        var val = avObj.GetPropertyValue(BacnetPropertyIdentifier.PresentValue);
        Assert.NotNull(val);
        Assert.NotEqual(42.0f, (float)val.Value.RawValue!);

        // AllWritesSuccessful should be false
        Assert.False((bool)cmdObj.GetPropertyValue(BacnetPropertyIdentifier.AllWritesSuccessful)!.Value.RawValue!);
    }

    [Fact]
    public void Codec_ActionTextRoundtrip_ShouldWork()
    {
        var actionTexts = new[] { "Action 1", "Action 2", "Action 3" };
        var val = new BacnetValue(BacnetApplicationTags.ContextSpecificEncoded, actionTexts);

        byte[] buffer = new byte[1024];
        var writer = new BacnetWriter(buffer);
        Assert.True(BacnetValueCodec.TryWriteApplicationValue(ref writer, val));

        var reader = new BacnetReader(buffer.AsSpan(0, writer.WrittenBytes));
        Assert.True(BacnetContextValueCodec.TryDecode(ref reader, BacnetPropertyIdentifier.ActionText, out var decodedVal));
        Assert.NotNull(decodedVal);
        Assert.Equal(BacnetApplicationTags.ContextSpecificEncoded, decodedVal.Value.Tag);
        
        var decodedTexts = (string[])decodedVal.Value.RawValue;
        Assert.Equal(actionTexts.Length, decodedTexts.Length);
        Assert.Equal(actionTexts[0], decodedTexts[0]);
        Assert.Equal(actionTexts[1], decodedTexts[1]);
        Assert.Equal(actionTexts[2], decodedTexts[2]);
    }
}
