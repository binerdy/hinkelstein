using Hinkelstein.Core.Foundation.Records;
using Hinkelstein.Core.Passwords;

namespace Hinkelstein.Core.Sharing;

// The owner decides about the database and who may see it. Everyone it is shared with may work with its entries.
internal sealed class DatabaseRights(string database, string owner, string me, StampClock clock) : IRights
{
    public bool Decides(string person) => person == owner;

    public bool MayWrite(Change change, string person)
    {
        var isAllowed = change.Target.Kind switch
        {
            Database.InfoKind => person == owner && change.Record == database && !change.IsPurge,
            Members.RecordKind => person == owner && !change.IsPurge,
            Database.PersonKind => person == change.Record && !change.IsPurge,
            Entry.RecordKind or Database.AttachmentKind or Database.UseRecordKind => true,
            _ => false,
        };

        // A change from the future would win over everything written until then.
        return isAllowed && (person == me || clock.IsPlausible(change.Stamp));
    }

    public int CountedChanges(RecordBook book, string device, string person) =>
        person == owner || Members.In(book).Any(member => member.Person == person)
            ? int.MaxValue
            : Members.WrittenBeforeDismissal(book, device);
}
