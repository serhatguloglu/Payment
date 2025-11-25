namespace Payment.Domain.DTOs
{
    public class PaymentResultDto
    {
        public bool Success { get; set; }
        public string RedirectUrl { get; set; }
        public string PaymentId { get; set; }
        public string KartId { get; set; }
        public string Message { get; set; }

        public static PaymentResultDto Ok(string id,string kartId) => new() { Success = true, PaymentId = id,KartId= kartId };
        public static PaymentResultDto Fail(string msg) => new() { Success = false, Message = msg };
    }
}
