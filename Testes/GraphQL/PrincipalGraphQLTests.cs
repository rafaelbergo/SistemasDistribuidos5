using Foundation.Models;
using HotChocolate;
using MS.Principal.GraphQL;
using MS.Principal.Services;
using System.Text.Json;
using Testes.Helpers;

namespace Testes.GraphQL;

public class PrincipalGraphQLTests
{
    private static EstoqueGraphQLClient CreateClientWithProducts(List<ProdutoCatalogoDto> produtos)
    {
        var responseJson = JsonSerializer.Serialize(new
        {
            data = new
            {
                produtosDisponiveis = produtos,
                produto = produtos.FirstOrDefault()
            }
        });

        var httpClient = MockHttpMessageHandler.CreateClientWithJsonResponse(responseJson);
        return new EstoqueGraphQLClient(httpClient);
    }

    [Fact]
    public async Task ProdutosQuery_RetornaCatalogoDoEstoque()
    {
        var estoqueClient = CreateClientWithProducts([
            new() { Id = "1", Descricao = "Smartphone", QuantidadeDisponivel = 5, Preco = 1200m }
        ]);

        var query = new ProdutosQuery();
        var produtos = await query.GetProdutosDisponiveis(estoqueClient, CancellationToken.None);

        Assert.Single(produtos);
        Assert.Equal("1", produtos[0].Id);
        Assert.Equal("Smartphone", produtos[0].Descricao);
        Assert.Equal(1200m, produtos[0].Preco);
    }

    [Fact]
    public async Task CriarPedido_LancaExcecaoQuandoNaoHaItens()
    {
        var mutation = new PedidosMutation();
        var publisher = new TestRabbitMqPublisher();
        var client = CreateClientWithProducts([]);

        var request = new PedidoRequest { ClienteId = "cliente@utfpr.edu.br", Itens = [] };

        var ex = await Assert.ThrowsAsync<GraphQLException>(() =>
            mutation.CriarPedido(request, client, publisher, CancellationToken.None));

        Assert.Contains(ex.Errors, e => e.Code == "PEDIDO_SEM_ITENS");
    }

    [Fact]
    public async Task CriarPedido_LancaExcecaoQuandoClienteNaoInformado()
    {
        var mutation = new PedidosMutation();
        var publisher = new TestRabbitMqPublisher();
        var client = CreateClientWithProducts([]);

        var request = new PedidoRequest
        {
            ClienteId = "   ",
            Itens = [new ItemRequest { Id = "1", Quantidade = 1 }]
        };

        var ex = await Assert.ThrowsAsync<GraphQLException>(() =>
            mutation.CriarPedido(request, client, publisher, CancellationToken.None));

        Assert.Contains(ex.Errors, e => e.Code == "CLIENTE_INVALIDO");
    }

    [Fact]
    public async Task CriarPedido_LancaExcecaoQuandoItemComQuantidadeInvalida()
    {
        var mutation = new PedidosMutation();
        var publisher = new TestRabbitMqPublisher();
        var client = CreateClientWithProducts([]);

        var request = new PedidoRequest
        {
            ClienteId = "cliente@utfpr.edu.br",
            Itens = [new ItemRequest { Id = "1", Quantidade = 0 }]
        };

        var ex = await Assert.ThrowsAsync<GraphQLException>(() =>
            mutation.CriarPedido(request, client, publisher, CancellationToken.None));

        Assert.Contains(ex.Errors, e => e.Code == "ITEM_INVALIDO");
    }

    [Fact]
    public async Task CriarPedido_LancaExcecaoQuandoProdutoNaoExisteNoEstoque()
    {
        var responseJson = JsonSerializer.Serialize(new
        {
            data = new { produto = (ProdutoCatalogoDto?)null }
        });
        var client = new EstoqueGraphQLClient(MockHttpMessageHandler.CreateClientWithJsonResponse(responseJson));
        var mutation = new PedidosMutation();
        var publisher = new TestRabbitMqPublisher();

        var request = new PedidoRequest
        {
            ClienteId = "cliente@utfpr.edu.br",
            Itens = [new ItemRequest { Id = "999", Quantidade = 2 }]
        };

        var ex = await Assert.ThrowsAsync<GraphQLException>(() =>
            mutation.CriarPedido(request, client, publisher, CancellationToken.None));

        Assert.Contains(ex.Errors, e => e.Code == "PRODUTO_NAO_ENCONTRADO");
    }

    [Fact]
    public async Task CriarPedido_ComSucesso_CalculaTotalEPublicaNoRabbitMQ()
    {
        var responseJson = JsonSerializer.Serialize(new
        {
            data = new
            {
                produto = new ProdutoCatalogoDto { Id = "1", Descricao = "Notebook", Preco = 3000m, QuantidadeDisponivel = 10 }
            }
        });
        var client = new EstoqueGraphQLClient(MockHttpMessageHandler.CreateClientWithJsonResponse(responseJson));
        var mutation = new PedidosMutation();
        var publisher = new TestRabbitMqPublisher();

        var request = new PedidoRequest
        {
            ClienteId = "cliente@utfpr.edu.br",
            Itens = [new ItemRequest { Id = "1", Quantidade = 2 }]
        };

        var response = await mutation.CriarPedido(request, client, publisher, CancellationToken.None);

        Assert.NotNull(response.PedidoId);
        Assert.Equal(6000m, response.TotalValue);
        Assert.Single(publisher.PublishedEvents);

        var (conteudo, routingKey, _) = publisher.PublishedEvents[0];
        Assert.Equal("pedido.criado", routingKey);
        var pedido = Assert.IsType<PedidoCriado>(conteudo);
        Assert.Equal(response.PedidoId, pedido.Id);
        Assert.Equal(6000m, pedido.ValorTotal);
        Assert.Equal("cliente@utfpr.edu.br", pedido.ClienteId);
    }

    [Fact]
    public async Task RegistrarInteresse_ValidaEmailECategoriasENormaliza()
    {
        var mutation = new PedidosMutation();
        var publisher = new TestRabbitMqPublisher();

        // Email inválido
        var exInvalido = await Assert.ThrowsAsync<GraphQLException>(() =>
            mutation.RegistrarInteresse(new InteressePromocaoRequest { Email = "invalido", Categorias = ["A"] }, publisher));
        Assert.Contains(exInvalido.Errors, e => e.Code == "INTERESSE_INVALIDO");

        // Categoria inexistente
        var exCat = await Assert.ThrowsAsync<GraphQLException>(() =>
            mutation.RegistrarInteresse(new InteressePromocaoRequest { Email = "teste@utfpr.edu.br", Categorias = ["Z"] }, publisher));
        Assert.Contains(exCat.Errors, e => e.Code == "INTERESSE_INVALIDO");

        // Válido: categorias com espaços e duplicadas
        var sucesso = await mutation.RegistrarInteresse(
            new InteressePromocaoRequest { Email = "  Teste@UTFPR.edu.br  ", Categorias = ["b", "A", "b"] }, publisher);

        Assert.Equal("teste@utfpr.edu.br", sucesso.Email);
        Assert.Equal(["A", "B"], sucesso.Categorias);
        Assert.Single(publisher.PublishedEvents);

        var (conteudo, routingKey, _) = publisher.PublishedEvents[0];
        Assert.Equal("interesse.promocao", routingKey);
        var interesse = Assert.IsType<InteressePromocao>(conteudo);
        Assert.False(interesse.Cancelado);
    }

    [Fact]
    public async Task CancelarInteresse_PublicaEventoDeCancelamento()
    {
        var mutation = new PedidosMutation();
        var publisher = new TestRabbitMqPublisher();

        var resposta = await mutation.CancelarInteresse("cliente@utfpr.edu.br", publisher);

        Assert.Equal("cliente@utfpr.edu.br", resposta.Email);
        Assert.Single(publisher.PublishedEvents);

        var (conteudo, routingKey, _) = publisher.PublishedEvents[0];
        Assert.Equal("interesse.cancelado", routingKey);
        var interesse = Assert.IsType<InteressePromocao>(conteudo);
        Assert.True(interesse.Cancelado);
    }
}
