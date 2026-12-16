using System.Text.Json;
using FluentValidation;
using FluentValidation.Results;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging.Abstractions;
using NSubstitute;
using StorageAlerts.Api.ErrorHandling;
using StorageAlerts.Application.Common;

namespace StorageAlerts.Tests.ErrorHandling;

/// <summary>
/// One test per exception -> HTTP mapping of GlobalExceptionHandler. No web server: a DefaultHttpContext
/// plus the real ProblemDetails service (with the app's own customisation) writes into a memory stream.
/// </summary>
public class GlobalExceptionHandlerTests
{
    private const string CorrelationId = "test-correlation-1";

    private static (GlobalExceptionHandler Handler, DefaultHttpContext Context) Create(string environment = "Production")
    {
        var services = new ServiceCollection();
        services.AddLogging();
        services.AddProblemDetails(o => o.CustomizeProblemDetails = ProblemDetailsSetup.Customize);
        var provider = services.BuildServiceProvider();

        var context = new DefaultHttpContext { RequestServices = provider };
        context.Request.Method = "GET";
        context.Request.Path = "/api/test";
        context.Response.Body = new MemoryStream();
        context.Items["CorrelationId"] = CorrelationId; // what CorrelationIdMiddleware would have stored

        var env = Substitute.For<IHostEnvironment>();
        env.EnvironmentName.Returns(environment);

        var handler = new GlobalExceptionHandler(provider.GetRequiredService<IProblemDetailsService>(), env,
            NullLogger<GlobalExceptionHandler>.Instance);
        return (handler, context);
    }

    private static async Task<JsonElement> HandleAsync(GlobalExceptionHandler handler, HttpContext context, Exception ex)
    {
        var handled = await handler.TryHandleAsync(context, ex, CancellationToken.None);
        Assert.True(handled);

        context.Response.Body.Position = 0;
        return JsonDocument.Parse(context.Response.Body).RootElement;
    }

    [Fact]
    public async Task ValidationException_Returns400_WithCamelCaseFieldNames()
    {
        var (handler, context) = Create();
        var ex = new ValidationException([new ValidationFailure("CountryCode", "Must be 2 letters.")]);

        var body = await HandleAsync(handler, context, ex);

        Assert.Equal(400, context.Response.StatusCode);
        Assert.Equal("Must be 2 letters.", body.GetProperty("errors").GetProperty("countryCode")[0].GetString());
    }

    [Fact]
    public async Task NotFoundException_Returns404_WithMessage()
    {
        var (handler, context) = Create();

        var body = await HandleAsync(handler, context, new NotFoundException("Room 7 was not found."));

        Assert.Equal(404, context.Response.StatusCode);
        Assert.Equal("Room 7 was not found.", body.GetProperty("detail").GetString());
    }

    [Fact]
    public async Task DuplicateEntityException_Returns409()
    {
        var (handler, context) = Create();

        await HandleAsync(handler, context, new DuplicateEntityException("Name already exists."));

        Assert.Equal(409, context.Response.StatusCode);
    }

    [Fact]
    public async Task BusinessRuleException_Returns422()
    {
        var (handler, context) = Create();

        var body = await HandleAsync(handler, context, new BusinessRuleException("Stock cannot go below zero."));

        Assert.Equal(422, context.Response.StatusCode);
        Assert.Equal("Stock cannot go below zero.", body.GetProperty("detail").GetString());
    }

    [Fact]
    public async Task DatabaseTimeout_Returns503_WithRetryAfterHeader()
    {
        var (handler, context) = Create();

        await HandleAsync(handler, context, new TimeoutException("The operation has timed out."));

        Assert.Equal(503, context.Response.StatusCode);
        Assert.Equal(GlobalExceptionHandler.RetryAfterSeconds.ToString(), context.Response.Headers.RetryAfter.ToString());
    }

    [Fact]
    public async Task ClientCancelledRequest_IsHandled_WithoutBody()
    {
        var (handler, context) = Create();
        using var aborted = new CancellationTokenSource();
        aborted.Cancel();
        context.RequestAborted = aborted.Token;

        var handled = await handler.TryHandleAsync(context, new OperationCanceledException(), CancellationToken.None);

        Assert.True(handled);
        Assert.Equal(0, context.Response.Body.Length); // nobody is listening: no error body
        Assert.Equal(StatusCodes.Status499ClientClosedRequest, context.Response.StatusCode);
    }

    [Fact]
    public async Task UnknownException_Returns500_GenericMessage_NoStackTraceInProduction()
    {
        var (handler, context) = Create("Production");

        var body = await HandleAsync(handler, context, new InvalidOperationException("SELECT * FROM secret_table failed"));

        Assert.Equal(500, context.Response.StatusCode);
        Assert.DoesNotContain("secret_table", body.GetRawText());   // internal details never leak
        Assert.False(body.TryGetProperty("exception", out _));
        Assert.Equal(CorrelationId, body.GetProperty("correlationId").GetString());
        Assert.True(body.TryGetProperty("traceId", out _));
    }

    [Fact]
    public async Task UnknownException_InDevelopment_IncludesStackTrace()
    {
        var (handler, context) = Create("Development");

        var body = await HandleAsync(handler, context, new InvalidOperationException("boom"));

        Assert.Contains("InvalidOperationException", body.GetProperty("exception").GetString());
    }
}
