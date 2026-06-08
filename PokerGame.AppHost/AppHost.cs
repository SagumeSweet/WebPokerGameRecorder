var builder = DistributedApplication.CreateBuilder(args);

var postgresPassword = builder.AddParameter("postgres-password", secret: true);

var keycloak = builder.AddKeycloak("keycloak", port: 13001)
    .WithDataVolume("pokergame-keycloak-data");

var postgres = builder.AddPostgres("postgres", password: postgresPassword, port: 5432)
    .WithDataVolume("pokergame-postgres-data")
    .WithPgAdmin();

var identityDb = postgres.AddDatabase("identityDb");

var identityService = builder.AddProject<Projects.IdentityService>("identityservice")
    .WithReference(keycloak)
    .WithReference(identityDb)
    .WaitFor(keycloak)
    .WaitFor(identityDb);

builder.AddProject<Projects.Gateway>("gateway");

await builder.Build().RunAsync();
