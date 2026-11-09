using Hasseware.AspNetCore.Components.Dmn.Model;

namespace Hasseware.AspNetCore.Components.Dmn.Serialization;

internal sealed class DmnProjectionException(string message, DmnElementHandle? handle = null) : Exception(message)
{
    internal DmnElementHandle? Handle { get; } = handle;
}
