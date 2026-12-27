namespace Hinkelstein.Core.Foundation.Records;

internal sealed class SoleRights(string owner) : IRights
{
    public bool Decides(string person) => person == owner;

    public bool MayWrite(Change change, string person) => person == owner;

    public int CountedChanges(RecordBook book, string device, string person) => person == owner ? int.MaxValue : 0;
}
