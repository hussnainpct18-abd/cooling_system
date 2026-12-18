# Weather ingestion flow (one scheduled run)

```mermaid
sequenceDiagram
    autonumber
    participant Timer as Worker<br/>(WeatherFetchWorker + PeriodicTimer)
    participant Svc as WeatherIngestionService
    participant Lock as IDistributedLock<br/>(MySQL GET_LOCK)
    participant Runs as IWeatherFetchRunRepository
    participant Locs as ILocationRepository
    participant Prov as OpenMeteoWeatherProvider<br/>(through Polly pipeline)
    participant Read as IWeatherReadingRepository

    Timer->>Svc: RunAsync(Scheduled) in a new DI scope
    Svc->>Lock: TryAcquireAsync("weather_ingestion")
    alt lock held by another run
        Lock-->>Svc: null
        Svc->>Runs: CreateRunAsync(status = Skipped)
        Svc-->>Timer: summary (Skipped)
    else lock acquired
        Lock-->>Svc: lock handle
        Svc->>Runs: CreateRunAsync(status = Running)
        Runs-->>Svc: runId
        Svc->>Locs: GetAllAsync() (active locations)
        Locs-->>Svc: locations

        par for each location (max MaxParallelLocations at once)
            Svc->>Prov: GetWeatherAsync(lat, lon)
            Note over Prov: total timeout → retry → circuit breaker → attempt timeout
            alt success
                Prov-->>Svc: observation + forecast (UTC)
                Svc->>Read: AddReadingsAsync(readings) (1 transaction, INSERT IGNORE)
                Read-->>Svc: rows stored
            else provider error (after retries / circuit open)
                Prov-->>Svc: WeatherProviderException
                Note over Svc: log it, continue with the other cities
            end
            Svc->>Runs: AddAttemptAsync(succeeded, httpStatus, durationMs, readingsStored)
        end

        Svc->>Runs: CompleteRunAsync(Succeeded / PartialFailure / Failed)
        Note over Svc: AlertEvaluationService.EvaluateAsync(AfterFetch, runId)<br/>(own lock alert_evaluation; an error here is logged, the weather run stays good)
        Svc->>Lock: dispose handle → RELEASE_LOCK
        Svc-->>Timer: summary
    end
    Timer->>Timer: wait for next tick (IntervalMinutes)
```
