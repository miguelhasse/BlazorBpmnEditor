using Bunit;
using Microsoft.AspNetCore.Components.Web;

namespace Hasseware.AspNetCore.Components.Dmn.Tests.Diagram;

public sealed class DmnLabelEditorTests : BunitContext
{
    [Fact]
    public void OpenPlacesTextareaOverMeasuredLabelAtCanvasScale()
    {
        JSInterop.Mode = JSRuntimeMode.Loose;

        var editor = Render<DmnLabelEditor>(parameters => parameters
            .Add(component => component.Request, Request())
            .Add(component => component.AriaLabel, "Rename"));

        var box = editor.Find(".dmn-label-editor");
        Assert.Equal("d", box.GetAttribute("data-dmn-label-edit"));
        Assert.Equal("left:10.5px;top:20px;width:160px;height:28.8px", box.GetAttribute("style"));
        var input = editor.Find("textarea[aria-label='Rename']");
        Assert.Equal("Decide", input.GetAttribute("value"));
        Assert.Contains("font-size:24px;line-height:28.8px", input.GetAttribute("style"), StringComparison.Ordinal);
        Assert.DoesNotContain("min-height", input.GetAttribute("style"), StringComparison.Ordinal);
    }

    [Fact]
    public void EnterCommitsEditedTextOnceEvenWhenBlurFollows()
    {
        var commits = new List<string>();
        var editor = Render<DmnLabelEditor>(parameters => parameters
            .Add(component => component.Request, Request())
            .Add(component => component.OnCommit, commits.Add));
        var input = editor.Find("textarea");

        input.Input("Approve loan");
        input.KeyDown(new KeyboardEventArgs { Key = "Enter" });
        input.Blur();

        Assert.Equal(["Approve loan"], commits);
    }

    [Fact]
    public void EscapeCancelsWithoutCommitting()
    {
        var commits = new List<string>();
        var cancelled = 0;
        var editor = Render<DmnLabelEditor>(parameters => parameters
            .Add(component => component.Request, Request())
            .Add(component => component.OnCommit, commits.Add)
            .Add(component => component.OnCancel, () => cancelled++));
        var input = editor.Find("textarea");

        input.Input("Discarded");
        input.KeyDown(new KeyboardEventArgs { Key = "Escape" });
        input.Blur();

        Assert.Equal(1, cancelled);
        Assert.Empty(commits);
    }

    [Fact]
    public void ShiftEnterInsertsLineBreakAndCommitKeepsIt()
    {
        var commits = new List<string>();
        var editor = Render<DmnLabelEditor>(parameters => parameters
            .Add(component => component.Request, Request())
            .Add(component => component.OnCommit, commits.Add));
        var input = editor.Find("textarea");

        input.KeyDown(new KeyboardEventArgs { Key = "Enter", ShiftKey = true });
        Assert.Empty(commits);
        input.Input("First\r\nSecond");
        input.KeyDown(new KeyboardEventArgs { Key = "Enter" });

        Assert.Equal(["First\nSecond"], commits);
    }

    [Fact]
    public void ClosedEditorRendersNothing()
    {
        var editor = Render<DmnLabelEditor>();

        Assert.Empty(editor.FindAll(".dmn-label-editor"));
    }

    private static DmnLabelEditRequest Request() => new()
    {
        Key = "d",
        ElementKind = 0,
        Text = "Decide",
        Left = 10.5,
        Top = 20,
        Width = 160,
        Height = 28.8,
        FontSize = 12,
        LineHeight = 14.4,
        Scale = 2,
    };
}
