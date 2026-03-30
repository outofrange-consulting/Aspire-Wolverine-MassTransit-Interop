using MassTransit;

namespace PocWolverine.Contracts;

// Events — published to topics (name = topic name)
[EntityName(TopicNames.OrderPlaced)]
public record OrderPlaced(Guid OrderId, string ProductCode, int Quantity);

[EntityName(TopicNames.OrderShipped)]
public record OrderShipped(Guid OrderId, string TrackingNumber);

// Commands — sent directly to queues
public record ProcessOrder(Guid OrderId, string Instructions);

public record CancelOrder(Guid OrderId, string Reason);

public static class TopicNames
{
    public const string OrderPlaced = "order-placed";
    public const string OrderShipped = "order-shipped";
}

public static class QueueNames
{
    public const string ProcessOrder = "process-order";
    public const string CancelOrder = "cancel-order";
}

public static class SubscriptionNames
{
    public const string WolverineOrderShipped = "wolverine-order-shipped";
    public const string MasstransitOrderPlaced = "masstransit-order-placed";
}

public static class EmulatorDefaults
{
    /// <summary>
    /// ASB emulator caps DefaultMessageTimeToLive to 1 hour max.
    /// </summary>
    public static readonly TimeSpan MessageTimeToLive = TimeSpan.FromHours(1);
}
