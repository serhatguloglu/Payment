namespace Payment.Domain.DTOs
{
    public class ThreeDCallbackDto
    {
        public string ProviderTransactionId { get; set; }
        public string CorrectResult { get; set; }   // 3D doğrulama sonucu
        public string Status { get; set; }          // "success", "failed"
        public string ErrorCode { get; set; }
        public string ErrorMessage { get; set; }
    }

}
