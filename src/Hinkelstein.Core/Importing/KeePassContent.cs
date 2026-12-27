using System.Xml.Linq;

namespace Hinkelstein.Core.Importing;

// Values are already in the clear here; that is why this never leaves memory.
internal sealed record KeePassContent(XDocument Document, IReadOnlyDictionary<string, byte[]> Files);
