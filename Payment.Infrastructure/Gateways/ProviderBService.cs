using Payment.Domain.DTOs;
using Payment.Domain.Entities;
using Payment.Infrastructure.Repositories;
using System;
using System.Collections.Generic;
using System.Dynamic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace Payment.Infrastructure.Gateways
{
    public class ProviderBService : IPaymentGateway
    {
        private readonly ISavedCardRepository _savedCardRepository;

        public ProviderBService(ISavedCardRepository savedCardRepository)
        {
            _savedCardRepository = savedCardRepository;
        }
        public string ProviderName => "ProviderB";

        public Task<string> AddCardAsync(CardInfo card, Guid userId)
        {
            return Task.FromResult<string>(Guid.NewGuid().ToString());
        }

        public Task<GatewayResult> CheckPaymentAsync(string providerTransactionId)
        {
            return Task.FromResult(new GatewayResult(true, providerTransactionId, null, null, null));
        }

        public async Task<IEnumerable<SavedCard>> CardListAsync(Guid userId)
        {
            return await _savedCardRepository.GetCardListAsync(userId, ProviderName);
        }

        public Task<GatewayResult> DirectPaymentAsync(CardInfo cardOrToken, decimal amount, string currency, Guid correlationId)
        {
            // DLQ/Saga akışlarını test etmek için belirli miktarlarda başarısızlığı simüle etmek için if yazıldı
            if (amount < 0) return Task.FromResult(new GatewayResult(false, "", null, "AMOUNT_INVALID", "Invalid amount"));
            return Task.FromResult(new GatewayResult(true, Guid.NewGuid().ToString(), null, null, null));
        }

        public Task<GatewayResult> ThreeDPaymentAsync(CardInfo card, decimal amount, string currency, Guid correlationId)
        {
            var url = $"https://provider-b.example/3d?tx={correlationId}";
            return Task.FromResult(new GatewayResult(true, Guid.NewGuid().ToString(), url, null, null));
        }

        public Task<bool> VoidPaymentAsync(string providerTransactionId)
        {
            return Task.FromResult(true);
        }
    }
}
