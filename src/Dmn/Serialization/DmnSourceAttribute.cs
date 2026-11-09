namespace Hasseware.AspNetCore.Components.Dmn.Serialization;

internal sealed record DmnSourceAttribute(
    string LexicalName,
    int Start,
    int End,
    int ValueStart,
    int ValueEnd,
    char Quote);
