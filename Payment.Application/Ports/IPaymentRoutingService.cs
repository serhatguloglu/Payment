using Payment.Domain.ValueObjects;

namespace Payment.Application.Ports
{
    public interface IPaymentRoutingService
    {
        // BIN (prefix) ve vertical'a göre provider seçimi. Karar metodu: 
        Task<string> GetProviderForAsync(string bin, Vertical vertical);

       
    }
}
