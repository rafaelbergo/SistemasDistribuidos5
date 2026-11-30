using Foundation.Services;

namespace Testes.Helpers;

public class TestRabbitMqPublisher : RabbitMqPublisher
{
    public List<(object Conteudo, string RoutingKey, string Exchange)> PublishedEvents { get; } = [];

    public TestRabbitMqPublisher() : base(null!, null!, null!)
    {
    }

    public override Task PublishEventAsync<T>(T conteudo, string routingKey, string exchange = "eCommerce")
    {
        PublishedEvents.Add((conteudo!, routingKey, exchange));
        return Task.CompletedTask;
    }
}
