using Microsoft.EntityFrameworkCore;
using Payment.Domain.Entities;
using Payment.Infrastructure.Persistence;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace Payment.Infrastructure.Repositories
{
    public interface IPaymentRepository
    {
        Task AddAsync(PaymentLedger  payment);
        Task UpdateAsync(PaymentLedger  payment);
        Task<IEnumerable<PaymentLedger>> GetPaymentLedgerListAsync(int max = 50);
        Task<PaymentLedger> GetByIdAsync(Guid id);
        Task<PaymentLedger> GetByProviderTransactionIdAsync(string ProviderTransactionId);
    }
    public class PaymentRepository : IPaymentRepository
    {
        private readonly PaymentDbContext _db;

        public PaymentRepository(PaymentDbContext db)
        {
            _db = db;
        }

        public async Task AddAsync(PaymentLedger payment)
        {
            _db.PaymentLedgers.Add(payment);
            await _db.SaveChangesAsync();
        }

        public async Task<PaymentLedger> GetByIdAsync(Guid id)
        {
            return await _db.PaymentLedgers.FindAsync(id);
        }

        public async Task<PaymentLedger> GetByProviderTransactionIdAsync(string ProviderTransactionId)
        {
            return await _db.PaymentLedgers.FirstOrDefaultAsync(s => s.ProviderTransactionId == ProviderTransactionId);

        }

        public async Task<IEnumerable<PaymentLedger>> GetPaymentLedgerListAsync(int max = 50)
        {
            return await _db.PaymentLedgers.Take(max).ToListAsync();
        }

        public async Task UpdateAsync(PaymentLedger payment)
        {
            _db.PaymentLedgers.Update(payment);
            await _db.SaveChangesAsync();
        }
    }
}
