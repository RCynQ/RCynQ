using System.Net;
using FluentAssertions;
using RCynQ.UI.Services.Api;
using RCynQ.UI.Services.Configuration;
using RCynQ.UI.Services.Connection;
using RCynQ.UI.Tests.Support;

namespace RCynQ.UI.Tests.Connection;

/// <summary>
/// Tests of <see cref="ApiTokenHandler"/> and <see cref="ApiTokenProvider"/>.
/// </summary>
public sealed class ApiTokenHandlerTests : IDisposable
{
    /// <summary>The temporary directory.</summary>
    private readonly string _root = Directory.CreateDirectory(Path.Combine(Path.GetTempPath(), "rcynq-ui-token-tests", Guid.NewGuid().ToString("N"))).FullName;

    /// <summary>
    /// Verifies that a token file created after the UI started is picked up, and a rejected token is re-read.
    /// </summary>
    /// <returns>A task representing the test.</returns>
    [Fact]
    public async Task File_Token_Is_Read_Lazily_And_Refreshed_After_401()
    {
        var tokenFile = Path.Combine(_root, "api.token");
        var tokens = new ApiTokenProvider(new ServiceConnectionSettings(new Uri("http://127.0.0.1:1/"), string.Empty, tokenFile, "syncbridge.json"));
        var inner = new RecordingHttpHandler();
        using var client = new HttpClient(new ApiTokenHandler(TestTexts.Russian, tokens, inner)) { BaseAddress = new Uri("http://127.0.0.1:1/") };

        await client.GetAsync("state");
        File.WriteAllText(tokenFile, "first\n");
        inner.StatusCode = HttpStatusCode.Unauthorized;
        await client.GetAsync("state");
        File.WriteAllText(tokenFile, "second");
        inner.StatusCode = HttpStatusCode.OK;
        await client.GetAsync("state");
        await client.GetAsync("state");

        inner.Tokens.Should().Equal(null, "first", "second", "second");
    }

    /// <summary>
    /// Verifies that after a switch of the Workstation profile the token is read from the data folder of the new profile,
    /// not kept from the old one.
    /// </summary>
    [Fact]
    public void Token_Follows_The_Active_Profile()
    {
        var first = WriteProfile("first", "token-a");
        var second = WriteProfile("second", "token-b");
        var active = new ActiveConfigPath(first);
        var settings = new ServiceConnectionSettings(new Uri("http://127.0.0.1:1/"), string.Empty, "unused", first) { IsTokenFileDerived = true, ActivePath = active };
        var tokens = new ApiTokenProvider(settings);
        tokens.GetToken().Should().Be("token-a");

        active.Set(second);

        tokens.GetToken().Should().Be("token-b");
    }

    /// <summary>
    /// Verifies that an explicitly passed token is never replaced by file contents.
    /// </summary>
    [Fact]
    public void Explicit_Token_Is_Not_Re_Read()
    {
        var tokens = new ApiTokenProvider(new ServiceConnectionSettings(new Uri("http://127.0.0.1:1/"), "explicit", ApiTokenProvider.ARGUMENT_SOURCE, "syncbridge.json"));

        tokens.Invalidate();

        tokens.IsFileBacked.Should().BeFalse();
        tokens.GetToken().Should().Be("explicit");
    }

    /// <summary>
    /// Writes the configuration of a profile with its own data folder and API token.
    /// </summary>
    /// <param name="name">The folder of the profile.</param>
    /// <param name="token">The token in its data folder.</param>
    /// <returns>The configuration file.</returns>
    private string WriteProfile(string name, string token)
    {
        var folder = Directory.CreateDirectory(Path.Combine(_root, name)).FullName;
        var config = Path.Combine(folder, "syncbridge.json");
        File.WriteAllText(config, """{ "SyncBridge": { "NodeId": "ws", "DataRoot": "data" } }""");
        var keys = Directory.CreateDirectory(Path.Combine(folder, "data", "keys")).FullName;
        File.WriteAllText(Path.Combine(keys, "api.token"), token);
        return config;
    }

    /// <summary>
    /// Verifies that a token file containing header-breaking characters is refused instead of being sent.
    /// </summary>
    /// <returns>A task representing the test.</returns>
    [Fact]
    public async Task Tampered_Token_Is_Not_Sent()
    {
        var tokenFile = Path.Combine(_root, "api.token");
        File.WriteAllText(tokenFile, "abc\r\nX-Injected: 1");
        var tokens = new ApiTokenProvider(new ServiceConnectionSettings(new Uri("http://127.0.0.1:1/"), string.Empty, tokenFile, "syncbridge.json"));
        var inner = new RecordingHttpHandler();
        using var client = new HttpClient(new ApiTokenHandler(TestTexts.Russian, tokens, inner)) { BaseAddress = new Uri("http://127.0.0.1:1/") };

        var send = () => client.GetAsync("state");

        await send.Should().ThrowAsync<FormatException>();
        inner.Tokens.Should().BeEmpty();
    }

    /// <summary>
    /// Verifies that a token file worked out from the configuration follows a configuration written while the application
    /// runs (the first setup, a reset), while a token file named by an argument stays where it was named.
    /// </summary>
    /// <returns>A task representing the test.</returns>
    [Fact]
    public async Task Derived_Token_File_Follows_The_New_Configuration()
    {
        var config = Path.Combine(_root, "syncbridge.json");
        var before = ServiceConnectionResolver.DefaultTokenFile(null, config);
        File.WriteAllText(config, "{ \"SyncBridge\": { \"NodeId\": \"node-2\", \"DataRoot\": \"data-2\" } }");
        var after = Path.Combine(_root, "data-2", "keys", "api.token");
        Directory.CreateDirectory(Path.GetDirectoryName(after)!);
        File.WriteAllText(after, "new-token");

        var derived = new ApiTokenProvider(new ServiceConnectionSettings(new Uri("http://127.0.0.1:1/"), string.Empty, before, config) { IsTokenFileDerived = true });
        var named = new ApiTokenProvider(new ServiceConnectionSettings(new Uri("http://127.0.0.1:1/"), string.Empty, before, config));
        var inner = new RecordingHttpHandler();
        using var client = new HttpClient(new ApiTokenHandler(TestTexts.Russian, derived, inner)) { BaseAddress = new Uri("http://127.0.0.1:1/") };

        await client.GetAsync("state");

        inner.Tokens.Should().Equal("new-token");
        named.GetToken().Should().BeEmpty("a named file is read where it was named");
    }

    /// <inheritdoc />
    public void Dispose()
    {
        try
        {
            Directory.Delete(_root, recursive: true);
        }
        catch (IOException)
        {
            // Best effort cleanup.
        }
    }
}
