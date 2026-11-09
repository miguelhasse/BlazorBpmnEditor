using Hasseware.AspNetCore.Components.Dmn.Editing;
using Hasseware.AspNetCore.Components.Dmn.Model;
using Hasseware.AspNetCore.Components.Dmn.Serialization;

namespace Hasseware.AspNetCore.Components.Dmn.Tests.Editing;

public sealed class DmnDefinitionsEditingTests
{
    [Fact]
    public void MetadataEditsPreserveNamespaceReferencesAndSourceContent()
    {
        const string xml = """
            <definitions xmlns="https://www.omg.org/spec/DMN/20240513/MODEL/" xmlns:tns="urn:original" xmlns:v="urn:vendor" id="root" name="Before" namespace="urn:original" v:custom="keep">
              <description>Original</description>
              <decision id="d" name="Result"><literalExpression><text>1</text></literalExpression></decision>
              <v:payload keep="yes"/>
            </definitions>
            """;
        var document = DmnXmlReader.Read(xml).Document;
        var originalDecision = document.DrgElements[0];
        using var session = new DmnEditorSession(document, "source");

        Assert.True(session.Execute(new DmnSetDefinitionsPropertyCommand(DmnDefinitionsProperty.Name, "After")).IsSuccess);
        Assert.True(session.Execute(new DmnSetDefinitionsPropertyCommand(DmnDefinitionsProperty.Label, "Label")).IsSuccess);
        Assert.True(session.Execute(new DmnSetDefinitionsPropertyCommand(DmnDefinitionsProperty.Description, "Changed")).IsSuccess);
        Assert.True(session.Execute(new DmnSetDefinitionsPropertyCommand(DmnDefinitionsProperty.ExpressionLanguage, "urn:expression")).IsSuccess);
        Assert.True(session.Execute(new DmnSetDefinitionsPropertyCommand(DmnDefinitionsProperty.TypeLanguage, "urn:type")).IsSuccess);

        var definitions = session.Document.Definitions;
        Assert.Equal("root", definitions.Id);
        Assert.Equal("After", definitions.Name);
        Assert.Equal("Label", definitions.Label);
        Assert.Equal("Changed", definitions.Description);
        Assert.Equal("urn:expression", definitions.ExpressionLanguage);
        Assert.Equal("urn:type", definitions.TypeLanguage);
        Assert.Equal("urn:original", definitions.Namespace);
        Assert.Equal("urn:original", definitions.NamespaceDeclarations["tns"]);
        Assert.Same(originalDecision, session.Document.DrgElements[0]);
        var exported = DmnXmlWriter.Write(session.Document);
        Assert.True(exported.Success);
        var after = System.Text.Encoding.UTF8.GetString(exported.Bytes!);
        Assert.Contains("v:custom=\"keep\"", after, StringComparison.Ordinal);
        Assert.Contains("<v:payload keep=\"yes\"/>", after, StringComparison.Ordinal);
        Assert.Equal("urn:original", DmnXmlReader.Read(exported.Bytes.AsMemory()).Document.Definitions.Namespace);
    }

    [Fact]
    public void GuardedMetadataEditsSupportUndoAndRejectStaleReadOnlyAndUnknownRequests()
    {
        var document = new DmnDocument
        {
            Definitions = new DmnDefinitions { Name = "Before", Namespace = "urn:original" },
        };
        using var session = new DmnEditorSession(document, "source");
        var guard = session.CaptureGuard();

        Assert.True(session.Execute(new DmnSetDefinitionsPropertyCommand(DmnDefinitionsProperty.Name, "After"), guard).IsSuccess);
        Assert.False(session.Execute(new DmnSetDefinitionsPropertyCommand(DmnDefinitionsProperty.Name, "Stale"), guard).IsSuccess);
        Assert.True(session.Undo().IsSuccess);
        Assert.Equal("Before", session.Document.Definitions.Name);
        Assert.True(session.Redo().IsSuccess);
        Assert.Equal("After", session.Document.Definitions.Name);
        var noChange = session.Execute(new DmnSetDefinitionsPropertyCommand(DmnDefinitionsProperty.Name, "After"));
        Assert.True(noChange.IsSuccess);
        Assert.False(noChange.IsChanged);
        var unsupported = session.Execute(new DmnSetDefinitionsPropertyCommand((DmnDefinitionsProperty)999, "ignored"));
        Assert.False(unsupported.IsSuccess);
        Assert.Equal("DMN_PROPERTY_UNKNOWN", unsupported.ErrorCode);
        session.SetReadOnly(true);
        Assert.False(session.Execute(new DmnSetDefinitionsPropertyCommand(DmnDefinitionsProperty.Name, "Locked")).IsSuccess);
        Assert.Equal("After", session.Document.Definitions.Name);
    }
}
