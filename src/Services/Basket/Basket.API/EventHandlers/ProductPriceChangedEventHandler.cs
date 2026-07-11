using BuildingBlocks.Messaging.Events;
using MassTransit;

namespace Basket.API.EventHandlers;
public class ProductPriceChangedEventHandler
    (IDocumentSession session, IBasketRepository repository, ILogger<ProductPriceChangedEventHandler> logger)
    : IConsumer<ProductPriceChangedEvent>
{
    public async Task Consume(ConsumeContext<ProductPriceChangedEvent> context)
    {
        logger.LogInformation("Integration Event handled: {IntegrationEvent}", context.Message.GetType().Name);

        var message = context.Message;

        var baskets = await session.Query<ShoppingCart>()
            .Where(basket => basket.Items.Any(item => item.ProductId == message.ProductId))
            .ToListAsync(context.CancellationToken);

        foreach (var basket in baskets)
        {
            foreach (var item in basket.Items.Where(item => item.ProductId == message.ProductId))
            {
                item.Price = message.NewPrice;
            }

            // StoreBasket goes through the cached repository decorator, so Redis is refreshed too
            await repository.StoreBasket(basket, context.CancellationToken);
        }

        logger.LogInformation("Updated price of product {ProductId} to {NewPrice} in {BasketCount} basket(s)",
            message.ProductId, message.NewPrice, baskets.Count);
    }
}
