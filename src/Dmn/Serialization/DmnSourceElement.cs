using System.Collections.Immutable;
using System.Xml.Linq;

namespace Hasseware.AspNetCore.Components.Dmn.Serialization;

internal sealed record DmnSourceElement(
    XElement Element,
    int Start,
    int OpeningEnd,
    int ClosingStart,
    int End,
    bool IsEmpty,
    string LexicalName,
    ImmutableArray<DmnSourceAttribute> Attributes);
