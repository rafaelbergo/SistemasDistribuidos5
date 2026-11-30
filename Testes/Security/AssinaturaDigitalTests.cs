using Path = System.IO.Path;
using Foundation;
using Foundation.Keys;

namespace Testes.Security;

public class AssinaturaDigitalTests : IDisposable
{
    private readonly string _tempDir;

    public AssinaturaDigitalTests()
    {
        _tempDir = Path.Combine(Path.GetTempPath(), $"Keys_Test_{Guid.NewGuid():N}");
        Directory.CreateDirectory(_tempDir);
    }

    public void Dispose()
    {
        if (Directory.Exists(_tempDir))
            Directory.Delete(_tempDir, true);
    }

    [Fact]
    public void KeyManagement_GeraChavesSeNaoExistiremEAssinaComSucesso()
    {
        var keyMgmt = new KeyManagement(_tempDir, "MS.Teste");
        keyMgmt.CheckKeys();

        string privateKey = Path.Combine(_tempDir, "MS.Teste", "Keys", "MS.Teste.private.pem");
        string publicKey = Path.Combine(_tempDir, "MS.Teste", "Keys", "MS.Teste.public.pem");

        Assert.True(File.Exists(privateKey));
        Assert.True(File.Exists(publicKey));

        var signatureService = new SignatureService();
        string payload = "{\"PedidoId\":\"123\",\"ValorTotal\":100.0}";

        string signature = signatureService.SignText(payload, privateKey);
        Assert.False(string.IsNullOrWhiteSpace(signature));

        bool isValid = signatureService.VerifySignature(payload, signature, publicKey);
        Assert.True(isValid);
    }

    [Fact]
    public void Assinatura_RejeitaMensagemAdulterada()
    {
        var keyMgmt = new KeyManagement(_tempDir, "MS.Teste");
        keyMgmt.CheckKeys();

        string privateKey = Path.Combine(_tempDir, "MS.Teste", "Keys", "MS.Teste.private.pem");
        string publicKey = Path.Combine(_tempDir, "MS.Teste", "Keys", "MS.Teste.public.pem");

        var signatureService = new SignatureService();
        string payloadOriginal = "{\"PedidoId\":\"123\",\"ValorTotal\":100.0}";
        string payloadAdulterado = "{\"PedidoId\":\"123\",\"ValorTotal\":999.0}";

        string signature = signatureService.SignText(payloadOriginal, privateKey);

        bool isValid = signatureService.VerifySignature(payloadAdulterado, signature, publicKey);
        Assert.False(isValid);
    }
}
