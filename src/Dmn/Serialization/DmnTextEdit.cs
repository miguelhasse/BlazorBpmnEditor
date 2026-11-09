namespace Hasseware.AspNetCore.Components.Dmn.Serialization;

internal sealed record DmnTextEdit(int Start, int End, string Replacement, int Order);
