using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace Payment.Domain.Events
{
    public class PaymentFailedEvent
    {
        public string ProviderTransactionId { get; set; }
        public string CorrectResult { get; set; }   
        public string Status { get; set; }          
        public string ErrorCode { get; set; }
        public string ErrorMessage { get; set; }
    }

}
