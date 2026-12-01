var builder = DistributedApplication.CreateBuilder(args);

// Fixed port (14332) so local stacks can run side by side without port conflicts.
var sql = builder.AddSqlServer("sql", port: 14332)
    .WithLifetime(ContainerLifetime.Persistent)
    .WithDataVolume("yuzuy-sql-data")
    .AddDatabase("yuzuydb");

// The API keeps its own port (launchSettings: 5080), reachable from Android emulator (10.0.2.2:5080)
// or a physical device via `adb reverse tcp:5080 tcp:5080`.
builder.AddProject<Projects.Yuzuy_Api>("yuzuy-api")
    .WithReference(sql)
    .WaitFor(sql);

builder.AddProject<Projects.Yuzuy_Worker>("yuzuy-worker")
    .WithReference(sql)
    .WaitFor(sql);

builder.Build().Run();
