using Microsoft.EntityFrameworkCore;
using Payment.Domain.Entities;
using Payment.Infrastructure.Messaging;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection.Emit;
using System.Text;
using System.Threading.Tasks;

namespace Payment.Infrastructure.Persistence
{
    public class PaymentDbContext : DbContext
    {
        public PaymentDbContext(DbContextOptions<PaymentDbContext> opts) : base(opts) { }

        public DbSet<SavedCard> SavedCards { get; set; } 
        public DbSet<PaymentLedger> PaymentLedgers { get; set; } 
        public DbSet<OutboxMessage> OutboxMessages { get; set; } 
        public DbSet<OutboxDeadLetter> OutboxDeadLetters { get; set; } 

        protected override void OnModelCreating(ModelBuilder modelBuilder)
        {
            modelBuilder.Entity<OutboxMessage>(b => { b.HasKey(o => o.Id); });
            modelBuilder.Entity<OutboxDeadLetter>(b => { b.HasKey(o => o.Id); });
            base.OnModelCreating(modelBuilder);
        }
    }
}
