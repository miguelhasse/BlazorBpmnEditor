namespace Hasseware.AspNetCore.Components.Dmn.Serialization;

/// <summary>The document uses a DMN or DMNDI namespace other than the supported formal version.</summary>
public sealed class DmnUnsupportedVersionException : DmnXmlException
{
    /// <summary>Creates a version error for the encountered namespace.</summary>
    public DmnUnsupportedVersionException(string namespaceUri)
        : base($"Unsupported DMN or DMNDI namespace '{namespaceUri}'. Only formal DMN 1.6 and its imported DMNDI namespace are supported.")
    {
        NamespaceUri = namespaceUri;
    }

    /// <summary>The namespace that caused rejection.</summary>
    public string NamespaceUri { get; }
}
