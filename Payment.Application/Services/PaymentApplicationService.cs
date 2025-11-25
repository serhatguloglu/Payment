using Payment.Domain.DTOs;
using Payment.Domain.Entities;
using Payment.Domain.Events;
using Payment.Domain.ValueObjects;
using Payment.Infrastructure.Gateways;
using Payment.Infrastructure.Persistence;
using Payment.Infrastructure.Repositories;
using System.Text.Json;

namespace Payment.Application.Services
{
    public class PaymentRoutingService : Ports.IPaymentRoutingService
    {
        // Basit karar haritası - üretimde DB/config'den okuma
        private readonly IDictionary<(string binPrefix, Vertical vertical), string> _routingRules;
        private readonly string _defaultProvider;

        public PaymentRoutingService()
        {
            _routingRules = new Dictionary<(string, Vertical), string>
                {
                    { ("454360", Vertical.OnlineShopping), "ProviderA" },
                    { ("454360", Vertical.Market), "ProviderB" },
                    { ("400000", Vertical.OnlineShopping), "ProviderB" },
                    { ("400001", Vertical.Travel), "ProviderA" }
                };

            _defaultProvider = "ProviderA";
        }

        public Task<string> GetProviderForAsync(string bin, Vertical vertical)
        {
            //Ödeme, hangi sanal POS veya ödeme altyapısından geçecek. ProviderA mı? ProviderB mi?
            var match = _routingRules
                .Where(kvp => bin.StartsWith(kvp.Key.binPrefix) && kvp.Key.vertical == vertical)
                .Select(kvp => kvp.Value)
                .FirstOrDefault();

            var provider = match ?? _defaultProvider;
            return Task.FromResult(provider);
        }
    }

    public class PaymentApplicationService
    {
        private readonly PaymentDbContext _db;
        private readonly IOutboxRepository _outbox;
        private readonly Application.Ports.IPaymentRoutingService _routing;
        private readonly IEnumerable<IPaymentGateway> _gateways;
        private readonly ISavedCardRepository _savedCardRepository;
        private readonly IPaymentRepository _paymentRepository;

        public PaymentApplicationService(PaymentDbContext db, IOutboxRepository outbox, Application.Ports.IPaymentRoutingService routing, IEnumerable<IPaymentGateway> gateways, ISavedCardRepository savedCardRepository, IPaymentRepository paymentRepository)
        {
            _db = db; _outbox = outbox; _routing = routing; _gateways = gateways;
            _savedCardRepository = savedCardRepository;
            _paymentRepository = paymentRepository;
        }

        public async Task<IEnumerable<SavedCard>> GetUserSavedCardsAsync(Guid userId)
        {
            return await _savedCardRepository.GetByUserAsync(userId);
        }

        // Main orchestration method. Karar metotları dolu: provider seçimi, 3D/Non3D, precheckout validation.
        // PaymentLedger + OutboxMessage aynı transaction.
        public async Task<PaymentResultDto> StartPaymentAsync(PaymentRequestDto request)
        {
            GatewayResult gResult = null;
            bool CardIsSave = false;
            var cardEvent = new CardSaveRequestedEvent();
            //  ödeme başlatılmadan önce sepetin doğrulanması
            if (!await ValidateCart(request.UserId, request.Vertical, request.Amount))
                return PaymentResultDto.Fail("Sepet toplam uyuşmazlığı");

            //  BIN çıkar
            var bin = ExtractBin(request);

            //  Route provider. Bu ödemeyi hangi ödeme sağlayıcıya gönderme kısmı
            var providerName = await _routing.GetProviderForAsync(bin, request.Vertical);
            var gateway = _gateways.FirstOrDefault(g => g.ProviderName == providerName); //Provider listesine bakalım. Bu provider’ın karşılık gelen Gateway implementasyonunu 
            //Eğer ProviderA seçildiyse: ProviderAService
            if (gateway == null) return PaymentResultDto.Fail("Ödeme ağ geçidi mevcut değil");

            //  ödeme akışında işlemin 3D Secure gerektirip gerektirmediğini belirleyelim. 3D / Non3D
            bool use3D = Decide3D(request);


            // Kart kaydetme için model oluşturma
            if (request.Card != null && request.SaveCard)
            {
                CardIsSave = true;
                cardEvent = new CardSaveRequestedEvent
                {
                    Id = Guid.NewGuid(),
                    UserId = request.UserId,
                    ProviderName = providerName,
                    Token = request.Card.Pan, // mock token
                    MaskedPan = request.Card.MaskedPan,
                    CreatedAt = DateTime.UtcNow //tarih tekrardan basacaz consumerden veri bütünlüğü için bıraktım
                };
                //var kartlistesi = await _savedCardRepository.GetByAllAsync();
            }

            //  Transaction: ledger + outbox tek işlem için 
            using var tx = await _db.Database.BeginTransactionAsync();

            var ledger = new PaymentLedger
            {
                Id = Guid.NewGuid(),
                CorrelationId = request.CorrelationId,
                ProviderName = providerName,
                Amount = request.Amount,
                Status = PaymentStatus.Initiated,
                CreatedAt = DateTime.UtcNow,
                Vertical = request.Vertical.ToString()
            };
            //Yeni bir ödeme başlatıldı, bunu veritabanına kaydediyorum.
            await _paymentRepository.AddAsync(ledger);

            //şimdi bu olayı Kafka’ya göndermek için outbox tablosuna bir mesaj yaz.

            //@event: Kafka’ya gidecek mesajın içerik
            var @event = new PaymentCreatedEvent { PaymentId = ledger.Id, Amount = ledger.Amount, CreatedAt = ledger.CreatedAt };
            var payload = JsonSerializer.Serialize(@event);
            var outbox = new OutboxMessage { Id = Guid.NewGuid(), Topic = "payment-created", Key = ledger.Id.ToString(), Payload = payload, CreatedAt = DateTime.UtcNow };

            //outbox: Kafka’ya gönderilmesi gereken bir mesajın veritabanındaki kaydı
            await _outbox.AddAsync(outbox);

            await _db.SaveChangesAsync();
            await tx.CommitAsync();

            //var ledgerEntries = await _paymentRepository.GetPaymentLedgerListAsync();
            //var outboxEntries = await _db.OutboxMessages.Where(o => o.Topic == "payment-created").ToListAsync();

            //  Call provider synchronously to obtain provider transaction id
            if (use3D)
            {
                if (request.Card == null) return PaymentResultDto.Fail("3D kart bilgisi gereklidir.");
                gResult = await gateway.ThreeDPaymentAsync(request.Card, request.Amount, request.Currency, request.CorrelationId);
                ledger.ProviderTransactionId = gResult.ProviderTransactionId;
                ledger.Status = gResult.Success ? PaymentStatus.Initiated : PaymentStatus.Failed;
                await _paymentRepository.UpdateAsync(ledger);
                await _db.SaveChangesAsync();

                if (gResult.Success && !string.IsNullOrEmpty(gResult.RedirectUrl))
                {
                    if (CardIsSave)
                        await CardAddDb(cardEvent);//kart kaydet. başarılı yanıt aldı sağlayıcıdan

                    return new PaymentResultDto { Success = true, RedirectUrl = gResult.RedirectUrl, PaymentId = ledger.Id.ToString(), KartId = cardEvent.Id.ToString() };
                }
                else
                {
                    ledger.Status = PaymentStatus.Failed;
                    await _paymentRepository.UpdateAsync(ledger);
                    await _db.SaveChangesAsync();
                    return PaymentResultDto.Fail(gResult.ErrorMessage ?? "3D başarısız");
                }
            }
            else
            {
                // Non3D
                CardInfo cardOrToken;
                if (request.SavedCardId.HasValue)
                {
                    var saved = await new Infrastructure.Repositories.SavedCardRepository(_db).GetByIdAsync(request.SavedCardId.Value);
                    if (saved == null) return PaymentResultDto.Fail("Kayıtlı kart bulunamadı");
                    cardOrToken = new CardInfo(saved.Token, "", "");
                }
                else if (request.Card != null)
                {
                    cardOrToken = request.Card;
                }
                else
                {
                    return PaymentResultDto.Fail("Kart bilgisi yok");
                }

                gResult = await gateway.DirectPaymentAsync(cardOrToken, request.Amount, request.Currency, request.CorrelationId);
                ledger.ProviderTransactionId = gResult.ProviderTransactionId;
                ledger.Status = gResult.Success ? PaymentStatus.Success : PaymentStatus.Failed;
                await _paymentRepository.UpdateAsync(ledger);
                await _db.SaveChangesAsync();

                if (!gResult.Success)
                {
                    // PostCheckout will be handled by consumer listening to payment-created event (saga)
                    return PaymentResultDto.Fail(gResult.ErrorMessage ?? "Payment başarısız");
                }
            }

            if (CardIsSave)
                await CardAddDb(cardEvent);//kart kaydet. başarılı yanıt aldı sağlayıcıdan
            //kard Id swager dan gözksün diye yazıldı
            if (cardEvent.Id == Guid.Empty)
            {
                cardEvent.Id = request.SavedCardId.Value;
            }
            return PaymentResultDto.Ok(ledger.Id.ToString(), cardEvent.Id.ToString());

        }

        private async Task CardAddDb(CardSaveRequestedEvent cardEvent)
        {
            var payloadkart = JsonSerializer.Serialize(cardEvent);
            var outboxkart = new OutboxMessage
            {
                Topic = "card-save",
                Key = cardEvent.UserId.ToString(),
                Payload = payloadkart,
            };

            await _outbox.AddAsync(outboxkart);
            await _db.SaveChangesAsync();

            // kart bilgisi consumer tarafında kaydedilecek ancak mock olarak çalıştığımız için değerin memory kalıp ona göre testlerin yapılması için aşağıdaki kod yazılmıştır.
            //normalde bu kısım kafka var ise gerek olmuyor. kartın savedCardId gerekiyor çünkü kayıtlı kart üzerinden istek gelmesi gerekiyor.
            var dbCart = new SavedCard
            {
                CreatedAt = cardEvent.CreatedAt,
                Id = cardEvent.Id,
                MaskedPan = cardEvent.MaskedPan,
                ProviderName = cardEvent.ProviderName,
                Token = cardEvent.Token,
                UserId = cardEvent.UserId
            };
            await _savedCardRepository.AddAsync(dbCart);
            await _db.SaveChangesAsync();
        }
        private Task<bool> ValidateCart(Guid userId, Domain.ValueObjects.Vertical vertical, decimal amount)
        {
            // Simüle edilmiş ön ödeme -> üretimde dikeyin Ön Ödeme uç noktasını çağırır.
            return Task.FromResult(true);
        }

        private string ExtractBin(PaymentRequestDto request)
        {
            if (request.Card != null && !string.IsNullOrEmpty(request.Card.Pan))
                return request.Card.Pan.Substring(0, Math.Min(6, request.Card.Pan.Length));
            if (request.SavedCardId.HasValue) return "454360";
            return "454360"; //kayıtlı kart mock olarak 
        }

        private bool Decide3D(PaymentRequestDto request)
        {
            //Eğer True ise 3d, değilse Non3d 

            if (!request.SavedCardId.HasValue && request.Card != null)
            {
                return true;
            }
            return false;
        }


        public async Task<PaymentResultDto> HandleThreeDCallbackAsync(ThreeDCallbackDto callback)
        {
            // Ledger bul
            var ledger = await _paymentRepository.GetByProviderTransactionIdAsync(callback.ProviderTransactionId);

            if (ledger == null)
                return PaymentResultDto.Fail("Payment bulunamadı");

            // Bankadan ödeme sonucu doğrulama
            var provider = _gateways.First(x => x.ProviderName == ledger.ProviderName);

            var providerResult = await provider.CheckPaymentAsync(callback.ProviderTransactionId);

            ledger.Status = providerResult.Success ? PaymentStatus.Success : PaymentStatus.Failed;
            ledger.ProviderStatus = providerResult.Success ? "APPROVED" : "RED";
            ledger.FailureReason = providerResult.ErrorMessage;
            ledger.UpdatedAt = DateTime.UtcNow;
            await _paymentRepository.UpdateAsync(ledger);
            await _db.SaveChangesAsync();
            if (!providerResult.Success)
            {
                // ödeme gerçekleşmedi. bu kısımda önceden verilen spariş kampanya stok bilgilerini geri almak gerekli 
                var payCancel = new PaymentFailedEvent
                {
                    ProviderTransactionId = callback.ProviderTransactionId,
                    CorrectResult = callback.CorrectResult,
                    Status = callback.Status,
                    ErrorCode = callback.ErrorCode,
                    ErrorMessage = callback.ErrorMessage
                };

                var payloadpayCancel = JsonSerializer.Serialize(payCancel);

                var outboxpayCancel = new OutboxMessage
                {
                    Topic = "pay-cancel",
                    Key = callback.ProviderTransactionId,
                    Payload = payloadpayCancel,
                };

                await _outbox.AddAsync(outboxpayCancel);
                await _db.SaveChangesAsync();
            }



            return providerResult.Success
                ? PaymentResultDto.Ok(ledger.Id.ToString(), "")
                : PaymentResultDto.Fail(providerResult.ErrorMessage);
        }



    }
}
