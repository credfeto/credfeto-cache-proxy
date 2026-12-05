using System;
using Microsoft.Extensions.Configuration;
using Serilog;
using Serilog.Events;

namespace Credfeto.Cache.Proxy.Server.Helpers;

public static class LoggingLevels
{
    private const string LOG_LEVEL_SECTION = "Logging:LogLevel";
    private const string DEFAULT_KEY = "Default";

    // Serilog is the only logging provider, so the Logging:LogLevel settings are applied to it here:
    // Default becomes the minimum level and every other key a per-category override.
    // Reads the section key by key (no reflection binding), so it is safe when trimmed.
    public static LoggerConfiguration ApplyConfiguredLevels(
        this LoggerConfiguration configuration,
        IConfiguration settings
    )
    {
        LoggerConfiguration result = configuration.MinimumLevel.Information();

        foreach (IConfigurationSection entry in settings.GetSection(LOG_LEVEL_SECTION).GetChildren())
        {
            if (!TryParse(value: entry.Value, out LogEventLevel level))
            {
                continue;
            }

            result = StringComparer.OrdinalIgnoreCase.Equals(x: entry.Key, y: DEFAULT_KEY)
                ? result.MinimumLevel.Is(level)
                : result.MinimumLevel.Override(source: entry.Key, minimumLevel: level);
        }

        return result;
    }

    public static bool TryParse(string? value, out LogEventLevel level)
    {
        switch (value?.Trim().ToUpperInvariant())
        {
            case "TRACE":
            case "VERBOSE":
                level = LogEventLevel.Verbose;

                return true;
            case "DEBUG":
                level = LogEventLevel.Debug;

                return true;
            case "INFORMATION":
                level = LogEventLevel.Information;

                return true;
            case "WARNING":
                level = LogEventLevel.Warning;

                return true;
            case "ERROR":
                level = LogEventLevel.Error;

                return true;
            case "CRITICAL":
            case "FATAL":
            case "NONE":
                level = LogEventLevel.Fatal;

                return true;
            default:
                level = LogEventLevel.Information;

                return false;
        }
    }
}
