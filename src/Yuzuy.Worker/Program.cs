using Yuzuy.Application;
using Yuzuy.Application.Checks;
using Yuzuy.Infrastructure;
using Yuzuy.ServiceDefaults;
using Yuzuy.Worker;

var builder = Host.CreateApplicationBuilder(args);

builder.AddServiceDefaults();
builder.Services.AddApplication();
builder.Services.AddInfrastructure(builder.Configuration);
builder.Services.Configure<CheckSchedulePolicy>(builder.Configuration.GetSection(CheckSchedulePolicy.SectionName));
builder.Services.AddSingleton<CheckActivity>();
builder.Services.AddHostedService<CheckSchedulerWorker>();
builder.Services.AddHostedService<RollupAndRetentionWorker>();
builder.Services.AddHostedService<EmailDispatchWorker>();
builder.Services.AddHostedService<ChannelDispatchWorker>();
builder.Services.AddHostedService<IdentityDeletionWorker>();

var host = builder.Build();
host.Run();

// Explicitly internal: the ASP.NET Core generator would make it public and clash with the API's in the tests.
internal partial class Program;
