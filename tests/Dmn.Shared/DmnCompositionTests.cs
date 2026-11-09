using Bunit;
using Hasseware.AspNetCore.Components.Dmn.Configuration;
using Hasseware.AspNetCore.Components.Dmn.Editing;
using Hasseware.AspNetCore.Components.Dmn.Model;
using Hasseware.AspNetCore.Components.Dmn.Serialization;
using Hasseware.FluentUI.AspNetCore.Components.Dmn;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Rendering;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.FluentUI.AspNetCore.Components;

namespace Hasseware.AspNetCore.Components.Dmn.Tests.Contracts;

public sealed class DmnCompositionTests : BunitContext
{
    private const string Source = """
        <definitions xmlns="https://www.omg.org/spec/DMN/20240513/MODEL/"
                     id="definitions" namespace="urn:composition">
          <decision id="decision" name="Decision">
            <literalExpression><text>true</text></literalExpression>
          </decision>
        </definitions>
        """;

    public DmnCompositionTests()
    {
        JSInterop.Mode = JSRuntimeMode.Loose;
        Services.AddLocalization();
        Services.AddFluentUIComponents();
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void PartHostChoiceAndKitDefaultsResolveInPrecedenceOrder(bool hostFirst)
    {
        var options = new DmnEditorComponentOptions();
        var kit = new DmnKitDefaults();
        kit.Components.UseDefault<SecondToolbar>(DmnEditorPart.Toolbar);
        if (hostFirst) options.Use<FirstToolbar>(DmnEditorPart.Toolbar);
        options.UseDefault<SecondToolbar>(DmnEditorPart.Toolbar);
        if (!hostFirst) options.Use<FirstToolbar>(DmnEditorPart.Toolbar);

        Assert.Equal(typeof(FirstToolbar), options.Get(DmnEditorPart.Toolbar, kit));

        var defaults = new DmnEditorComponentOptions().UseDefault<FirstToolbar>(DmnEditorPart.Toolbar);
        Assert.Equal(typeof(SecondToolbar), defaults.Get(DmnEditorPart.Toolbar, kit));
        Assert.Equal(typeof(FirstToolbar), defaults.Get(DmnEditorPart.Toolbar));
    }

    [Fact]
    public void PartInvalidComponentAndUnknownPartRejectRegistration()
    {
        var options = new DmnEditorComponentOptions();

        Assert.Throws<ArgumentException>(() => options.Use<UnrelatedComponent>(DmnEditorPart.Toolbar));
        Assert.Throws<ArgumentException>(() => options.UseDefault<DmnToolbarBase>(DmnEditorPart.Toolbar));
        Assert.Throws<ArgumentOutOfRangeException>(() => options.Remove((DmnEditorPart)99));
    }

    [Fact]
    public void PartWithoutScopeRequiresEditorParent()
    {
        var exception = Assert.Throws<InvalidOperationException>(() => Render<DmnPart>(parameters => parameters
            .Add(part => part.Part, DmnEditorPart.Toolbar)));

        Assert.Contains("DmnEditorScope", exception.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void PartRemovedRegistrationUsesFallbackButInstanceContentStillWins()
    {
        Services.Configure<DmnOptions>(options => options.Components
            .Remove(DmnEditorPart.Toolbar)
            .UseDefault<FirstToolbar>(DmnEditorPart.Toolbar));
        var kit = new DmnKitDefaults();
        kit.Components.UseDefault<SecondToolbar>(DmnEditorPart.Toolbar);
        using var session = CreateSession();
        var fallback = RenderPart(session, kit, null, Marker("fallback"));
        var instance = RenderPart(session, kit, Marker("instance"), Marker("fallback"));

        Assert.NotNull(fallback.Find("[data-composition='fallback']"));
        Assert.Empty(fallback.FindAll("[data-composition='first'], [data-composition='second']"));
        Assert.NotNull(instance.Find("[data-composition='instance']"));
        Assert.Empty(instance.FindAll("[data-composition='fallback']"));
    }

    [Fact]
    public void EditorHostConfigurationReplacesKitDefault()
    {
        RegisterKit();
        Services.Configure<DmnOptions>(options => options.Components.Use<FirstToolbar>(DmnEditorPart.Toolbar));
        using var session = CreateSession();

        var editor = RenderEditor(session);

        Assert.NotNull(editor.Find(".dmn-editor__toolbar [data-composition='first']"));
    }

    [Theory]
    [InlineData(false, false)]
    [InlineData(false, true)]
    [InlineData(true, false)]
    [InlineData(true, true)]
    public async Task EditorFailedOperationRetainsFooterNotices(bool customFooter, bool logicView)
    {
        RegisterKit();
        using var session = CreateSession();
        if (logicView)
        {
            var decision = session.Document.DrgElements.OfType<DmnDecision>().Single();
            Assert.True(session.OpenLogic(decision.Handle));
        }

        var editor = RenderEditor(session, new()
        {
            ["ShowValidation"] = false,
            ["Footer"] = customFooter ? Marker("footer") : null!,
        });
        var context = editor.FindComponent<DmnEditorChrome>().Instance.EditorContext;

        await editor.InvokeAsync(() => context.ReportAsync(DmnEditResult.Reject("DMN_TEST", "Operation refused")));

        Assert.Contains("Operation refused", editor.Find(".dmn-editor__footer .dmn-editor__notices [role='alert']").TextContent);
        Assert.Empty(editor.FindAll(".dmn-editor__canvas .dmn-editor__notices"));
        Assert.Empty(editor.FindAll("[data-dmn-validation]"));
        Assert.Equal(customFooter ? 1 : 0, editor.FindAll(".dmn-editor__footer [data-composition='footer']").Count);
        Assert.Equal(logicView ? "logic" : "drd", editor.Find(".dmn-editor__canvas").GetAttribute("data-dmn-view"));
    }

    [Fact]
    public void EditorLoadDiagnosticsRetainsStatusWhenValidationHidden()
    {
        RegisterKit();
        var document = DmnXmlReader.Read("""
            <definitions xmlns="https://www.omg.org/spec/DMN/20240513/MODEL/"
              xmlns:dmndi="https://www.omg.org/spec/DMN/20230324/DMNDI/"
              xmlns:dc="http://www.omg.org/spec/DMN/20180521/DC/"
              xmlns:t="urn:composition" id="definitions" namespace="urn:composition">
              <decision id="decision" name="Decision"/>
              <dmndi:DMNDI><dmndi:DMNDiagram id="diagram">
                <dmndi:DMNShape id="shape" dmnElementRef="t:decision">
                  <dc:Bounds x="10" y="20" width="123" height="77"/>
                </dmndi:DMNShape>
              </dmndi:DMNDiagram></dmndi:DMNDI>
            </definitions>
            """).Document;
        using var session = new DmnEditorSession(document, "composition");
        Assert.NotEmpty(session.LoadDiagnostics);

        var editor = RenderEditor(session, new() { ["ShowValidation"] = false, ["Footer"] = Marker("footer") });

        var status = editor.Find(".dmn-editor__footer .dmn-editor__notices [role='status']");
        Assert.Contains(session.LoadDiagnostics[0].Code, status.TextContent, StringComparison.Ordinal);
        Assert.NotNull(editor.Find(".dmn-editor__footer [data-composition='footer']"));
        Assert.Empty(editor.FindAll(".dmn-editor__canvas .dmn-editor__notices"));
    }

    [Fact]
    public void EditorDisposedSessionPreservesAlertWithoutOrdinaryFooter()
    {
        RegisterKit();
        var session = CreateSession();
        session.Dispose();

        var editor = RenderEditor(session, new() { ["ShowValidation"] = false });

        Assert.NotEmpty(editor.Find("section[data-dmn-editor] > [role='alert']").TextContent);
        Assert.Empty(editor.FindAll(".dmn-editor__canvas, .dmn-editor__footer"));
    }

#if STANDARD_DMN
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void EditorsSharedSessionAndEitherRegistrationOrderKeepTheirOwnKit(bool standardFirst)
    {
        if (standardFirst) Services.AddDmnEditor();
        Services.AddFluentDmnEditor();
        if (!standardFirst) Services.AddDmnEditor();
        using var session = CreateSession();

        var standard = Render<DmnEditor>(parameters => parameters.Add(editor => editor.Session, session));
        var fluent = Render<FluentDmnEditor>(parameters => parameters.Add(editor => editor.Session, session));

        Assert.Single(standard.FindComponents<DmnToolbar>());
        Assert.Empty(standard.FindComponents<FluentDmnToolbar>());
        Assert.Single(fluent.FindComponents<FluentDmnToolbar>());
        Assert.Empty(fluent.FindComponents<DmnToolbar>());
        Assert.Same(session, standard.FindComponent<DmnEditorScope>().Instance.Session);
        Assert.Same(session, fluent.FindComponent<DmnEditorScope>().Instance.Session);
    }
#endif

    private void RegisterKit()
    {
#if STANDARD_DMN
        Services.AddDmnEditor();
#else
        Services.AddFluentDmnEditor();
#endif
    }

    private IRenderedComponent<DynamicComponent> RenderEditor(
        DmnEditorSession session, Dictionary<string, object>? parameters = null)
    {
        parameters ??= [];
        parameters["Session"] = session;
        parameters["ValidateOnChange"] = false;
#if STANDARD_DMN
        var type = typeof(DmnEditor);
#else
        var type = typeof(FluentDmnEditor);
#endif
        return Render<DynamicComponent>(builder => builder
            .Add(component => component.Type, type)
            .Add(component => component.Parameters, parameters));
    }

    private IRenderedComponent<DmnEditorScope> RenderPart(
        DmnEditorSession session, DmnKitDefaults kit, RenderFragment? content, RenderFragment fallback) =>
        Render<DmnEditorScope>(parameters => parameters
            .Add(scope => scope.Session, session)
            .Add(scope => scope.ValidateOnChange, false)
            .Add(scope => scope.KitDefaults, kit)
            .AddChildContent<DmnPart>(part => part
                .Add(component => component.Part, DmnEditorPart.Toolbar)
                .Add(component => component.ChildContent, content)
                .Add(component => component.Fallback, fallback)));

    private static DmnEditorSession CreateSession() => new(DmnXmlReader.Read(Source).Document, "composition");

    private static RenderFragment Marker(string value) => builder =>
    {
        builder.OpenElement(0, "span");
        builder.AddAttribute(1, "data-composition", value);
        builder.CloseElement();
    };

    public sealed class FirstToolbar : DmnToolbarBase
    {
        protected override void BuildRenderTree(RenderTreeBuilder builder) => builder.AddContent(0, Marker("first"));
    }

    public sealed class SecondToolbar : DmnToolbarBase
    {
        protected override void BuildRenderTree(RenderTreeBuilder builder) => builder.AddContent(0, Marker("second"));
    }

    public sealed class UnrelatedComponent : ComponentBase;
}
