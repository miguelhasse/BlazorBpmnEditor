using Hasseware.AspNetCore.Components.Dmn.Validation;

namespace Hasseware.AspNetCore.Components.Dmn.Tests.Validation;

public sealed class Dmn16SchemaSetTests
{
    [Theory]
    [InlineData("")]
    [InlineData("not the official schema")]
    public void CreateUnrecognizedSchemaBytesThrows(string content)
    {
        var bytes = System.Text.Encoding.UTF8.GetBytes(content);

        var exception = Assert.Throws<ArgumentException>(() =>
            Dmn16SchemaSet.Create(bytes, ReadOnlyMemory<byte>.Empty, ReadOnlyMemory<byte>.Empty, ReadOnlyMemory<byte>.Empty));

        Assert.Contains("DMN16.xsd", exception.Message, StringComparison.Ordinal);
    }
}
