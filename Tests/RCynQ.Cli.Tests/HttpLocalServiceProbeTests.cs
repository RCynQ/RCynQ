using System.Net;
using FluentAssertions;
using RCynQ.Cli.Services;

namespace RCynQ.Cli.Tests;

/// <summary>
/// Tests of <see cref="HttpLocalServiceProbe"/>: whether the service of this node, not of another profile on the same
/// port, runs.
/// </summary>
public sealed class HttpLocalServiceProbeTests
{
    /// <summary>
    /// Verifies that the service of the node itself counts as running.
    /// </summary>
    /// <returns>A task representing the test.</returns>
    [Fact]
    public async Task Same_Node_Is_Running()
    {
        var probe = new HttpLocalServiceProbe(new AnsweringHandler("""{"status":"ok","role":"Workstation","nodeId":"WS-A"}"""));

        (await probe.IsRunningAsync(18443, "ws-a", CancellationToken.None)).Should().BeTrue("the identifiers are compared without regard to case");
    }

    /// <summary>
    /// Verifies that the service of another node on the same port does not count.
    /// </summary>
    /// <returns>A task representing the test.</returns>
    [Fact]
    public async Task Other_Node_Is_Not_Running()
    {
        var probe = new HttpLocalServiceProbe(new AnsweringHandler("""{"status":"ok","role":"Workstation","nodeId":"ws-b"}"""));

        (await probe.IsRunningAsync(18443, "ws-a", CancellationToken.None)).Should().BeFalse();
    }

    /// <summary>
    /// Verifies that a service of an earlier version, which does not name its node, counts as running.
    /// </summary>
    /// <returns>A task representing the test.</returns>
    [Fact]
    public async Task Service_Without_Node_Is_Running()
    {
        var probe = new HttpLocalServiceProbe(new AnsweringHandler("""{"status":"ok","role":"Origin"}"""));

        (await probe.IsRunningAsync(18443, "ws-a", CancellationToken.None)).Should().BeTrue();
    }

    /// <summary>
    /// Verifies that a refused connection means the port is free.
    /// </summary>
    /// <returns>A task representing the test.</returns>
    [Fact]
    public async Task Refused_Connection_Is_Not_Running()
    {
        var probe = new HttpLocalServiceProbe(new AnsweringHandler(null));

        (await probe.IsRunningAsync(18443, "ws-a", CancellationToken.None)).Should().BeFalse();
    }

    /// <summary>
    /// Answers every request with a fixed body, or refuses the connection.
    /// </summary>
    private sealed class AnsweringHandler : HttpMessageHandler
    {
        /// <summary>The body of the answer, or <see langword="null"/> to refuse the connection.</summary>
        private readonly string? _body;

        /// <summary>
        /// Initializes a new instance of the <see cref="AnsweringHandler"/> class.
        /// </summary>
        /// <param name="body">The body of the answer, or <see langword="null"/> to refuse the connection.</param>
        public AnsweringHandler(string? body) => _body = body;

        /// <inheritdoc />
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
            => _body is null
                ? throw new HttpRequestException("refused")
                : Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK) { Content = new StringContent(_body) });
    }
}
