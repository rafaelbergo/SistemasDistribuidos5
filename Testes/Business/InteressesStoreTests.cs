using Path = System.IO.Path;
using Foundation.Models;
using MS.Promocoes.Services;

namespace Testes.Business;

public class InteressesStoreTests : IDisposable
{
    private readonly string _storeFile;

    public InteressesStoreTests()
    {
        _storeFile = Path.Combine(Path.GetTempPath(), $"interesses_{Guid.NewGuid():N}.json");
    }

    public void Dispose()
    {
        if (File.Exists(_storeFile))
            File.Delete(_storeFile);
    }

    [Fact]
    public void Aplicar_RegistraInteresseEListaPorCategoria()
    {
        var store = new InteressesStore(_storeFile);
        var interesse = new InteressePromocao
        {
            Email = "cliente1@utfpr.edu.br",
            Categorias = ["A", "B"],
            Cancelado = false
        };

        bool aplicado = store.Aplicar(interesse, "msg-1");

        Assert.True(aplicado);
        Assert.Contains("cliente1@utfpr.edu.br", store.ListarDestinatarios("A"));
        Assert.Contains("cliente1@utfpr.edu.br", store.ListarDestinatarios("B"));
        Assert.DoesNotContain("cliente1@utfpr.edu.br", store.ListarDestinatarios("C"));
    }

    [Fact]
    public void Aplicar_GaranteIdempotenciaParaMesmaMessageId()
    {
        var store = new InteressesStore(_storeFile);
        var interesse = new InteressePromocao
        {
            Email = "cliente1@utfpr.edu.br",
            Categorias = ["A"],
            Cancelado = false
        };

        bool primeiraVez = store.Aplicar(interesse, "msg-unique");
        bool segundaVez = store.Aplicar(interesse, "msg-unique");

        Assert.True(primeiraVez);
        Assert.False(segundaVez);
    }

    [Fact]
    public void Aplicar_CancelamentoRemoveInteresseDoConsumidor()
    {
        var store = new InteressesStore(_storeFile);

        store.Aplicar(new InteressePromocao
        {
            Email = "cliente@utfpr.edu.br",
            Categorias = ["A"],
            Cancelado = false
        }, "msg-1");

        Assert.Contains("cliente@utfpr.edu.br", store.ListarDestinatarios("A"));

        // Cancela
        store.Aplicar(new InteressePromocao
        {
            Email = "cliente@utfpr.edu.br",
            Categorias = [],
            Cancelado = true
        }, "msg-2");

        Assert.DoesNotContain("cliente@utfpr.edu.br", store.ListarDestinatarios("A"));
    }
}
