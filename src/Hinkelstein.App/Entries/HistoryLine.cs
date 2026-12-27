using Hinkelstein.App.Foundation;

namespace Hinkelstein.App.Entries;

public sealed record HistoryLine(string Who, string What, string When, DateTimeOffset At)
{
    public string Text => Texts.Format("history.line", this.Who, this.What);
}
