using Confluent.Kafka;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Payment.Domain.Events;
using Payment.Infrastructure.Persistence;
using System.Text.Json;

namespace Payment.Infrastructure.Messaging
{
    public class PayCanceledConsumer : BackgroundService
    {
        private readonly IConsumer<string, string> _consumer;
        private readonly ConsumerConfig _config;
        private readonly IServiceProvider _sp;
        private readonly ILogger<PayCanceledConsumer> _logger;
        private readonly string _topic = "pay-cancel";
        private readonly string _dlqTopic = "pay-cancel-dlq";

        public PayCanceledConsumer(
            IConsumer<string, string> consumer,
            ConsumerConfig config,
            IServiceProvider sp,
            ILogger<PayCanceledConsumer> logger)
        {
            _config = config;
            _sp = sp;
            _logger = logger;
            _consumer = consumer;
        }

        protected override async Task ExecuteAsync(CancellationToken stoppingToken)
        {
            _consumer.Subscribe(_topic);

            while (!stoppingToken.IsCancellationRequested)
            {
                try
                {
                    var cr = _consumer.Consume(stoppingToken);
                    if (cr == null) continue;

                    using var scope = _sp.CreateScope();
                    var db = scope.ServiceProvider.GetRequiredService<PaymentDbContext>();
                    var logger = scope.ServiceProvider.GetRequiredService<ILogger<PayCanceledConsumer>>();

                    try
                    {
                        var evt = JsonSerializer.Deserialize<PaymentFailedEvent>(cr.Message.Value);
                        if (evt == null)
                            throw new Exception("Geçersiz pay-cancel (ödeme iptal) etkinlik verisi");

                        logger.LogWarning("PayCanceledConsumer {PaymentId} ödeme işlemi iptal edildi. Telafi işlemleri başlatılıyor.",
                            evt.ProviderTransactionId);


                        //  tüm olaylar  
                        await PublishCompensationEventsAsync(evt);

                        _consumer.Commit(cr);
                    }
                    catch (Exception ex)
                    {
                        _logger.LogError(ex, "Failed to process pay-cancel message {Key}", cr.Message.Key);

                        // DLQ'ya yaz
                        try
                        {
                            using var p = new ProducerBuilder<string, string>(
                                new ProducerConfig { BootstrapServers = _config.BootstrapServers }
                            ).Build();

                            var msg = new Message<string, string>
                            {
                                Key = cr.Message.Key,
                                Value = cr.Message.Value
                            };

                            await p.ProduceAsync(_dlqTopic, msg);
                        }
                        catch (Exception e2)
                        {
                            _logger.LogError(e2, "DLQ write failed for pay-cancel");
                        }
                    }
                }
                catch (OperationCanceledException)
                {
                    break;
                }
                catch (Exception ex)
                {
                    _logger.LogError(ex, "PayCanceledConsumer loop error");
                }
            }
        }

        
        // Sipariş, kampanya, kupon, stok, puan rollback eventleri gönderilir
        private async Task PublishCompensationEventsAsync(PaymentFailedEvent evt)
        {
            using var producer = new ProducerBuilder<string, string>(
                new ProducerConfig { BootstrapServers = _config.BootstrapServers }
            ).Build();

            // sipariş iptal 
            var postSparis = await CallPostCheckoutAsync(evt.ProviderTransactionId);

            // kampanya gerial
            var postKampanya = await CallPostCheckoutAsync(evt.ProviderTransactionId);

            // kupon varsa iade
            var postKupon = await CallPostCheckoutAsync(evt.ProviderTransactionId);

            // stok geri al
            var postStok = await CallPostCheckoutAsync(evt.ProviderTransactionId);
        }

        private async Task<bool> CallPostCheckoutAsync(string paymentId)
        {
            // Simulate POST checkout remote HTTP call
            await Task.Delay(2);
            return true;
        }
    }
}
