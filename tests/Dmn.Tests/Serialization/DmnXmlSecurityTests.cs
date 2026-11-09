using System.Text;
using Hasseware.AspNetCore.Components.Dmn.Serialization;

namespace Hasseware.AspNetCore.Components.Dmn.Tests.Serialization;

public sealed class DmnXmlSecurityTests
{
    private const string Model = "https://www.omg.org/spec/DMN/20240513/MODEL/";

    [Theory]
    [InlineData("http://www.omg.org/spec/DMN/20191111/MODEL/")]
    [InlineData("https://www.omg.org/spec/DMN/20230324/MODEL/")]
    public void ReadOtherModelVersionRejectsExplicitly(string modelNamespace)
    {
        var xml = $"<definitions xmlns=\"{modelNamespace}\" name=\"D\" namespace=\"urn:d\"/>";

        var exception = Assert.Throws<DmnUnsupportedVersionException>(() => DmnXmlReader.Read(xml));

        Assert.Equal(modelNamespace, exception.NamespaceUri);
    }

    [Fact]
    public void ReadOtherDmndiVersionRejectsExplicitly()
    {
        var xml = $"""
            <definitions xmlns="{Model}" name="D" namespace="urn:d">
              <old:DMNDI xmlns:old="https://www.omg.org/spec/DMN/20191111/DMNDI/"/>
            </definitions>
            """;

        Assert.Throws<DmnUnsupportedVersionException>(() => DmnXmlReader.Read(xml));
    }

    [Fact]
    public void ReadOtherDiagramCommonVersionRejectsExplicitly()
    {
        var xml = $"""
            <definitions xmlns="{Model}" name="D" namespace="urn:d">
              <old:Bounds xmlns:old="https://www.omg.org/spec/DMN/20191111/DC/"/>
            </definitions>
            """;

        Assert.Throws<DmnUnsupportedVersionException>(() => DmnXmlReader.Read(xml));
    }

    [Theory]
    [InlineData("<!DOCTYPE definitions [<!ENTITY x 'expanded'>]>")]
    [InlineData("<!DOCTYPE definitions SYSTEM 'https://example.invalid/evil.dtd'>")]
    public void ReadDtdOrEntityRejectsWithoutResolution(string declaration)
    {
        var xml = $"{declaration}<definitions xmlns=\"{Model}\" name=\"D\" namespace=\"urn:d\"/>";

        Assert.Throws<DmnXmlException>(() => DmnXmlReader.Read(xml));
    }

    [Fact]
    public void ReadTooDeepRejectsBeforeBuildingTree()
    {
        var xml = new StringBuilder($"<definitions xmlns=\"{Model}\" name=\"D\" namespace=\"urn:d\">");
        for (var index = 0; index < DmnXmlReader.MaximumDepth; index++) xml.Append("<x>");
        for (var index = 0; index < DmnXmlReader.MaximumDepth; index++) xml.Append("</x>");
        xml.Append("</definitions>");

        Assert.Throws<DmnXmlException>(() => DmnXmlReader.Read(xml.ToString()));
    }

    [Fact]
    public void ReadTooManyBytesRejects()
    {
        var bytes = new byte[DmnXmlReader.MaximumBytes + 1];

        Assert.Throws<DmnXmlException>(() => DmnXmlReader.Read(bytes.AsMemory()));
    }

    [Fact]
    public void ReadExternalImportReportsUnresolvedWithoutOpeningLocation()
    {
        var xml = $"""
            <definitions xmlns="{Model}" name="D" namespace="urn:d">
              <import name="I" namespace="urn:external" importType="urn:type" locationURI="https://example.invalid/model.dmn"/>
            </definitions>
            """;

        var result = DmnXmlReader.Read(xml);

        Assert.Equal("https://example.invalid/model.dmn", Assert.Single(result.Document.Imports).LocationUri);
        Assert.Contains(result.Diagnostics, static diagnostic => diagnostic.Code == "DMN_IMPORT_UNRESOLVED");
    }
}
