var builder = DistributedApplication.CreateBuilder(args);

var sqlDatabse = builder.AddSqlServer("moneytracker-sqlserver")
                     .WithDataVolume("moneyTrackerSqlDataVolume")
                     .AddDatabase("moneytacker-db");

var migrationService = builder.AddDotnetProject("moneytracker-data-migrationservice", "../MoneyTracker.Data.MigrationService/MoneyTracker.Data.MigrationService.csproj")
                            .WithReference(sqlDatabse)
                            .WaitFor(sqlDatabse);

var api = builder.AddDotnetProject("moneytracker-api", "../MoneyTracker.Api/MoneyTracker.Api.csproj")
                 .WithReference(sqlDatabse)
                 .WithHttpHealthCheck("/health")
                 .WaitFor(migrationService);

var reconciliationWorker = builder.AddDotnetProject("moneytracker-reconciliation-worker", "../MoneyTracker.ReconciliationWorker/MoneyTracker.ReconciliationWorker.csproj")
       .WithReference(sqlDatabse)
       .WaitFor(migrationService);

var frontend = builder.AddExecutable("moneytracker-frontend", "node", "../MoneyTracker.Frontend", "./start.mjs")
                      .WithReference(api)
                      .WithEnvironment("MONEYTRACKER_API_URL", api.GetEndpoint("https"))
                      // Fixed public port: the browser keys localStorage (language, theme, login)
                      // by origin, so a random port per run would reset the user's preferences.
                      .WithHttpEndpoint(port: 58100, env: "PORT")
                      .WithExternalHttpEndpoints()
                      .WaitFor(api);

builder.Build().Run();
