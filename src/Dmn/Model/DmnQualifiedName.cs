namespace Hasseware.AspNetCore.Components.Dmn.Model;

/// <summary>A QName with its original spelling and resolved namespace.</summary>
/// <param name="LexicalValue">The exact QName spelling, including any prefix.</param>
/// <param name="NamespaceUri">The namespace resolved at the attribute, or null if its prefix is unbound.</param>
public sealed record DmnQualifiedName(string LexicalValue, string? NamespaceUri)
{
    /// <summary>The local part of the lexical QName.</summary>
    public string LocalName
    {
        get
        {
            var value = LexicalValue.Trim();
            return value[(value.LastIndexOf(':') + 1)..];
        }
    }
}
