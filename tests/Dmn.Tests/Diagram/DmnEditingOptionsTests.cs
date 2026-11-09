namespace Hasseware.AspNetCore.Components.Dmn.Tests;

public sealed class DmnEditingOptionsTests
{
    [Theory]
    [InlineData(double.NaN)]
    [InlineData(double.PositiveInfinity)]
    [InlineData(0d)]
    [InlineData(-1d)]
    public void InvalidGridOrMovementIsRejected(double value)
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => (DmnEditingOptions.Default with { GridSize = value }).Validate());
        Assert.Throws<ArgumentOutOfRangeException>(() => (DmnEditingOptions.Default with
        {
            Keyboard = DmnKeyboardOptions.Default with { MoveStep = value },
        }).Validate());
    }

    [Theory]
    [InlineData("delete", "l", true)]
    [InlineData("delete", "Tab", false)]
    [InlineData("unsupported", "k", false)]
    public void UnsupportedOrReservedBindingsAreRejected(string command, string key, bool primary)
    {
        var options = DmnEditingOptions.Default with
        {
            Keyboard = DmnKeyboardOptions.Default with { Bindings = [new(command, key, primary)] },
        };
        Assert.Throws<ArgumentException>(options.Validate);
    }

    [Fact]
    public void RemappingCannotMutateSharedDefaultsAndDuplicateKeysAreRejected()
    {
        var remapped = DmnEditingOptions.Default with
        {
            Keyboard = DmnKeyboardOptions.Default with { Bindings = [new("copy", "k")] },
        };
        remapped.Validate();
        Assert.Contains(DmnKeyboardOptions.Default.Bindings, binding => binding.Command == "copy" && binding.Key == "c" && binding.Primary);
        Assert.Throws<ArgumentException>(() => (remapped with
        {
            Keyboard = remapped.Keyboard with { Bindings = [new("copy", "k"), new("paste", "K")] },
        }).Validate());
    }
}
