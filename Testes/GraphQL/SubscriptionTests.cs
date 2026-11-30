using Foundation.Models;
using HotChocolate.Execution;
using HotChocolate.Subscriptions;
using Microsoft.Extensions.DependencyInjection;
using MS.Principal.GraphQL;
using MS.Principal.Services;
using System.Text.Json;

namespace Testes.GraphQL;

public class SubscriptionTests
{
    private static async Task<(IServiceProvider Sp, IRequestExecutor Executor, ITopicEventSender Sender)> CreateGraphQLSubscriptionEnvironment()
    {
        var services = new ServiceCollection();
        services.AddGraphQL()
            .AddQueryType<DummyQuery>()
            .AddSubscriptionType<PedidoSubscriptions>()
            .AddInMemorySubscriptions();

        var sp = services.BuildServiceProvider();
        var executor = await sp.GetRequestExecutorAsync();
        var sender = sp.GetRequiredService<ITopicEventSender>();

        return (sp, executor, sender);
    }

    [Fact]
    public async Task PedidoSubscription_EntregaEventosApenasParaClienteInscrito()
    {
        var (_, executor, sender) = await CreateGraphQLSubscriptionEnvironment();

        string clienteAlvo = "maria@utfpr.edu.br";
        string outroCliente = "joao@utfpr.edu.br";

        var result = await executor.ExecuteAsync($@"
            subscription {{
                pedidoStatusAlterado(clienteId: ""{clienteAlvo}"") {{
                    pedidoId
                    status
                    mensagem
                    checkoutUrl
                }}
            }}
        ");

        var stream = Assert.IsAssignableFrom<IResponseStream>(result);
        var eventosRecebidos = new List<string>();

        using var cts = new CancellationTokenSource(TimeSpan.FromSeconds(3));

        var consumeTask = Task.Run(async () =>
        {
            await foreach (var res in stream.ReadResultsAsync().WithCancellation(cts.Token))
            {
                using var doc = JsonDocument.Parse(res.ToJson());
                if (doc.RootElement.TryGetProperty("data", out var data) &&
                    data.TryGetProperty("pedidoStatusAlterado", out var pedido) &&
                    pedido.TryGetProperty("pedidoId", out var pedidoId))
                {
                    eventosRecebidos.Add(pedidoId.GetString() ?? "");
                }
                break;
            }
        }, cts.Token);

        await Task.Delay(200);

        // Dispara evento para outro cliente (não deve ser recebido)
        await sender.SendAsync(outroCliente, new PedidoStatusEvento("PED-OUTRO", "estoque_confirmado", "Ok", null, DateTime.UtcNow));

        // Dispara evento para o cliente inscrito (deve ser recebido)
        await sender.SendAsync(clienteAlvo, new PedidoStatusEvento("PED-123", "estoque_confirmado", "Reservado", null, DateTime.UtcNow));

        await consumeTask;

        Assert.Single(eventosRecebidos);
        Assert.Equal("PED-123", eventosRecebidos[0]);
    }

    [Fact]
    public async Task PromocaoSubscription_FiltraPorCategoriaInscrita()
    {
        var (_, executor, sender) = await CreateGraphQLSubscriptionEnvironment();

        // Cliente inscrito apenas na categoria A
        var result = await executor.ExecuteAsync(@"
            subscription {
                promocaoNova(categoria: ""A"") {
                    id
                    categoria
                    produto
                    descontoPercentual
                }
            }
        ");

        var stream = Assert.IsAssignableFrom<IResponseStream>(result);
        var promocoesRecebidas = new List<string>();

        using var cts = new CancellationTokenSource(TimeSpan.FromSeconds(3));

        var consumeTask = Task.Run(async () =>
        {
            await foreach (var res in stream.ReadResultsAsync().WithCancellation(cts.Token))
            {
                using var doc = JsonDocument.Parse(res.ToJson());
                if (doc.RootElement.TryGetProperty("data", out var data) &&
                    data.TryGetProperty("promocaoNova", out var promo) &&
                    promo.TryGetProperty("produto", out var produto))
                {
                    promocoesRecebidas.Add(produto.GetString() ?? "");
                }
                break;
            }
        }, cts.Token);

        await Task.Delay(200);

        // Publica promoção da Categoria B (não deve ser entregue à subscription de A)
        await sender.SendAsync("promocao.B", new Promocao
        {
            Id = "P-B",
            Categoria = "B",
            Produto = "Teclado Mecânico",
            DescontoPercentual = 15m
        });

        // Publica promoção da Categoria A (deve ser entregue)
        await sender.SendAsync("promocao.A", new Promocao
        {
            Id = "P-A",
            Categoria = "A",
            Produto = "Notebook Gamer",
            DescontoPercentual = 30m
        });

        await consumeTask;

        Assert.Single(promocoesRecebidas);
        Assert.Equal("Notebook Gamer", promocoesRecebidas[0]);
    }

    public class DummyQuery
    {
        public string Ping() => "Pong";
    }
}
