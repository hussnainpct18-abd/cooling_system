using System.Text.Json;
using FluentValidation;
using Microsoft.Extensions.Options;
using StorageAlerts.Application.Common;
using StorageAlerts.Application.Weather;
using StorageAlerts.Domain.Entities;

namespace StorageAlerts.Application.Alerts;

/// <summary>The alert use cases of the API: list, detail, summary, acknowledge, resolve, evaluation history.</summary>
public interface IAlertService
{
    Task<ServiceResult<AlertListResponse>> SearchAsync(AlertQuery query, CancellationToken ct);
    Task<ServiceResult<AlertDetailResponse>> GetDetailAsync(long id, CancellationToken ct);
    Task<AlertSummaryResponse> GetSummaryAsync(CancellationToken ct);
    Task<ServiceResult<AlertDetailResponse>> AcknowledgeAsync(long id, int userId, AcknowledgeAlertRequest request,
        CancellationToken ct);
    Task<ServiceResult<AlertDetailResponse>> ResolveAsync(long id, int userId, ResolveAlertRequest request,
        CancellationToken ct);
    Task<ServiceResult<PagedResult<EvaluationRunResponse>>> GetEvaluationRunsAsync(EvaluationRunQuery query,
        CancellationToken ct);
}

public sealed class AlertService : IAlertService
{
    /// <summary>serverTimeUtc is this much EARLIER than "now": an overlap, so no change is ever missed by polling.</summary>
    public static readonly TimeSpan PollingOverlap = TimeSpan.FromSeconds(5);

    private readonly IAlertRepository _alerts;
    private readonly IAlertEvaluationRunRepository _runs;
    private readonly IWeatherReadingRepository _readings;
    private readonly IValidator<AlertQuery> _queryValidator;
    private readonly IValidator<AcknowledgeAlertRequest> _ackValidator;
    private readonly IValidator<ResolveAlertRequest> _resolveValidator;
    private readonly IValidator<EvaluationRunQuery> _runQueryValidator;
    private readonly AlertOptions _options;
    private readonly TimeProvider _clock;

    public AlertService(
        IAlertRepository alerts,
        IAlertEvaluationRunRepository runs,
        IWeatherReadingRepository readings,
        IValidator<AlertQuery> queryValidator,
        IValidator<AcknowledgeAlertRequest> ackValidator,
        IValidator<ResolveAlertRequest> resolveValidator,
        IValidator<EvaluationRunQuery> runQueryValidator,
        IOptions<AlertOptions> options,
        TimeProvider clock)
    {
        _alerts = alerts;
        _runs = runs;
        _readings = readings;
        _queryValidator = queryValidator;
        _ackValidator = ackValidator;
        _resolveValidator = resolveValidator;
        _runQueryValidator = runQueryValidator;
        _options = options.Value;
        _clock = clock;
    }

    public async Task<ServiceResult<AlertListResponse>> SearchAsync(AlertQuery query, CancellationToken ct)
    {
        var validation = await _queryValidator.ValidateAsync(query, ct);
        if (!validation.IsValid)
        {
            return ServiceResult<AlertListResponse>.Invalid(validation.ToErrorDictionary());
        }

        // Taken BEFORE the query: anything saved while the query runs is newer, so the next poll sees it.
        var serverTime = _clock.GetUtcNow().UtcDateTime - PollingOverlap;
        var normalised = query with
        {
            RaisedFromUtc = AsUtc(query.RaisedFromUtc),
            RaisedToUtc = AsUtc(query.RaisedToUtc),
            ChangedSinceUtc = AsUtc(query.ChangedSinceUtc),
            Search = string.IsNullOrWhiteSpace(query.Search) ? null : query.Search.Trim()
        };
        var (items, total) = await _alerts.SearchAsync(normalised, ct);
        var totalPages = (int)Math.Ceiling(total / (double)query.PageSize);

        return ServiceResult<AlertListResponse>.Success(
            new AlertListResponse(items, query.Page, query.PageSize, total, totalPages, serverTime));
    }

    public async Task<ServiceResult<AlertDetailResponse>> GetDetailAsync(long id, CancellationToken ct)
    {
        var item = await _alerts.GetListItemAsync(id, ct);
        var alert = await _alerts.GetByIdAsync(id, ct);
        if (item is null || alert is null)
        {
            return ServiceResult<AlertDetailResponse>.NotFound($"Alert with id {id} was not found.");
        }

        var snapshot = JsonSerializer.Deserialize<AlertSnapshot>(alert.SnapshotJson, AlertEvaluationService.SnapshotJson)!;
        var first = alert.FirstReadingId is { } f ? await _readings.GetByIdAsync(f, ct) : null;
        var latest = alert.LatestReadingId is { } l ? await _readings.GetByIdAsync(l, ct) : null;
        var events = await _alerts.GetEventsAsync(id, ct);
        var resolvedBy = alert.ResolvedByUserId is null
            ? null
            : events.LastOrDefault(e => e.Type == Domain.Enums.AlertEventType.Resolved)?.ActorName;

        return ServiceResult<AlertDetailResponse>.Success(new AlertDetailResponse(
            item, snapshot, ToResponse(first), ToResponse(latest), events, _options.ClearChecksToResolve,
            alert.RaisedByEvaluationRunId, resolvedBy));
    }

    public Task<AlertSummaryResponse> GetSummaryAsync(CancellationToken ct) =>
        _alerts.GetSummaryAsync(_clock.GetUtcNow().UtcDateTime - PollingOverlap, ct);

    public async Task<ServiceResult<AlertDetailResponse>> AcknowledgeAsync(long id, int userId,
        AcknowledgeAlertRequest request, CancellationToken ct)
    {
        var validation = await _ackValidator.ValidateAsync(request, ct);
        if (!validation.IsValid)
        {
            return ServiceResult<AlertDetailResponse>.Invalid(validation.ToErrorDictionary());
        }

        var note = string.IsNullOrWhiteSpace(request.Note) ? null : request.Note.Trim();
        var outcome = await _alerts.AcknowledgeAsync(id, userId, note, request.ExpectedVersion,
            _clock.GetUtcNow().UtcDateTime, ct);
        return await AfterActionAsync(id, outcome, ct);
    }

    public async Task<ServiceResult<AlertDetailResponse>> ResolveAsync(long id, int userId, ResolveAlertRequest request,
        CancellationToken ct)
    {
        var validation = await _resolveValidator.ValidateAsync(request, ct);
        if (!validation.IsValid)
        {
            return ServiceResult<AlertDetailResponse>.Invalid(validation.ToErrorDictionary());
        }

        var outcome = await _alerts.ResolveAsync(id, userId, request.Note.Trim(), request.ExpectedVersion,
            _clock.GetUtcNow().UtcDateTime, ct);
        return await AfterActionAsync(id, outcome, ct);
    }

    public async Task<ServiceResult<PagedResult<EvaluationRunResponse>>> GetEvaluationRunsAsync(
        EvaluationRunQuery query, CancellationToken ct)
    {
        var validation = await _runQueryValidator.ValidateAsync(query, ct);
        if (!validation.IsValid)
        {
            return ServiceResult<PagedResult<EvaluationRunResponse>>.Invalid(validation.ToErrorDictionary());
        }

        var page = await _runs.GetPageAsync(query, ct);
        return ServiceResult<PagedResult<EvaluationRunResponse>>.Success(new PagedResult<EvaluationRunResponse>(
            page.Items.Select(AlertEvaluationService.ToResponse).ToList(), page.Page, page.PageSize, page.TotalCount));
    }

    /// <summary>Outcome of acknowledge/resolve -> result. On success the client gets the fresh detail.</summary>
    private async Task<ServiceResult<AlertDetailResponse>> AfterActionAsync(long id, AlertActionOutcome outcome,
        CancellationToken ct) => outcome switch
    {
        AlertActionOutcome.Done => await GetDetailAsync(id, ct),
        AlertActionOutcome.NotFound => ServiceResult<AlertDetailResponse>.NotFound($"Alert with id {id} was not found."),
        AlertActionOutcome.AlreadyResolved => ServiceResult<AlertDetailResponse>.Conflict(
            "This alert is already resolved."),
        _ => ServiceResult<AlertDetailResponse>.Conflict(
            "This alert was changed by someone else since you loaded it. Reload it and try again.")
    };

    private static WeatherReadingResponse? ToResponse(WeatherReading? r) => r is null
        ? null
        : new WeatherReadingResponse(r.Id, r.LocationId, r.FetchRunId, r.ReadingType, r.ValidAtUtc, r.FetchedAtUtc,
            r.TemperatureC, r.HumidityPct, r.Source);

    private static DateTime? AsUtc(DateTime? value) => value switch
    {
        null => null,
        { Kind: DateTimeKind.Utc } v => v,
        { Kind: DateTimeKind.Local } v => v.ToUniversalTime(),
        var v => DateTime.SpecifyKind(v.Value, DateTimeKind.Utc)
    };
}
