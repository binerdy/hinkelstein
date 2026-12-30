namespace Hinkelstein.Core.Vaults;

// A removed device of mine that may still come by. The link is only good for telling it to delete its copy.
internal sealed record DismissedDevice(Link Link, Farewell Farewell, bool IsErased = false);
