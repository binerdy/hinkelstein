namespace Hinkelstein.Core.Foundation.Records;

// Signatures say who wrote a change; this says whose changes count.
internal interface IRights
{
    // Their changes are read first, because they decide about everyone else.
    bool Decides(string person);

    bool MayWrite(Change change, string person);

    // Someone who was removed keeps what they wrote before, and nothing they write afterwards counts.
    int CountedChanges(RecordBook book, string device, string person);
}
