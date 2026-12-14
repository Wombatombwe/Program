using ConfigMind.Application.Configuration.Engine;
using ConfigMind.Domain.Configuration;

namespace ConfigMind.Application.Configuration.Formats.Ini;

public static class IniFormat
{
    public static ConfigurationFormatDefinition Create() =>
        new(ConfigFormat.Ini, "INI", StringComparer.OrdinalIgnoreCase, new IniParser(), new IniWriter(), new IniValidator());
}
