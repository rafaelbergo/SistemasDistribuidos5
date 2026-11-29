using Foundation.Models;
using MS.Principal.Services;

namespace MS.Principal.GraphQL;

public class PedidoSubscriptions
{
    [Subscribe]
    [Topic($"{{{nameof(clienteId)}}}")]
    public PedidoStatusEvento PedidoStatusAlterado(string clienteId, [EventMessage] PedidoStatusEvento evento)
    {
        return evento;
    }

    [Subscribe]
    [Topic($"promocao.{{{nameof(categoria)}}}")]
    public Promocao PromocaoNova(string categoria, [EventMessage] Promocao promocao)
    {
        return promocao;
    }
}