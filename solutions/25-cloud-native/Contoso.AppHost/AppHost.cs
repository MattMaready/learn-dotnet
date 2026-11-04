// The whole system, described in C#. Aspire starts the PostgreSQL container, injects the
// connection string and service URLs as configuration, starts both services, and opens the dashboard.
var builder = DistributedApplication.CreateBuilder(args);

var postgres = builder.AddPostgres("postgres")
    .WithDataVolume()          // keep data between runs
    .WithPgAdmin();            // a database UI, linked from the dashboard

var orderingDb = postgres.AddDatabase("ordering");

var inventory = builder.AddProject<Projects.L19_FlakyInventory>("inventory-api");

builder.AddProject<Projects.Contoso_Ordering_Host>("ordering-api")
    .WithReference(orderingDb)            // -> ConnectionStrings__ordering
    .WaitFor(orderingDb)
    .WithReference(inventory)             // -> service discovery: http://inventory-api
    .WithEnvironment("Database__Provider", "Postgres")
    .WithExternalHttpEndpoints();

builder.Build().Run();
