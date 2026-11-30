using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Paczka.Api.Logging;
using Serilog;
using Serilog.Core;
using Serilog.Events;

namespace Paczka.Api.Tests;

/// <summary>Graylog logging (D31): properties on every event; no sink and no UDP traffic without an address.</summary>
public sealed class GraylogLoggingTests
{
    private sealed class CollectingSink : ILogEventSink
    {
        public List<LogEvent> Events { get; } = [];
        public void Emit(LogEvent logEvent) => Events.Add(logEvent);
    }

    private static IHostEnvironment Env(string name)
    {
        var env = Substitute.For<IHostEnvironment>();
        env.EnvironmentName.Returns(name);
        return env;
    }

    private static IConfiguration Config(params (string Key, string? Value)[] values) =>
        new ConfigurationBuilder().AddInMemoryCollection(values.Select(v => new KeyValuePair<string, string?>(v.Key, v.Value))).Build();

    [Fact]
    public void WriteToGraylog_AppNameSet_AddsEnvironmentAndAppName()
    {
        var sink = new CollectingSink();
        using (var logger = new LoggerConfiguration()
                   .WriteTo.Sink(sink)
                   .WriteToGraylog(Config(("Graylog:AppName", "paczka-api")), Env("Production"))
                   .CreateLogger())
        {
            logger.Information("hello");
        }

        var properties = sink.Events.Should().ContainSingle().Which.Properties;
        properties["Environment"].Should().BeEquivalentTo(new ScalarValue("Production"));
        properties["AppName"].Should().BeEquivalentTo(new ScalarValue("paczka-api"));
    }

    [Fact]
    public void WriteToGraylog_NoAppName_AddsOnlyEnvironment()
    {
        var sink = new CollectingSink();
        using (var logger = new LoggerConfiguration().WriteTo.Sink(sink).WriteToGraylog(Config(), Env("Development")).CreateLogger())
        {
            logger.Information("hello");
        }

        var properties = sink.Events.Should().ContainSingle().Which.Properties;
        properties.Should().ContainKey("Environment").And.NotContainKey("AppName");
    }

    [Fact]
    public void Configuration_Default_NoGraylogAddressAndApiAppName()
    {
        // tests and local runs must not send to Graylog: the address comes only from the cluster's config
        using var factory = new ApiFactory();
        var options = factory.Services.GetRequiredService<IConfiguration>().GetSection(GraylogOptions.Section).Get<GraylogOptions>();

        options.Should().NotBeNull();
        options!.Address.Should().BeNullOrEmpty();
        options.AppName.Should().Be("paczka-api");
        options.Port.Should().Be(5555);
        options.MinimumLevel.Should().Be(LogEventLevel.Information);
    }

    [Theory]
    [InlineData("/api/v1/points", 200, false, LogEventLevel.Information)]
    [InlineData("/api/v1/points", 404, false, LogEventLevel.Information)]
    [InlineData("/api/v1/points", 500, false, LogEventLevel.Error)]
    [InlineData("/api/v1/points", 503, false, LogEventLevel.Error)]
    [InlineData("/api/v1/points", 200, true, LogEventLevel.Error)]
    [InlineData("/health", 200, false, LogEventLevel.Verbose)]
    [InlineData("/health", 503, false, LogEventLevel.Error)]
    [InlineData("/health", 200, true, LogEventLevel.Error)]
    public void RequestLogLevel_PathStatusException_ExpectedLevel(string path, int status, bool withException, LogEventLevel expected)
    {
        var http = new Microsoft.AspNetCore.Http.DefaultHttpContext();
        http.Request.Path = path;
        http.Response.StatusCode = status;

        RequestLogLevel.Get(http, 12.3, withException ? new InvalidOperationException("boom") : null).Should().Be(expected);
    }
}
