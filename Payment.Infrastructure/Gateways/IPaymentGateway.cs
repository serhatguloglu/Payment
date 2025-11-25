using Payment.Domain.DTOs;
using Payment.Domain.Entities;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace Payment.Infrastructure.Gateways
{
    public record GatewayResult(bool Success, string ProviderTransactionId, string RedirectUrl, string ErrorCode, string ErrorMessage);

    public interface IPaymentGateway
    {
        string ProviderName { get; }
        Task<GatewayResult> ThreeDPaymentAsync(CardInfo card, decimal amount, string currency, Guid correlationId);
        Task<GatewayResult> DirectPaymentAsync(CardInfo cardOrToken, decimal amount, string currency, Guid correlationId);
        Task<IEnumerable<SavedCard>> CardListAsync(Guid userId);
        Task<bool> VoidPaymentAsync(string providerTransactionId);
        Task<GatewayResult> CheckPaymentAsync(string providerTransactionId);
        Task<string> AddCardAsync(CardInfo card, Guid userId);
    }
}
