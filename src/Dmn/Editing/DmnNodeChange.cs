namespace Hasseware.AspNetCore.Components.Dmn.Editing;

internal readonly record struct DmnNodeChange<T>(T? Value, string? Code = null, string? Message = null)
    where T : class
{
    public static DmnNodeChange<T> Changed(T value) => new(value);

    public static DmnNodeChange<T> Reject(string code, string message) => new(null, code, message);
}
