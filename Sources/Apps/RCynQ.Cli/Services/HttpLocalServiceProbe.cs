using System.Globalization;
using System.Text.Json;
using RCynQ.Core.Api;

namespace RCynQ.Cli.Services;

/// <summary>
/// <see cref="ILocalServiceProbe"/> that asks <see cref="ApiRoutes.HEALTH"/> of the local API, which needs no token.
/// </summary>
public sealed class HttpLocalServiceProbe : ILocalServiceProbe
{
    /// <summary>
    /// How long the probe waits for an answer: the service answers on loopback at once.
    /// </summary>
    private static readonly TimeSpan _timeout = TimeSpan.FromSeconds(2);

    /// <summary>
    /// The JSON options of the answer.
    /// </summary>
    private static readonly JsonSerializerOptions _json = new(JsonSerializerDefaults.Web);

    /// <summary>
    /// The handler of the requests, or <see langword="null"/> for the default one.
    /// </summary>
    private readonly HttpMessageHandler? _handler;

    /// <summary>
    /// Initializes a new instance of the <see cref="HttpLocalServiceProbe"/> class.
    /// </summary>
    /// <param name="handler">The handler of the requests; <see langword="null"/> uses the default one.</param>
    public HttpLocalServiceProbe(HttpMessageHandler? handler = null)
    {
        _handler = handler;
    }

    /// <inheritdoc />
    public async Task<bool> IsRunningAsync(int port, string nodeId, CancellationToken cancellationToken)
    {
        using var client = _handler is null ? new HttpClient() : new HttpClient(_handler, disposeHandler: false);
        client.Timeout = _timeout;
        var uri = new Uri(string.Create(CultureInfo.InvariantCulture, $"http://127.0.0.1:{port}{ApiRoutes.HEALTH}"));

        string body;
        try
        {
            using var response = await client.GetAsync(uri, cancellationToken);
            body = await response.Content.ReadAsStringAsync(cancellationToken);
        }
        catch (HttpRequestException)
        {
            // Only a refused connection means the port is free.
            return false;
        }
        catch (TaskCanceledException) when (!cancellationToken.IsCancellationRequested)
        {
            return false;
        }

        // Any other answer means the port is taken; only a service that names another node is not this one.
        var answered = TryRead(body)?.NodeId;
        return string.IsNullOrEmpty(answered) || string.Equals(answered, nodeId, StringComparison.OrdinalIgnoreCase);
    }

    /// <summary>
    /// Reads the answer of the health endpoint.
    /// </summary>
    /// <param name="body">The body of the answer.</param>
    /// <returns>The answer, or <see langword="null"/> when it is not one.</returns>
    private static HealthResponse? TryRead(string body)
    {
        try
        {
            return JsonSerializer.Deserialize<HealthResponse>(body, _json);
        }
        catch (JsonException)
        {
            return null;
        }
    }
}
