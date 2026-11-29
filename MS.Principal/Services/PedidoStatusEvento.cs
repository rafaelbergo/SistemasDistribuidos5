namespace MS.Principal.Services;

public record PedidoStatusEvento(string PedidoId, string Status, string Mensagem, string? CheckoutUrl, DateTime Timestamp);