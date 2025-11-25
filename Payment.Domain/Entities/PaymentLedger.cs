using Payment.Domain.ValueObjects;
using System.ComponentModel.DataAnnotations;

namespace Payment.Domain.Entities
{
    public class PaymentLedger
    {
        [Key]
        public Guid Id { get; set; }
        public Guid CorrelationId { get; set; }
        public string ProviderName { get; set; } 
        public decimal Amount { get; set; }
        public PaymentStatus Status { get; set; }
        public DateTime CreatedAt { get; set; }
        public string ProviderTransactionId { get; set; }
        public string ProviderStatus { get; set; }
        public string FailureReason { get; set; }
        public DateTime? UpdatedAt { get; set; }
        public string Vertical { get; set; } 
    }
}
