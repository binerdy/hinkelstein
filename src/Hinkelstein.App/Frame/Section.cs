using Hinkelstein.App.Foundation;

namespace Hinkelstein.App.Frame;

public sealed record Section(string Name, string Icon, Type RootPage, Func<Page> Create);
