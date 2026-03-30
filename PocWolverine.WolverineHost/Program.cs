using PocWolverine.Contracts;
using Wolverine;
using Wolverine.AzureServiceBus;
using Wolverine.Http;
using Wolverine.Postgresql;

var builder = WebApplication.CreateBuilder(args);

builder.AddServiceDefaults();

var asbConnectionString = builder.Configuration.GetConnectionString("messaging")!;
var pgConnectionString = builder.Configuration.GetConnectionString("wolverine-outbox")!;
var managementConnectionString = builder.Configuration["ASB_MANAGEMENT_CONNECTION_STRING"]!;

builder.Host.UseWolverine(opts =>
{
    opts.PersistMessagesWithPostgresql(pgConnectionString, "wolverine");

    opts.UseAzureServiceBus(asbConnectionString)
        .AutoProvision();

    var transport = opts.Transports.GetOrCreate<AzureServiceBusTransport>();
    transport.ManagementConnectionString = managementConnectionString;

    // UC1: publish OrderPlaced event to topic
    opts.PublishMessage<OrderPlaced>()
        .ToAzureServiceBusTopic(TopicNames.OrderPlaced)
        .UseMassTransitInterop();

    // UC2: send ProcessOrder command to queue
    opts.PublishMessage<ProcessOrder>()
        .ToAzureServiceBusQueue(QueueNames.ProcessOrder)
        .UseMassTransitInterop();

    // UC3: subscribe to OrderShipped event from topic
    opts.ListenToAzureServiceBusSubscription(SubscriptionNames.WolverineOrderShipped)
        .FromTopic(TopicNames.OrderShipped)
        .DefaultIncomingMessage<OrderShipped>()
        .UseMassTransitInterop();

    // UC4: listen to CancelOrder command on queue
    opts.ListenToAzureServiceBusQueue(QueueNames.CancelOrder)
        .DefaultIncomingMessage<CancelOrder>()
        .UseMassTransitInterop(_ => { });
});

builder.Services.AddWolverineHttp();

var app = builder.Build();

app.MapDefaultEndpoints();
app.MapWolverineEndpoints();

app.Run();
