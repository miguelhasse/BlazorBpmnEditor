namespace Hasseware.AspNetCore.Components.Dmn.Serialization;

/// <summary>An unsafe, oversized, malformed, or otherwise unreadable DMN XML document.</summary>
public class DmnXmlException : Exception
{
    /// <summary>Creates an exception with a message.</summary>
    public DmnXmlException(string message) : base(message) { }

    /// <summary>Creates an exception with its underlying cause.</summary>
    public DmnXmlException(string message, Exception innerException) : base(message, innerException) { }
}
