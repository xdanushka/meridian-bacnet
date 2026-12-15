using System;
using System.Collections.Generic;
using Bacnet.Client.Exceptions;
using Bacnet.Core;

namespace Bacnet.Client.Database;

/// <summary>
/// Applies AddListElement / RemoveListElement to BACnet LIST properties.
/// </summary>
public static class ListElementService
{
    public static bool IsListProperty(BacnetPropertyIdentifier propertyId) =>
        propertyId is BacnetPropertyIdentifier.RecipientList
            or BacnetPropertyIdentifier.DateList
            or BacnetPropertyIdentifier.ExceptionSchedule;

    public static bool TryAdd(
        BacnetObjectDatabase database,
        BacnetObjectId objectId,
        BacnetPropertyIdentifier propertyId,
        uint? arrayIndex,
        ReadOnlyMemory<BacnetValue> listOfElements,
        out BacnetError? error)
    {
        if (!TryResolveList(database, objectId, propertyId, arrayIndex, out var obj, out error))
            return false;

        try
        {
            if (propertyId == BacnetPropertyIdentifier.DateList)
            {
                if (!TryCollect(listOfElements, out BacnetCalendarEntry[] added, out error))
                    return false;
                var current = GetArray<BacnetCalendarEntry>(obj, propertyId);
                obj.WriteProperty(propertyId, Wrap(Concat(current, added)));
                return true;
            }

            if (propertyId == BacnetPropertyIdentifier.RecipientList)
            {
                if (!TryCollect(listOfElements, out BacnetDestination[] added, out error))
                    return false;
                var current = GetArray<BacnetDestination>(obj, propertyId);
                obj.WriteProperty(propertyId, Wrap(Concat(current, added)));
                return true;
            }

            if (propertyId == BacnetPropertyIdentifier.ExceptionSchedule)
            {
                if (!TryCollect(listOfElements, out BacnetSpecialEvent[] added, out error))
                    return false;
                var current = GetArray<BacnetSpecialEvent>(obj, propertyId);
                obj.WriteProperty(propertyId, Wrap(Concat(current, added)));
                return true;
            }

            error = new BacnetError(BacnetErrorClass.Property, BacnetErrorCode.PropertyIsNotAList);
            return false;
        }
        catch (BacnetPropertyWriteException ex)
        {
            error = new BacnetError(ex.ErrorClass, ex.ErrorCode);
            return false;
        }
        catch (Exception)
        {
            error = new BacnetError(BacnetErrorClass.Resources, BacnetErrorCode.NoSpaceToAddListElement);
            return false;
        }
    }

    public static bool TryRemove(
        BacnetObjectDatabase database,
        BacnetObjectId objectId,
        BacnetPropertyIdentifier propertyId,
        uint? arrayIndex,
        ReadOnlyMemory<BacnetValue> listOfElements,
        out BacnetError? error)
    {
        if (!TryResolveList(database, objectId, propertyId, arrayIndex, out var obj, out error))
            return false;

        try
        {
            if (propertyId == BacnetPropertyIdentifier.DateList)
            {
                if (!TryCollect(listOfElements, out BacnetCalendarEntry[] removed, out error))
                    return false;
                if (!TryRemoveMatches(GetArray<BacnetCalendarEntry>(obj, propertyId), removed, out var remaining, out error))
                    return false;
                obj.WriteProperty(propertyId, Wrap(remaining));
                return true;
            }

            if (propertyId == BacnetPropertyIdentifier.RecipientList)
            {
                if (!TryCollect(listOfElements, out BacnetDestination[] removed, out error))
                    return false;
                if (!TryRemoveMatches(GetArray<BacnetDestination>(obj, propertyId), removed, out var remaining, out error))
                    return false;
                obj.WriteProperty(propertyId, Wrap(remaining));
                return true;
            }

            if (propertyId == BacnetPropertyIdentifier.ExceptionSchedule)
            {
                if (!TryCollect(listOfElements, out BacnetSpecialEvent[] removed, out error))
                    return false;
                if (!TryRemoveMatches(GetArray<BacnetSpecialEvent>(obj, propertyId), removed, out var remaining, out error))
                    return false;
                obj.WriteProperty(propertyId, Wrap(remaining));
                return true;
            }

            error = new BacnetError(BacnetErrorClass.Property, BacnetErrorCode.PropertyIsNotAList);
            return false;
        }
        catch (BacnetPropertyWriteException ex)
        {
            error = new BacnetError(ex.ErrorClass, ex.ErrorCode);
            return false;
        }
        catch (Exception)
        {
            error = new BacnetError(BacnetErrorClass.Property, BacnetErrorCode.Other);
            return false;
        }
    }

    private static bool TryResolveList(
        BacnetObjectDatabase database,
        BacnetObjectId objectId,
        BacnetPropertyIdentifier propertyId,
        uint? arrayIndex,
        out BacnetObjectBase obj,
        out BacnetError? error)
    {
        error = null;
        var found = database.GetObject(objectId);
        if (found == null)
        {
            obj = null!;
            error = new BacnetError(BacnetErrorClass.Object, BacnetErrorCode.UnknownObject);
            return false;
        }

        obj = found;

        var prop = obj.GetProperty(propertyId);
        if (prop == null)
        {
            error = new BacnetError(BacnetErrorClass.Property, BacnetErrorCode.UnknownProperty);
            return false;
        }

        if (obj.GetPropertyAccess(propertyId) == BacnetPropertyAccess.ReadOnly)
        {
            error = new BacnetError(BacnetErrorClass.Property, BacnetErrorCode.WriteAccessDenied);
            return false;
        }

        if (arrayIndex.HasValue && (IsListProperty(propertyId) || !prop.IsArray))
        {
            error = new BacnetError(BacnetErrorClass.Property, BacnetErrorCode.PropertyIsNotAnArray);
            return false;
        }

        if (!IsListProperty(propertyId))
        {
            error = new BacnetError(BacnetErrorClass.Property, BacnetErrorCode.PropertyIsNotAList);
            return false;
        }

        return true;
    }

    private static bool TryCollect<T>(ReadOnlyMemory<BacnetValue> values, out T[] elements, out BacnetError? error)
    {
        var list = new List<T>();
        foreach (var value in values.Span)
        {
            if (value.RawValue is T item)
            {
                list.Add(item);
            }
            else if (value.RawValue is T[] items)
            {
                list.AddRange(items);
            }
            else
            {
                elements = Array.Empty<T>();
                error = new BacnetError(BacnetErrorClass.Property, BacnetErrorCode.InvalidDataType);
                return false;
            }
        }

        elements = list.ToArray();
        error = null;
        return true;
    }

    private static bool TryRemoveMatches<T>(T[] current, T[] toRemove, out T[] remaining, out BacnetError? error)
        where T : IEquatable<T>
    {
        var list = new List<T>(current);
        foreach (var item in toRemove)
        {
            int index = list.FindIndex(existing => existing.Equals(item));
            if (index < 0)
            {
                remaining = current;
                error = new BacnetError(BacnetErrorClass.Property, BacnetErrorCode.ListElementNotFound);
                return false;
            }

            list.RemoveAt(index);
        }

        remaining = list.ToArray();
        error = null;
        return true;
    }

    private static T[] GetArray<T>(BacnetObjectBase obj, BacnetPropertyIdentifier propertyId)
    {
        var value = obj.GetPropertyValue(propertyId);
        return value?.RawValue is T[] array ? array : Array.Empty<T>();
    }

    private static T[] Concat<T>(T[] first, T[] second)
    {
        var result = new T[first.Length + second.Length];
        Array.Copy(first, result, first.Length);
        Array.Copy(second, 0, result, first.Length, second.Length);
        return result;
    }

    private static BacnetValue Wrap(object array) =>
        new(BacnetApplicationTags.ContextSpecificEncoded, array);
}
