using System.Net;
using System.Text;
using System.Xml;
using System.Xml.Schema;

using Hasseware.AspNetCore.Components.Dmn.Serialization;
using Hasseware.AspNetCore.Components.Dmn.Validation;

namespace Hasseware.AspNetCore.Components.Dmn.Tests.Validation;

public sealed class DmnXmlSchemaValidationTests
{
    private const string ModelNamespace = "https://www.omg.org/spec/DMN/20240513/MODEL/";
    private const string Schema = """
        <xs:schema xmlns:xs="http://www.w3.org/2001/XMLSchema"
                   targetNamespace="https://www.omg.org/spec/DMN/20240513/MODEL/"
                   elementFormDefault="qualified">
          <xs:element name="definitions">
            <xs:complexType>
              <xs:sequence>
                <xs:element name="decision" minOccurs="0" maxOccurs="unbounded">
                  <xs:complexType>
                    <xs:attribute name="id" type="xs:ID" use="required" />
                  </xs:complexType>
                </xs:element>
              </xs:sequence>
            </xs:complexType>
          </xs:element>
        </xs:schema>
        """;

    [Fact]
    public void ValidateOversizedInputReturnsAnErrorWithoutParsing()
    {
        var content = new byte[DmnXmlReader.MaximumBytes + 1];

        var result = DmnXmlSchemaValidation.Validate(content, CreateSchemas(), TestContext.Current.CancellationToken);

        Assert.False(result.IsSchemaValid);
        Assert.Contains(result.Diagnostics, diagnostic => diagnostic.Message.Contains("size limit", StringComparison.Ordinal));
    }

    [Fact]
    public void ValidateValidDmn16ReturnsNoErrorsAndPreservesBytes()
    {
        var content = Encoding.UTF8.GetBytes($"<definitions xmlns=\"{ModelNamespace}\"><decision id=\"d1\"/></definitions>");
        var original = content.ToArray();

        var result = DmnXmlSchemaValidation.Validate(content, CreateSchemas(), TestContext.Current.CancellationToken);

        Assert.True(result.IsSchemaValid);
        Assert.Empty(result.Diagnostics);
        Assert.Equal(original, content);
    }

    [Fact]
    public void ValidateSchemaViolationReportsErrorAndLocation()
    {
        var content = Encoding.UTF8.GetBytes($"<definitions xmlns=\"{ModelNamespace}\">\n  <decision/>\n</definitions>");

        var result = DmnXmlSchemaValidation.Validate(content, CreateSchemas(), TestContext.Current.CancellationToken);

        Assert.False(result.IsSchemaValid);
        Assert.Contains(result.Diagnostics, diagnostic =>
            diagnostic.Severity == XmlSeverityType.Error && diagnostic.LineNumber == 2 && diagnostic.LinePosition > 0);
    }

    [Fact]
    public void ValidateWrongDmnVersionDoesNotTreatMissingSchemaWarningAsSuccess()
    {
        var content = Encoding.UTF8.GetBytes("<definitions xmlns=\"https://www.omg.org/spec/DMN/20191111/MODEL/\"/>");

        var result = DmnXmlSchemaValidation.Validate(content, CreateSchemas(), TestContext.Current.CancellationToken);

        Assert.False(result.IsSchemaValid);
        Assert.Contains(result.Diagnostics, diagnostic =>
            diagnostic.Severity == XmlSeverityType.Error && diagnostic.Message.Contains("DMN 1.6", StringComparison.Ordinal));
    }

    [Theory]
    [InlineData("<definitions>")]
    [InlineData("<!DOCTYPE definitions [<!ENTITY x SYSTEM \"file:///not-accessed\">]><definitions>&x;</definitions>")]
    public void ValidateMalformedXmlOrDtdReturnsError(string xml)
    {
        var content = Encoding.UTF8.GetBytes(xml);

        var result = DmnXmlSchemaValidation.Validate(content, CreateSchemas(), TestContext.Current.CancellationToken);

        Assert.False(result.IsSchemaValid);
        Assert.Contains(result.Diagnostics, diagnostic => diagnostic.Severity == XmlSeverityType.Error);
    }

    [Fact]
    public void ValidateDocumentSchemaLocationDoesNotResolveExternalSchema()
    {
        var schema = Schema.Replace(
            "</xs:sequence>",
            "<xs:any namespace=\"##other\" processContents=\"strict\" minOccurs=\"0\" maxOccurs=\"unbounded\" /></xs:sequence>",
            StringComparison.Ordinal);
        var schemas = CreateSchemas(schema);
        var resolver = new TrackingResolver();
        schemas.XmlResolver = resolver;
        var content = Encoding.UTF8.GetBytes($"""
            <definitions xmlns="{ModelNamespace}" xmlns:xsi="http://www.w3.org/2001/XMLSchema-instance"
                         xmlns:vendor="urn:vendor" xsi:schemaLocation="urn:vendor https://example.invalid/vendor.xsd">
              <vendor:unknown />
            </definitions>
            """);

        var result = DmnXmlSchemaValidation.Validate(content, schemas, TestContext.Current.CancellationToken);

        Assert.False(resolver.WasCalled);
        Assert.False(result.IsSchemaValid);
    }

    [Fact]
    public void ValidateUncompiledOrUnrelatedSchemaSetThrows()
    {
        var uncompiled = new XmlSchemaSet { XmlResolver = null };
        var unrelated = new XmlSchemaSet { XmlResolver = null };
        unrelated.Compile();
        var token = TestContext.Current.CancellationToken;

        Assert.Throws<ArgumentException>(() => DmnXmlSchemaValidation.Validate(ReadOnlyMemory<byte>.Empty, uncompiled, token));
        Assert.Throws<ArgumentException>(() => DmnXmlSchemaValidation.Validate(ReadOnlyMemory<byte>.Empty, unrelated, token));
    }

    [Fact]
    public void ValidateCancelledThrows()
    {
        using var cancellation = new CancellationTokenSource();
        cancellation.Cancel();

        Assert.Throws<OperationCanceledException>(() =>
            DmnXmlSchemaValidation.Validate(ReadOnlyMemory<byte>.Empty, CreateSchemas(), cancellation.Token));
    }

    private static XmlSchemaSet CreateSchemas(string schema = Schema)
    {
        var schemas = new XmlSchemaSet { XmlResolver = null };
        using var text = new StringReader(schema);
        using var reader = XmlReader.Create(text, new XmlReaderSettings { DtdProcessing = DtdProcessing.Prohibit, XmlResolver = null });
        schemas.Add(ModelNamespace, reader);
        schemas.Compile();
        return schemas;
    }

    private sealed class TrackingResolver : XmlResolver
    {
        public bool WasCalled { get; private set; }

        public override ICredentials? Credentials { set { } }

        public override object GetEntity(Uri absoluteUri, string? role, Type? ofObjectToReturn)
        {
            WasCalled = true;
            throw new InvalidOperationException("External schemas must not be resolved.");
        }
    }
}
