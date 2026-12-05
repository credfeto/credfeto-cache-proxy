using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using Credfeto.Cache.Proxy.Server.Helpers;
using FunFair.Test.Common;
using Microsoft.Extensions.Configuration;
using Serilog;
using Serilog.Core;
using Serilog.Events;
using Xunit;

namespace Credfeto.Cache.Proxy.Server.Tests.Helpers;

public sealed class LoggingLevelsTests : TestBase
{
    private const string ASP_NET_CORE_CATEGORY = "Microsoft.AspNetCore.Hosting.Diagnostics";
    private const string APP_CATEGORY = "Credfeto.Cache.Proxy.Server.Middleware.CacheMiddleware";

    [Fact]
    public async Task ShippedSettings_DropAspNetCoreInformation_KeepAppInformationAsync()
    {
        IConfiguration settings = new ConfigurationBuilder()
            .SetBasePath(AppContext.BaseDirectory)
            .AddJsonFile(path: "appsettings.json", optional: false, reloadOnChange: false)
            .Build();

        IReadOnlyList<LogEvent> written = await WriteSamplesAsync(settings);

        Assert.DoesNotContain(written, e => IsFrom(logEvent: e, category: ASP_NET_CORE_CATEGORY));
        Assert.Contains(written, e =>
            IsFrom(logEvent: e, category: APP_CATEGORY) && e.Level == LogEventLevel.Information
        );
        Assert.DoesNotContain(written, e => e.Level == LogEventLevel.Debug);
    }

    [Fact]
    public async Task CategoryOverride_FromEnvironmentStyleKey_BringsAspNetCoreInformationBackAsync()
    {
        IConfiguration settings = Build(
            new Dictionary<string, string?>(StringComparer.Ordinal)
            {
                ["Logging:LogLevel:Default"] = "Information",
                ["Logging:LogLevel:Microsoft.AspNetCore"] = "Warning",
            },
            new Dictionary<string, string?>(StringComparer.Ordinal)
            {
                ["Logging:LogLevel:Microsoft.AspNetCore"] = "Information",
            }
        );

        IReadOnlyList<LogEvent> written = await WriteSamplesAsync(settings);

        Assert.Contains(written, e =>
            IsFrom(logEvent: e, category: ASP_NET_CORE_CATEGORY) && e.Level == LogEventLevel.Information
        );
    }

    [Fact]
    public async Task DefaultDebug_WritesDebugAsync()
    {
        IConfiguration settings = Build(
            new Dictionary<string, string?>(StringComparer.Ordinal) { ["Logging:LogLevel:Default"] = "Debug" }
        );

        IReadOnlyList<LogEvent> written = await WriteSamplesAsync(settings);

        Assert.Contains(written, e => e.Level == LogEventLevel.Debug);
    }

    [Fact]
    public async Task NoLoggingSection_DefaultsToInformationAsync()
    {
        IConfiguration settings = Build(new Dictionary<string, string?>(StringComparer.Ordinal));

        IReadOnlyList<LogEvent> written = await WriteSamplesAsync(settings);

        Assert.DoesNotContain(written, e => e.Level == LogEventLevel.Debug);
        Assert.Contains(written, e => IsFrom(logEvent: e, category: ASP_NET_CORE_CATEGORY));
    }

    [Theory]
    [InlineData("Trace", LogEventLevel.Verbose)]
    [InlineData("Debug", LogEventLevel.Debug)]
    [InlineData("information", LogEventLevel.Information)]
    [InlineData(" Warning ", LogEventLevel.Warning)]
    [InlineData("Error", LogEventLevel.Error)]
    [InlineData("Critical", LogEventLevel.Fatal)]
    [InlineData("None", LogEventLevel.Fatal)]
    public static void TryParse_KnownLevels(string value, LogEventLevel expected)
    {
        Assert.True(LoggingLevels.TryParse(value: value, out LogEventLevel level), userMessage: "Should parse");
        Assert.Equal(expected: expected, actual: level);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("Loud")]
    public static void TryParse_UnknownLevels(string? value)
    {
        Assert.False(LoggingLevels.TryParse(value: value, out _), userMessage: "Should not parse");
    }

    private static IConfiguration Build(params IReadOnlyList<IReadOnlyDictionary<string, string?>> layers)
    {
        ConfigurationBuilder builder = new();

        foreach (IReadOnlyDictionary<string, string?> layer in layers)
        {
            builder.AddInMemoryCollection(layer);
        }

        return builder.Build();
    }

    private static bool IsFrom(LogEvent logEvent, string category)
    {
        return logEvent.Properties.TryGetValue(Constants.SourceContextPropertyName, out LogEventPropertyValue? value)
            && value is ScalarValue { Value: string source }
            && StringComparer.Ordinal.Equals(x: source, y: category);
    }

    private static async ValueTask<IReadOnlyList<LogEvent>> WriteSamplesAsync(IConfiguration settings)
    {
        CollectingSink sink = new();

        await using (
            Logger logger = new LoggerConfiguration().ApplyConfiguredLevels(settings).WriteTo.Sink(sink).CreateLogger()
        )
        {
            foreach (string category in new[] { ASP_NET_CORE_CATEGORY, APP_CATEGORY })
            {
                ILogger forCategory = logger.ForContext(Constants.SourceContextPropertyName, category);
                forCategory.Debug("debug message");
                forCategory.Information("information message");
            }
        }

        return sink.Events;
    }

    private sealed class CollectingSink : ILogEventSink
    {
        private readonly List<LogEvent> _events = [];

        public IReadOnlyList<LogEvent> Events => this._events;

        public void Emit(LogEvent logEvent)
        {
            this._events.Add(logEvent);
        }
    }
}
