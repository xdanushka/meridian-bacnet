using Bacnet.Core;
namespace Bacnet.Client.Database;
/// <summary>
/// Creates the objects of a local device's database, and says which object types the
/// application supports. Applications choose (or write) the factory; the database and the
/// CreateObject service ask it instead of a fixed list.
/// </summary>
public interface IBacnetObjectFactory
{
    /// <summary>Creates an object of the identifier's type.</summary>
    BacnetObjectBase CreateObject(BacnetObjectId objectId, BacnetObjectDatabase database);

    /// <summary>True when objects of this type can exist in the database (loaded from configuration). Default: every type.</summary>
    bool IsSupported(BacnetObjectType type) => true;

    /// <summary>True when a client may create objects of this type with CreateObject. Default: every supported type except Device.</summary>
    bool CanCreate(BacnetObjectType type) => type != BacnetObjectType.Device && IsSupported(type);
}