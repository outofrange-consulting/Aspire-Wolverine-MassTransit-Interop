var builder = DistributedApplication.CreateBuilder(args);

var messaging = builder.AddAzureServiceBus("messaging")
    .RunAsEmulator(emulator =>
    {
        emulator.WithLifetime(ContainerLifetime.Persistent);
        // Fixed ports: AMQP on 5672, HTTP management on 5300
        emulator.WithHostPort(5672);
        emulator.WithEndpoint("emulatorhealth", e => e.Port = 5300);
    });

var postgres = builder.AddPostgres("postgres")
    .AddDatabase("wolverine-outbox");

// Management connection string (HTTP port) for topology auto-provisioning
var managementConnectionString =
    "Endpoint=sb://localhost:5300;SharedAccessKeyName=RootManageSharedAccessKey;SharedAccessKey=SAS_KEY_VALUE;UseDevelopmentEmulator=true;";

var wolverineHost = builder.AddProject<Projects.PocWolverine_WolverineHost>("wolverine-host")
    .WithReference(messaging)
    .WithReference(postgres)
    .WithEnvironment("ASB_MANAGEMENT_CONNECTION_STRING", managementConnectionString)
    .WaitFor(messaging)
    .WaitFor(postgres);

var masstransitHost = builder.AddProject<Projects.PocWolverine_MassTransitHost>("masstransit-host")
    .WithReference(messaging)
    .WithEnvironment("ASB_MANAGEMENT_CONNECTION_STRING", managementConnectionString)
    .WaitFor(messaging);

builder.AddProject<Projects.PocWolverine_Dashboard>("dashboard")
    .WithReference(wolverineHost)
    .WithReference(masstransitHost)
    .WaitFor(wolverineHost)
    .WaitFor(masstransitHost)
    .WithExternalHttpEndpoints();

builder.Build().Run();
