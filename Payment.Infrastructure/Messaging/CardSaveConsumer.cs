using Confluent.Kafka;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Payment.Domain.Entities;
using Payment.Domain.Events;
using Payment.Infrastructure.Persistence;
using System.Text.Json;

namespace Payment.Infrastructure.Messaging
{
    public class CardSaveConsumer : BackgroundService
    {
        private readonly ConsumerConfig _config;
        private readonly IServiceProvider _sp;
        private readonly ILogger<CardSaveConsumer> _logger;
        private readonly string _topic = "card-save";
        private readonly string _dlqTopic = "card-save-dlq";

        public CardSaveConsumer(ConsumerConfig config, IServiceProvider sp, ILogger<CardSaveConsumer> logger)
        {
            _config = config;
            _sp = sp;
            _logger = logger;
        }

        protected override async Task ExecuteAsync(CancellationToken stoppingToken)
        {
            using var consumer = new ConsumerBuilder<string, string>(_config).Build();
            consumer.Subscribe(_topic);

            // DLQ için Producer
            using var producer = new ProducerBuilder<string, string>(_config).Build();

            while (!stoppingToken.IsCancellationRequested)
            {
                try
                {
                    var cr = consumer.Consume(stoppingToken);
                    if (cr == null) continue;

                    using var scope = _sp.CreateScope();
                    var db = scope.ServiceProvider.GetRequiredService<PaymentDbContext>();

                    try
                    {
                        var evt = JsonSerializer.Deserialize<CardSaveRequestedEvent>(cr.Message.Value);
                        if (evt == null) throw new Exception("Geçersiz CardSaveRequestedEvent verisi (payload)");

                        // Kartı veritabanına kaydet
                        var savedCard = new SavedCard
                        {
                            Id = evt.Id,
                            UserId = evt.UserId,
                            ProviderName = evt.ProviderName,
                            Token = evt.Token,
                            MaskedPan = evt.MaskedPan,
                            CreatedAt = DateTime.UtcNow
                        };
                        db.SavedCards.Add(savedCard);
                        await db.SaveChangesAsync();

                        consumer.Commit(cr);
                        _logger.LogInformation("{UserId} kullanıcısına ait kart başarıyla kaydedildi", evt.UserId);
                    }
                    catch (Exception ex)
                    {
                        _logger.LogError(ex, "Kart kaydedilemedi, DLQ’ye gönderiliyor");

                        // Mesajı DLQ'ya gönder
                        await producer.ProduceAsync(
                            _dlqTopic,
                            new Message<string, string> { Key = cr.Message.Key, Value = cr.Message.Value }
                        );

                        consumer.Commit(cr); // Original mesajı commit edelim, DLQ’ya attık
                    }
                }
                catch (OperationCanceledException)
                {
                    break;
                }
                catch (Exception ex)
                {
                    _logger.LogError(ex, "Consumer loop error");
                }
            }
        }
    }


}
