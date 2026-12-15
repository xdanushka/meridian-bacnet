using System;
using System.IO;
using Bacnet.Core;
using Bacnet.Client.Database.Properties;
using Bacnet.Client.Database.Properties.File;

namespace Bacnet.Client.Database;

public class FileObject : BacnetObjectBase
{
    private byte[] _data = Array.Empty<byte>();
    private readonly object _lock = new();

    public FileObject(BacnetObjectId objectId, string name, string description = "") : base(objectId)
    {
        if (objectId.Type != BacnetObjectType.File)
            throw new ArgumentException("FileObject must have ObjectType.File");

        SetProperty(BacnetPropertyIdentifier.ObjectName, BacnetValue.FromString(name));
        SetProperty(BacnetPropertyIdentifier.Description, BacnetValue.FromString(description));

        AddProperty(new FileAccessMethodProperty(this, BacnetFileAccessMethod.StreamAccess));
        AddProperty(new FileSizeProperty(this, 0));
        AddProperty(new FileTypeProperty(this, "Configuration"));
        AddProperty(new ReadOnlyProperty(this, false));
        AddProperty(new ArchiveProperty(this, false));
        
        var now = DateTime.Now;
        var bDate = BacnetDate.FromDateTime(now);
        var bTime = new BacnetTime((byte)now.Hour, (byte)now.Minute, (byte)now.Second, 0);
        AddProperty(new ModificationDateProperty(this, new BacnetDateTime(bDate, bTime)));
    }

    public byte[] GetContent()
    {
        lock (_lock)
        {
            return _data;
        }
    }

    public void SetContent(byte[] data)
    {
        lock (_lock)
        {
            _data = data;
            GetProperty<FileSizeProperty>().Value = (uint)data.Length;
            
            var now = DateTime.Now;
            var bDate = BacnetDate.FromDateTime(now);
            var bTime = new BacnetTime((byte)now.Hour, (byte)now.Minute, (byte)now.Second, 0);
            GetProperty<ModificationDateProperty>().Value = new BacnetDateTime(bDate, bTime);
        }
    }

    public byte[] ReadStream(int startPosition, uint count)
    {
        lock (_lock)
        {
            if (startPosition < 0 || startPosition >= _data.Length)
                return Array.Empty<byte>();

            int remaining = _data.Length - startPosition;
            int actualCount = (int)Math.Min(count, remaining);
            if (actualCount <= 0)
                return Array.Empty<byte>();

            byte[] result = new byte[actualCount];
            Array.Copy(_data, startPosition, result, 0, actualCount);
            return result;
        }
    }

    public void WriteStream(int startPosition, byte[] data)
    {
        lock (_lock)
        {
            if (startPosition < 0) return;

            int endPosition = startPosition + data.Length;
            if (endPosition > _data.Length)
            {
                Array.Resize(ref _data, endPosition);
            }

            Array.Copy(data, 0, _data, startPosition, data.Length);
            GetProperty<FileSizeProperty>().Value = (uint)_data.Length;
            
            var now = DateTime.Now;
            var bDate = BacnetDate.FromDateTime(now);
            var bTime = new BacnetTime((byte)now.Hour, (byte)now.Minute, (byte)now.Second, 0);
            GetProperty<ModificationDateProperty>().Value = new BacnetDateTime(bDate, bTime);
        }
    }
}
