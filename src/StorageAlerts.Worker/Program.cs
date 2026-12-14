using StorageAlerts.Worker;

// PLACEHOLDER host for the future weather fetch job.
// Later: builder.Services.AddApplication(); builder.Services.AddInfrastructure(builder.Configuration);
var builder = Host.CreateApplicationBuilder(args);
builder.Services.AddHostedService<WeatherFetchWorker>();

var host = builder.Build();
host.Run();
