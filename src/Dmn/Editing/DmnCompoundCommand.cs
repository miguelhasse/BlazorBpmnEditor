using System.Collections.Immutable;
using Hasseware.AspNetCore.Components.Dmn.Model;

namespace Hasseware.AspNetCore.Components.Dmn.Editing;

/// <summary>Applies several edits as one all-or-nothing history entry.</summary>
public sealed record DmnCompoundCommand : IDmnEditCommand
{
    /// <summary>Copies the supplied commands in application order.</summary>
    public DmnCompoundCommand(IEnumerable<IDmnEditCommand> commands)
    {
        ArgumentNullException.ThrowIfNull(commands);
        Commands = commands.ToImmutableArray();
        if (Commands.Any(static command => command is null))
        {
            throw new ArgumentException("A compound edit cannot contain a null command.", nameof(commands));
        }
    }

    /// <summary>The commands in application order.</summary>
    public ImmutableArray<IDmnEditCommand> Commands { get; }

    /// <inheritdoc />
    public DmnEditResult Apply(DmnDocument document)
    {
        ArgumentNullException.ThrowIfNull(document);
        var current = document;
        foreach (var command in Commands)
        {
            var result = command.Apply(current);
            if (!result.IsSuccess)
            {
                return result;
            }

            current = result.Document!;
        }

        return ReferenceEquals(current, document) ? DmnEditResult.NoChange(document) : DmnEditResult.Success(current);
    }
}
