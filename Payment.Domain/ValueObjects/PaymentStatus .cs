using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace Payment.Domain.ValueObjects
{
    public enum PaymentStatus
    {
        Initiated, 
        Success, 
        Failed, 
        Voided
    }
}
