using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace Payment.Domain.Events
{
    public class CardSaveRequestedEvent
    {
        public Guid Id { get; set; }
        public Guid UserId { get; set; }
        public string ProviderName { get; set; } 
        public string Token { get; set; } 
        public string MaskedPan { get; set; } 
        public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    }
}
