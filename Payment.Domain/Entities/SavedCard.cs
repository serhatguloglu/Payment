using System;
using System.Collections.Generic;
using System.ComponentModel.DataAnnotations;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace Payment.Domain.Entities
{
    public class SavedCard
    {
        [Key]
        public Guid Id { get; set; }
        public Guid UserId { get; set; }
        public string ProviderName { get; set; } 
        public string Token { get; set; } 
        public string MaskedPan { get; set; } 
        public DateTime CreatedAt { get; set; }
    }
}
