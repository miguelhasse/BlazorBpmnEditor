using System.Diagnostics.CodeAnalysis;

namespace Hasseware.AspNetCore.Components.Dmn.Configuration;

internal sealed class DmnComponentType([DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes.All)] Type type)
{
    [DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes.All)]
    internal Type Type { get; } = type;
}
