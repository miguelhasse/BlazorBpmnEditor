using Hasseware.AspNetCore.Components.Dmn.Model;

namespace Hasseware.AspNetCore.Components.Dmn.Serialization;

internal sealed record DmnXmlAttribute(string? Value, DmnQualifiedName? QualifiedName);
