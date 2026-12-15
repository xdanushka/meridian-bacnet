using System;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Bacnet.Core;
using Bacnet.Client.Database.Properties;

namespace Bacnet.Client.Database;

/// <summary>
/// Implements the standard BACnet Command Object (Clause 12.8).
/// </summary>
public class CommandObject : BacnetObjectBase
{
    private readonly BacnetObjectDatabase _database;
    private CancellationTokenSource? _activeSequenceCts;
    private readonly object _lock = new();

    public CommandObject(BacnetObjectId objectId, BacnetObjectDatabase database)
        : base(objectId)
    {
        _database = database;

        // Register standard Command Object properties
        AddProperty(new SimpleBacnetProperty<uint>(BacnetPropertyIdentifier.PresentValue, this, 0, BacnetApplicationTags.UnsignedInt, BacnetPropertyAccess.Writable));
        AddProperty(new SimpleBacnetProperty<bool>(BacnetPropertyIdentifier.InProcess, this, false, BacnetApplicationTags.Boolean, BacnetPropertyAccess.ReadOnly));
        AddProperty(new SimpleBacnetProperty<bool>(BacnetPropertyIdentifier.AllWritesSuccessful, this, true, BacnetApplicationTags.Boolean, BacnetPropertyAccess.ReadOnly));
        AddProperty(new ActionProperty(this));
        
        // ActionText is an optional BACnetARRAY of CharacterString. We initialize it to empty.
        AddProperty(new SimpleBacnetProperty<string[]>(BacnetPropertyIdentifier.ActionText, this, [], BacnetApplicationTags.ContextSpecificEncoded, BacnetPropertyAccess.Writable));
        
        AddProperty(new StatusFlagsProperty(this));
        AddProperty(new ReliabilityProperty(this, BacnetReliability.NoFaultDetected));
        AddProperty(new OutOfServiceProperty(this));
    }

    protected override void OnPropertyChanged(
        BacnetPropertyIdentifier propertyId,
        BacnetValue? oldValue,
        BacnetValue newValue)
    {
        base.OnPropertyChanged(propertyId, oldValue, newValue);

        if (propertyId == BacnetPropertyIdentifier.PresentValue)
        {
            var value = newValue.RawValue;
            if (value != null)
            {
                uint seqNumber = Convert.ToUInt32(value);
                ExecuteActionSequence(seqNumber);
            }
        }
    }

    private void ExecuteActionSequence(uint seqNumber)
    {
        if (seqNumber == 0)
        {
            // Writing a value of 0 to the Present_Value property shall have no effect or stops sequence?
            // "Writing a value of 0 to the Present_Value property shall have no effect on the Command object's operation."
            return;
        }

        lock (_lock)
        {
            _activeSequenceCts?.Cancel();
            _activeSequenceCts = new CancellationTokenSource();
            var token = _activeSequenceCts.Token;

            Task.Run(async () =>
            {
                try
                {
                    // Set InProcess to true
                    SetProperty(BacnetPropertyIdentifier.InProcess, BacnetValue.FromBoolean(true));
                    SetProperty(BacnetPropertyIdentifier.AllWritesSuccessful, BacnetValue.FromBoolean(true));

                    var actionProp = GetProperty(BacnetPropertyIdentifier.Action) as ActionProperty;
                    var actionLists = actionProp?.Value ?? Array.Empty<BacnetActionList>();

                    // 1-based index (Present_Value = 1 refers to index 0)
                    if (seqNumber <= actionLists.Length)
                    {
                        var sequence = actionLists[seqNumber - 1];
                        bool allSuccessful = true;

                        foreach (var command in sequence.Commands)
                        {
                            token.ThrowIfCancellationRequested();

                            bool success = await ExecuteSingleCommandAsync(command, token);

                            // Note: Mutating the action command's writeSuccessful state in the array is not strictly
                            // required on the wire, but updating it in the properties represents the live status.
                            // We can update the Action property internally so when read, it reflects the command status.
                            
                            if (!success)
                            {
                                allSuccessful = false;
                                if (command.QuitOnFailure)
                                {
                                    break;
                                }
                            }

                            if (command.PostDelay.HasValue && command.PostDelay.Value > 0)
                            {
                                await Task.Delay((int)command.PostDelay.Value * 1000, token);
                            }
                        }

                        SetProperty(BacnetPropertyIdentifier.AllWritesSuccessful, BacnetValue.FromBoolean(allSuccessful));
                    }
                    else
                    {
                        // Invalid sequence number
                        SetProperty(BacnetPropertyIdentifier.AllWritesSuccessful, BacnetValue.FromBoolean(false));
                    }
                }
                catch (OperationCanceledException)
                {
                    // Sequence aborted/cancelled
                }
                catch (Exception)
                {
                    SetProperty(BacnetPropertyIdentifier.AllWritesSuccessful, BacnetValue.FromBoolean(false));
                }
                finally
                {
                    SetProperty(BacnetPropertyIdentifier.InProcess, BacnetValue.FromBoolean(false));
                }
            }, token);
        }
    }

    private async Task<bool> ExecuteSingleCommandAsync(BacnetActionCommand command, CancellationToken token)
    {
        // Check if target device is local device or omitted
        bool isLocal = !command.DeviceIdentifier.HasValue ||
                       (_database.GetAllObjects().OfType<DeviceObject>().FirstOrDefault()?.ObjectId == command.DeviceIdentifier.Value);

        if (isLocal)
        {
            var targetObj = _database.GetObject(command.ObjectIdentifier);
            if (targetObj != null)
            {
                try
                {
                    uint? priority = command.Priority.HasValue && command.Priority.Value != BacnetPriority.None 
                        ? (uint?)command.Priority.Value 
                        : null;

                    // Write property locally
                    targetObj.WriteProperty(command.PropertyIdentifier, command.PropertyValue, priority);
                    return true;
                }
                catch (Exception)
                {
                    return false;
                }
            }
        }

        // Remote device writes not supported by Database, returning false
        return false;
    }
}
