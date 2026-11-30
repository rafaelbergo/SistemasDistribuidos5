using Path = System.IO.Path;
using MS.Estoque.Services;

namespace Testes.Business;

public class EstoqueManagerTests : IDisposable
{
    private readonly string _iniFile;

    public EstoqueManagerTests()
    {
        _iniFile = Path.Combine(Path.GetTempPath(), $"Estoque_Mgr_Test_{Guid.NewGuid():N}.ini");
        File.WriteAllLines(_iniFile, [
            "[Estoque]",
            "1=10;1500.00",
            "2=5;200.00"
        ]);
    }

    public void Dispose()
    {
        if (File.Exists(_iniFile))
            File.Delete(_iniFile);
    }

    [Fact]
    public void LoadInventory_CarregaItensCorretamente()
    {
        var manager = new EstoqueManager(_iniFile);

        Assert.Equal(2, manager.Inventory.Count);
        Assert.Equal(10, manager.Inventory["1"].Quantidade);
        Assert.Equal(1500.00m, manager.Inventory["1"].Preco);
        Assert.Equal(5, manager.Inventory["2"].Quantidade);
        Assert.Equal(200.00m, manager.Inventory["2"].Preco);
    }

    [Fact]
    public void SaveInventory_AtualizaArquivoIniComNovosValores()
    {
        var manager = new EstoqueManager(_iniFile);
        manager.Inventory["1"].Quantidade = 7;
        manager.SaveInventory();

        var lines = File.ReadAllLines(_iniFile);
        Assert.Contains(lines, l => l == "1=7;1500.00");
    }

    [Fact]
    public void LoadInventory_LancaExcecaoParaLinhaInvalida()
    {
        var badIni = Path.Combine(Path.GetTempPath(), $"Estoque_Bad_{Guid.NewGuid():N}.ini");
        File.WriteAllLines(badIni, ["[Estoque]", "1=invalido;100"]);

        try
        {
            Assert.Throws<InvalidDataException>(() =>
            {
                var mgr = new EstoqueManager(badIni);
            });
        }
        finally
        {
            if (File.Exists(badIni)) File.Delete(badIni);
        }
    }
}
