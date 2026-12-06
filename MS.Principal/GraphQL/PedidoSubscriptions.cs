using Foundation.Models;
using HotChocolate.Execution;
using HotChocolate.Subscriptions;
using MS.Principal.Services;

namespace MS.Principal.GraphQL;

// Topic names are prefixed so a client id can never collide with another stream.
public static class SubscriptionTopics
{
    public static string Pedido(string clienteId) => $"pedido:{clienteId.Trim().ToLowerInvariant()}";
    public static string Promocao(string email) => $"promocao:{email.Trim().ToLowerInvariant()}";
}

public class PedidoSubscriptions
{
    [Subscribe(With = nameof(SubscribePedidoStatusAlterado))]
    public PedidoStatusEvento PedidoStatusAlterado(string clienteId, [EventMessage] PedidoStatusEvento evento)
    {
        return evento;
    }

    public ValueTask<ISourceStream<PedidoStatusEvento>> SubscribePedidoStatusAlterado(
        string clienteId, [Service] ITopicEventReceiver receiver)
        => receiver.SubscribeAsync<PedidoStatusEvento>(SubscriptionTopics.Pedido(clienteId));

    // Delivers only promotions in the categories this e-mail registered interest in
    // (MS.Promocoes resolves the recipients from its interest store).
    [Subscribe(With = nameof(SubscribePromocaoNova))]
    public Promocao PromocaoNova(string email, [EventMessage] Promocao promocao)
    {
        return promocao;
    }

    public ValueTask<ISourceStream<Promocao>> SubscribePromocaoNova(
        string email, [Service] ITopicEventReceiver receiver)
        => receiver.SubscribeAsync<Promocao>(SubscriptionTopics.Promocao(email));
}

// The recipient list is internal routing data and must not reach other consumers.
public class PromocaoType : ObjectType<Promocao>
{
    protected override void Configure(IObjectTypeDescriptor<Promocao> descriptor)
    {
        descriptor.Field(p => p.Destinatarios).Ignore();
    }
}
