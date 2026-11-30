using Path = System.IO.Path;
using HotChocolate.Execution;
using Microsoft.Extensions.DependencyInjection;
using MS.Estoque.GraphQL;
using MS.Estoque.Services;

namespace Testes.GraphQL;

public class EstoqueGraphQLTests : IDisposable
{
    private readonly string _tempIniPath;

    public EstoqueGraphQLTests()
    {
        _tempIniPath = Path.Combine(Path.GetTempPath(), $"Estoque_Test_{Guid.NewGuid():N}.ini");
        File.WriteAllLines(_tempIniPath, [
            "[Estoque]",
            "1=10;1500.00",
            "2=0;200.00",
            "3=5;49.90"
        ]);
    }

    public void Dispose()
    {
        if (File.Exists(_tempIniPath))
            File.Delete(_tempIniPath);
    }

    [Fact]
    public void GetProdutosDisponiveis_RetornaApenasProdutosComEstoquePositivo()
    {
        var estoqueManager = new EstoqueManager(_tempIniPath);
        var query = new ProdutosQuery();

        var produtos = query.GetProdutosDisponiveis(estoqueManager);

        Assert.Equal(2, produtos.Count);
        Assert.Contains(produtos, p => p.Id == "1" && p.QuantidadeDisponivel == 10 && p.Preco == 1500.00m);
        Assert.Contains(produtos, p => p.Id == "3" && p.QuantidadeDisponivel == 5 && p.Preco == 49.90m);
        Assert.DoesNotContain(produtos, p => p.Id == "2");
    }

    [Fact]
    public void GetProduto_RetornaProdutoQuandoExisteOuNullQuandoNaoExiste()
    {
        var estoqueManager = new EstoqueManager(_tempIniPath);
        var query = new ProdutosQuery();

        var prodExistente = query.GetProduto("1", estoqueManager);
        var prodInexistente = query.GetProduto("999", estoqueManager);

        Assert.NotNull(prodExistente);
        Assert.Equal("1", prodExistente.Id);
        Assert.Equal(1500.00m, prodExistente.Preco);

        Assert.Null(prodInexistente);
    }

    [Fact]
    public async Task SchemaGraphQL_ExecutaQueryProdutosDisponiveisComSucesso()
    {
        var estoqueManager = new EstoqueManager(_tempIniPath);
        var services = new ServiceCollection();
        services.AddSingleton(estoqueManager);
        services.AddGraphQL().AddQueryType<ProdutosQuery>();

        var sp = services.BuildServiceProvider();
        var executor = await sp.GetRequestExecutorAsync();

        var result = await executor.ExecuteAsync(@"
            query {
                produtosDisponiveis {
                    id
                    descricao
                    quantidadeDisponivel
                    preco
                }
            }
        ");

        using var doc = System.Text.Json.JsonDocument.Parse(result.ToJson());
        var produtos = doc.RootElement.GetProperty("data").GetProperty("produtosDisponiveis");
        var ids = produtos.EnumerateArray().Select(e => e.GetProperty("id").GetString()).ToList();

        Assert.Contains("1", ids);
        Assert.Contains("3", ids);
        Assert.DoesNotContain("2", ids);
    }
}
