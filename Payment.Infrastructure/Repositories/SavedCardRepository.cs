using Microsoft.EntityFrameworkCore;
using Payment.Domain.Entities;
using Payment.Infrastructure.Persistence;

namespace Payment.Infrastructure.Repositories
{
    public interface ISavedCardRepository
    {
        Task<IEnumerable<SavedCard>> GetByUserAsync(Guid userId);

        Task<IEnumerable<SavedCard>> GetCardListAsync(Guid userId, string providerName);
        Task AddAsync(SavedCard card);
        Task<SavedCard> GetByIdAsync(Guid id);
        Task<IEnumerable<SavedCard>> GetByAllAsync();
    }

    public class SavedCardRepository : ISavedCardRepository
    {
        private readonly PaymentDbContext _db;
        public SavedCardRepository(PaymentDbContext db) { _db = db; }

        public async Task<IEnumerable<SavedCard>> GetByUserAsync(Guid userId)
        {
            return await _db.SavedCards.Where(s => s.UserId == userId).ToListAsync();
        }

        public async Task AddAsync(SavedCard card)
        {
            _db.SavedCards.Add(card);
            await _db.SaveChangesAsync();
        }

        public async Task<SavedCard> GetByIdAsync(Guid id)
        {
            return await _db.SavedCards.FindAsync(id);
        }

        public async Task<IEnumerable<SavedCard>> GetByAllAsync()
        {
            return await _db.SavedCards.ToListAsync();
        }

        public async Task<IEnumerable<SavedCard>> GetCardListAsync(Guid userId, string providerName)
        {
            return await _db.SavedCards.Where(x=>x.UserId== userId && x.ProviderName== providerName).ToListAsync();
        }
    }
}
