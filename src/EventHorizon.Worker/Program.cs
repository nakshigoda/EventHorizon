using EventHorizon.Infrastructure;
using EventHorizon.Worker;

var builder = Host.CreateApplicationBuilder(args);

builder.Services.AddEventHorizonInfrastructure(builder.Configuration);
builder.Services.AddHostedService<EventProcessingWorker>();

var host = builder.Build();
host.Run();
