using Yuzuy.Application;
using Yuzuy.Infrastructure;
using Yuzuy.ServiceDefaults;
using Yuzuy.Worker;

var builder = Host.CreateApplicationBuilder(args);

builder.AddServiceDefaults();
builder.Services.AddApplication();
builder.Services.AddInfrastructure(builder.Configuration);
builder.Services.AddHostedService<CheckSchedulerWorker>();
builder.Services.AddHostedService<RollupAndRetentionWorker>();

var host = builder.Build();
host.Run();

// Explicitly internal: the ASP.NET Core generator would make it public and clash with the API's in the tests.
internal partial class Program;
