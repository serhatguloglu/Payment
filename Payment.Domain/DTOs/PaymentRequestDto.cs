using Payment.Domain.ValueObjects;

namespace Payment.Domain.DTOs
{
    public record CardInfo(string Pan, string ExpiryMonthYear, string Cvv)
    {
        // Pan - Kart numarası
        // ExpiryMonthYear - Kartın son kullanma tarihi (MMYY veya MM/YYYY)
        // Cvv - Kartın CVV / CVC kodu
        public string MaskedPan => Pan.Length >= 10 ? $"{Pan[..6]}******{Pan[^4..]}" : Pan;
    }
    public class PaymentRequestDto
    {
        public Guid UserId { get; set; } // Kullanıcı ID (benzersiz kullanıcı kimliği)
        public Vertical Vertical { get; set; } // Dikey / Servis tipi (0 = Online Alışveriş, 1 = Market, 2 = Tatil vb.)
        public decimal Amount { get; set; } // Ödeme Tutarı
        public string Currency { get; set; } = "TRY"; // Para Birimi (örn: "TRY", "USD", vb.)
        public CardInfo Card { get; set; } // Kart bilgileri (yeni kart ile ödeme yapılıyorsa)
        public Guid? SavedCardId { get; set; } // Daha önce saklanmış kartın ID'si
        public bool SaveCard { get; set; } // Kartı kaydetmek isteyip istemediği (true = kaydet)
        public Guid CorrelationId { get; set; } = Guid.NewGuid(); // İşlem korelasyon ID'si (tracking için)
        public string SavedCardToken { get; set; } // Daha önce saklanmış kartın token değeri (Non3D ödeme için)
    }
}
