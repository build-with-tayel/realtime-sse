using Microsoft.Extensions.Logging.Abstractions;
using OrderTracker.Models.Orders;
using OrderTracker.Services.Orders;

namespace OrderTracker.Api.Tests;

public sealed class OrderEventBroadcasterTests
{
    [Fact]
    public async Task SubscribeAsync_CancellationRemovesOnlyCancelledSubscriber()
    {
        var broadcaster = new OrderEventBroadcaster(NullLogger<OrderEventBroadcaster>.Instance);
        var store = new InMemoryOrderStore(broadcaster);
        Order order = store.Create();
        using var cancellation = new CancellationTokenSource();
        using var deadline = new CancellationTokenSource(TimeSpan.FromSeconds(5));
        await using IAsyncEnumerator<Order> cancelled =
            broadcaster.SubscribeAsync(order.Id, cancellation.Token).GetAsyncEnumerator();
        await using IAsyncEnumerator<Order> remaining =
            broadcaster.SubscribeAsync(order.Id, deadline.Token).GetAsyncEnumerator();

        Assert.True(await cancelled.MoveNextAsync());
        Assert.True(await remaining.MoveNextAsync());
        Assert.Equal(2, broadcaster.GetSubscriberCount(order.Id));
        Task<bool> pending = cancelled.MoveNextAsync().AsTask();
        await cancellation.CancelAsync();

        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => pending.WaitAsync(deadline.Token));
        Assert.Equal(1, broadcaster.GetSubscriberCount(order.Id));

        Assert.True(store.TryAdvance(order.Id, out Order? updated));
        Assert.True(await remaining.MoveNextAsync());
        Assert.Equal(updated, remaining.Current);
        Assert.Equal(OrderStatus.Preparing, remaining.Current.Status);
        await remaining.DisposeAsync();
        Assert.Equal(0, broadcaster.GetSubscriberCount(order.Id));
    }
}
