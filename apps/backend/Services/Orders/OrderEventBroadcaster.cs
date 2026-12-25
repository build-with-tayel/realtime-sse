using System.Runtime.CompilerServices;
using System.Threading.Channels;
using OrderTracker.Models.Orders;

namespace OrderTracker.Services.Orders;

public sealed class OrderEventBroadcaster(ILogger<OrderEventBroadcaster> logger)
{
    private readonly object _gate = new();
    private readonly Dictionary<string, Order> _latest = new();
    private readonly Dictionary<string, HashSet<Channel<Order>>> _subscribers = new();

    internal int GetSubscriberCount(string orderId)
    {
        lock (_gate)
        {
            return _subscribers.TryGetValue(orderId, out HashSet<Channel<Order>>? subscribers)
                ? subscribers.Count
                : 0;
        }
    }

    public void Publish(Order order)
    {
        lock (_gate)
        {
            _latest[order.Id] = order;

            if (!_subscribers.TryGetValue(order.Id, out HashSet<Channel<Order>>? subscribers))
            {
                return;
            }

            foreach (Channel<Order> subscriber in subscribers)
            {
                subscriber.Writer.TryWrite(order);

                if (order.Status is OrderStatus.Delivered)
                {
                    subscriber.Writer.TryComplete();
                }
            }

            if (order.Status is OrderStatus.Delivered)
            {
                _subscribers.Remove(order.Id);
                logger.LogInformation("Order {OrderId} delivered. Active subscribers: 0.", order.Id);
            }
        }
    }

    public async IAsyncEnumerable<Order> SubscribeAsync(
        string orderId,
        [EnumeratorCancellation] CancellationToken cancellationToken = default)
    {
        // Each order has only four lifecycle snapshots, so a subscriber's queue is naturally bounded.
        var channel = Channel.CreateUnbounded<Order>(new UnboundedChannelOptions
        {
            SingleReader = true,
            SingleWriter = false,
            AllowSynchronousContinuations = false
        });

        lock (_gate)
        {
            // Seed and register atomically so no advance can be lost between these operations.
            Order latest = _latest[orderId];
            channel.Writer.TryWrite(latest);

            if (latest.Status is OrderStatus.Delivered)
            {
                channel.Writer.TryComplete();
            }
            else
            {
                if (!_subscribers.TryGetValue(orderId, out HashSet<Channel<Order>>? subscribers))
                {
                    subscribers = new HashSet<Channel<Order>>();
                    _subscribers.Add(orderId, subscribers);
                }

                subscribers.Add(channel);
                logger.LogInformation("Subscriber connected to {OrderId}. Active subscribers: {Count}.", orderId, subscribers.Count);
            }
        }

        try
        {
            await foreach (Order order in channel.Reader.ReadAllAsync(cancellationToken))
            {
                yield return order;
            }
        }
        finally
        {
            lock (_gate)
            {
                if (_subscribers.TryGetValue(orderId, out HashSet<Channel<Order>>? subscribers))
                {
                    if (subscribers.Remove(channel))
                    {
                        logger.LogInformation("Subscriber disconnected from {OrderId}. Active subscribers: {Count}.", orderId, subscribers.Count);
                    }
                    if (subscribers.Count == 0)
                    {
                        _subscribers.Remove(orderId);
                    }
                }

                channel.Writer.TryComplete();
            }
        }
    }
}
