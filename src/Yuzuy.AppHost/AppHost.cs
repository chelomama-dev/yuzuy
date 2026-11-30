var builder = DistributedApplication.CreateBuilder(args);

var sql = builder.AddSqlServer("sql")
    .WithDataVolume("yuzuy-sql-data")
    .AddDatabase("yuzuydb");

builder.AddProject<Projects.Yuzuy_Api>("yuzuy-api")
    .WithReference(sql)
    .WaitFor(sql);

builder.AddProject<Projects.Yuzuy_Worker>("yuzuy-worker")
    .WithReference(sql)
    .WaitFor(sql);

builder.Build().Run();
