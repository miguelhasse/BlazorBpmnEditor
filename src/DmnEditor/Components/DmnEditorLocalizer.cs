using System.Globalization;
using System.Resources;
using Hasseware.AspNetCore.Components.Dmn.Resources;
using Microsoft.Extensions.Localization;

namespace Hasseware.AspNetCore.Components.Dmn;

internal sealed class DmnEditorLocalizer(IServiceProvider services)
{
    private static readonly ResourceManager Resources = new(typeof(DmnEditorStrings));

    public string Text(string key, params object[] arguments)
    {
        var localizer = services.GetService(typeof(IStringLocalizer<DmnEditorStrings>)) as IStringLocalizer<DmnEditorStrings>;
        var localized = localizer?[key];
        var value = localized is { ResourceNotFound: false }
            ? localized.Value
            : Resources.GetString(key, CultureInfo.CurrentUICulture) ?? key;
        return arguments.Length == 0 ? value : string.Format(CultureInfo.CurrentCulture, value, arguments);
    }
}
