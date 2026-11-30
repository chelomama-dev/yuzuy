using Yuzuy.Application;
using Yuzuy.Infrastructure;
using Yuzuy.ServiceDefaults;
using Yuzuy.Worker;

var builder = Host.CreateApplicationBuilder(args);

builder.AddServiceDefaults();
builder.Services.AddApplication();
builder.Services.AddInfrastructure(builder.Configuration);
builder.Services.AddHostedService<CheckSchedulerWorker>();

var host = builder.Build();
host.Run();
