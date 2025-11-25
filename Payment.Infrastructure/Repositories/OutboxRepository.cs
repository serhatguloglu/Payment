using Microsoft.EntityFrameworkCore;
using Payment.Domain.Entities;
using Payment.Infrastructure.Persistence;

namespace Payment.Infrastructure.Repositories
{
    public interface IOutboxRepository
    {
        Task AddAsync(OutboxMessage message);
        Task<IEnumerable<OutboxMessage>> GetPendingAsync(int max = 50);
        Task MarkSentAsync(Guid id);
        Task MoveToDeadLetterAsync(OutboxMessage message, string error);
    }

    public class OutboxRepository : IOutboxRepository
    {
        private readonly PaymentDbContext _db;
        public OutboxRepository(PaymentDbContext db) { _db = db; }

        public async Task AddAsync(OutboxMessage message)
        {
            _db.OutboxMessages.Add(message);
            await _db.SaveChangesAsync();
        }

        public async Task<IEnumerable<OutboxMessage>> GetPendingAsync(int max = 50)
        {
            return await _db.OutboxMessages.Where(o => o.SentAt == null).OrderBy(o => o.CreatedAt).Take(max).ToListAsync();
        }

        public async Task MarkSentAsync(Guid id)
        {
            var m = await _db.OutboxMessages.FindAsync(id);
            if (m != null) { m.SentAt = DateTime.UtcNow; await _db.SaveChangesAsync(); }
        }

        public async Task MoveToDeadLetterAsync(OutboxMessage message, string error)
        {
            var dl = new OutboxDeadLetter
            {
                Id = Guid.NewGuid(),
                CreatedAt = DateTime.UtcNow,
                Topic = message.Topic,
                Key = message.Key,
                Payload = message.Payload,
                Error = error
            };
            _db.OutboxDeadLetters.Add(dl);
            var m = await _db.OutboxMessages.FindAsync(message.Id);
            if (m != null) _db.OutboxMessages.Remove(m);
            await _db.SaveChangesAsync();
        }
    }
}
