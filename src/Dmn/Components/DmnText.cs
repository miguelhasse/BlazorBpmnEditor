using System.Globalization;
using System.Resources;
using Hasseware.AspNetCore.Components.Dmn.Resources;
using Microsoft.Extensions.Localization;

namespace Hasseware.AspNetCore.Components.Dmn;

/// <summary>Resolves Core strings through a registered localizer, or the built-in resources without one.</summary>
internal static class DmnText
{
    private static readonly ResourceManager Resources = new(typeof(DmnStrings));

    public static Func<string, object[], string> Create(IServiceProvider? services)
    {
        if (services?.GetService(typeof(IStringLocalizer<DmnStrings>)) is IStringLocalizer<DmnStrings> localizer)
        {
            return (key, arguments) => arguments.Length == 0 ? localizer[key].Value : localizer[key, arguments].Value;
        }

        return Format;
    }

    public static string Format(string key, object[] arguments)
    {
        var text = Resources.GetString(key, CultureInfo.CurrentUICulture) ?? key;
        return arguments.Length == 0 ? text : string.Format(CultureInfo.CurrentCulture, text, arguments);
    }
}
