namespace Bacnet.Client.Database.Properties;

public interface IEnumProperty
{
    string[] GetChoices();
    bool TryParseChoice(string name, out uint value);
}

public interface IBitStringProperty
{
    string[] GetBitNames();
}
