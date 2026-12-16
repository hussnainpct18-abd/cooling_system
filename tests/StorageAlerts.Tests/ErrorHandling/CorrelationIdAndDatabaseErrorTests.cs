using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Http.Features;
using Microsoft.Extensions.Logging.Abstractions;
using MySqlConnector;
using StorageAlerts.Api.Middleware;
using StorageAlerts.Infrastructure.Persistence;

namespace StorageAlerts.Tests.ErrorHandling;

/// <summary>CorrelationIdMiddleware (header in/out) and DatabaseErrors (which MySQL errors mean 503).</summary>
public class CorrelationIdAndDatabaseErrorTests
{
    /// <summary>Runs the middleware once and returns (id seen inside the pipeline, id sent in the response).</summary>
    private static async Task<(string? Inside, string Outgoing)> RunAsync(string? incomingHeader)
    {
        var context = new DefaultHttpContext();
        var responseFeature = new StartableResponseFeature();
        context.Features.Set<IHttpResponseFeature>(responseFeature);
        if (incomingHeader is not null)
        {
            context.Request.Headers[CorrelationIdMiddleware.HeaderName] = incomingHeader;
        }

        string? inside = null;
        var middleware = new CorrelationIdMiddleware(ctx =>
        {
            inside = CorrelationIdMiddleware.Get(ctx);
            return Task.CompletedTask;
        }, NullLogger<CorrelationIdMiddleware>.Instance);

        await middleware.InvokeAsync(context);
        await responseFeature.StartAsync(); // like the server does before sending headers

        return (inside, context.Response.Headers[CorrelationIdMiddleware.HeaderName].ToString());
    }

    [Fact]
    public async Task IncomingCorrelationId_IsReused_AndReturned()
    {
        var (inside, outgoing) = await RunAsync("order-sync-42");

        Assert.Equal("order-sync-42", inside);
        Assert.Equal("order-sync-42", outgoing);
    }

    [Fact]
    public async Task MissingCorrelationId_IsCreated()
    {
        var (inside, outgoing) = await RunAsync(null);

        Assert.False(string.IsNullOrEmpty(inside));
        Assert.Equal(inside, outgoing);
    }

    [Fact]
    public async Task UnsafeCorrelationId_IsReplaced()
    {
        var (inside, _) = await RunAsync("bad\r\nFAKE LOG LINE");

        Assert.DoesNotContain("FAKE", inside);
    }

    [Fact]
    public async Task MySqlServerNotReachable_CountsAsUnavailable()
    {
        // A REAL MySqlException: port 1 on this machine has no MySQL server, so the connect fails at once.
        await using var connection = new MySqlConnection("Server=127.0.0.1;Port=1;User ID=x;Password=x;Connect Timeout=2;Pooling=false");
        var ex = await Assert.ThrowsAsync<MySqlException>(() => connection.OpenAsync());

        Assert.True(DatabaseErrors.IsUnavailable(ex));
    }

    [Fact]
    public void ProgrammingErrors_AreNotUnavailable()
    {
        Assert.False(DatabaseErrors.IsUnavailable(new InvalidOperationException("bug")));
        Assert.True(DatabaseErrors.IsUnavailable(new TimeoutException()));
    }

    /// <summary>DefaultHttpContext never "starts" a response, so OnStarting callbacks are run by hand here.</summary>
    private sealed class StartableResponseFeature : HttpResponseFeature
    {
        private readonly List<(Func<object, Task> Callback, object State)> _onStarting = [];

        public override void OnStarting(Func<object, Task> callback, object state) => _onStarting.Add((callback, state));

        public async Task StartAsync()
        {
            foreach (var (callback, state) in _onStarting)
            {
                await callback(state);
            }
        }
    }
}
