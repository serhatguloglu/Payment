using System.ComponentModel.DataAnnotations;

namespace Payment.Domain.Entities
{
    public class OutboxMessage
    {
        [Key] 
        public Guid Id { get; set; }
        public string Topic { get; set; } 
        public string Key { get; set; } 
        public string Payload { get; set; } 
        public DateTime CreatedAt { get; set; }
        public DateTime? SentAt { get; set; }
        public int Attempt { get; set; }
    }

    public class OutboxDeadLetter
    {
        [Key] 
        public Guid Id { get; set; }
        public string Topic { get; set; }
        public string Key { get; set; } 
        public string Payload { get; set; } 
        public DateTime CreatedAt { get; set; }
        public string Error { get; set; } 
    }
}
