using Azure.Messaging.ServiceBus;
using Azure.Messaging.ServiceBus.Administration;
using MassTransit;
using MediatR;
using PocWolverine.Contracts;
using PocWolverine.MassTransitHost.Consumers;
using PocWolverine.MassTransitHost.Middleware;

var builder = WebApplication.CreateBuilder(args);

builder.AddServiceDefaults();
builder.Services.AddControllers();

var asbConnectionString = builder.Configuration.GetConnectionString("messaging")!;
var managementConnectionString = builder.Configuration["ASB_MANAGEMENT_CONNECTION_STRING"]!;

builder.Services.AddMediatR(cfg =>
    cfg.RegisterServicesFromAssembly(typeof(Program).Assembly));

// Register ASB clients in DI for proper lifetime management and testability.
// Separate clients: AMQP for messaging, HTTP for topology management.
builder.Services.AddSingleton(new ServiceBusClient(asbConnectionString));
builder.Services.AddSingleton(new ServiceBusAdministrationClient(managementConnectionString));

builder.Services.AddMassTransit(x =>
{
    x.AddConsumer<OrderPlacedConsumer>();
    x.AddConsumer<ProcessOrderConsumer>();

    x.UsingAzureServiceBus((context, cfg) =>
    {
        var sbClient = context.GetRequiredService<ServiceBusClient>();
        var sbAdminClient = context.GetRequiredService<ServiceBusAdministrationClient>();

        cfg.Host(new Uri("sb://localhost"), sbClient, sbAdminClient);

        // Propagate trace context to Wolverine consumers via parent-id header
        cfg.UseSendFilter(typeof(WolverineTracePropagationSendFilter<>), context);
        cfg.UsePublishFilter(typeof(WolverineTracePropagationPublishFilter<>), context);

        cfg.Publish<OrderPlaced>(t => t.DefaultMessageTimeToLive = EmulatorDefaults.MessageTimeToLive);
        cfg.Publish<OrderShipped>(t => t.DefaultMessageTimeToLive = EmulatorDefaults.MessageTimeToLive);

        // UC1: consume OrderPlaced event from topic via subscription
        cfg.SubscriptionEndpoint<OrderPlaced>(SubscriptionNames.MasstransitOrderPlaced, e =>
        {
            e.DefaultMessageTimeToLive = EmulatorDefaults.MessageTimeToLive;
            e.ConfigureConsumer<OrderPlacedConsumer>(context);
        });

        // UC2: consume ProcessOrder command from queue (no topic subscription)
        cfg.ReceiveEndpoint(QueueNames.ProcessOrder, e =>
        {
            e.DefaultMessageTimeToLive = EmulatorDefaults.MessageTimeToLive;
            e.ConfigureConsumeTopology = false;
            e.ConfigureConsumer<ProcessOrderConsumer>(context);
        });
    });
});

var app = builder.Build();

app.MapDefaultEndpoints();
app.MapControllers();

app.Run();
