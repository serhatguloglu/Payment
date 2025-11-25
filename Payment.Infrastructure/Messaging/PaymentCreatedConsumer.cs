using Confluent.Kafka;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Payment.Domain.Events;
using Payment.Domain.ValueObjects;
using Payment.Infrastructure.Persistence;
using System.Text.Json;

namespace Payment.Infrastructure.Messaging
{
    public class PaymentCreatedConsumer : BackgroundService
    {
        private readonly IConsumer<string, string> _consumer;
        private readonly ConsumerConfig _config;
        private readonly IServiceProvider _sp;
        private readonly ILogger<PaymentCreatedConsumer> _logger;
        private readonly string _topic = "payment-created";
        private readonly string _dlqTopic = "payment-created-dlq";

        public PaymentCreatedConsumer(IConsumer<string, string> consumer, ConsumerConfig config, IServiceProvider sp, ILogger<PaymentCreatedConsumer> logger)
        {
            _config = config; _sp = sp; _logger = logger; _consumer = consumer;
        }

        protected override async Task ExecuteAsync(CancellationToken stoppingToken)
        {
            //using var consumer = new ConsumerBuilder<string, string>(_config).Build();
            //consumer.Subscribe(_topic);
            _consumer.Subscribe("payment-created");

            while (!stoppingToken.IsCancellationRequested)
            {
                try
                {
                    var cr = _consumer.Consume(stoppingToken);
                    if (cr == null) continue;

                    using var scope = _sp.CreateScope();
                    var db = scope.ServiceProvider.GetRequiredService<PaymentDbContext>();
                    var logger = scope.ServiceProvider.GetRequiredService<ILogger<PaymentCreatedConsumer>>();
                    var gateways = scope.ServiceProvider.GetServices<Infrastructure.Gateways.IPaymentGateway>();

                    try
                    {
                        var evt = JsonSerializer.Deserialize<PaymentCreatedEvent>(cr.Message.Value);
                        if (evt == null) throw new Exception("Geçersiz etkinlik verisi (payload)");

                        // Saga: call PostCheckout (simulate): if fails -> VoidPayment compensation
                        var postOk = await CallPostCheckoutAsync(evt.PaymentId);
                        if (!postOk)
                        {
                            var ledger = await db.PaymentLedgers.FindAsync(evt.PaymentId);
                            if (ledger != null && !string.IsNullOrEmpty(ledger.ProviderTransactionId))
                            {
                                var gateway = gateways.FirstOrDefault(g => g.ProviderName == ledger.ProviderName);
                                if (gateway != null)
                                {
                                    var voidOk = await gateway.VoidPaymentAsync(ledger.ProviderTransactionId);
                                    if (voidOk)
                                    {
                                        ledger.Status = PaymentStatus.Voided;
                                        await db.SaveChangesAsync();
                                        logger.LogWarning("{PaymentId} ödeme işlemi, PostCheckout başarısız olduğu için geçersiz kılındı", evt.PaymentId);
                                    }
                                }
                            }
                        }

                        _consumer.Commit(cr);
                    }
                    catch (Exception ex)
                    {
                        _logger.LogError(ex, "payment-created mesajı {Key} işlenemedi", cr.Message.Key);
                        // Publish to DLQ
                        try
                        {
                            using var p = new ProducerBuilder<string, string>(new ProducerConfig { BootstrapServers = _config.BootstrapServers }).Build();
                            var dlqMsg = new Message<string, string> { Key = cr.Message.Key, Value = cr.Message.Value };
                            await p.ProduceAsync(_dlqTopic, dlqMsg);
                        }
                        catch (Exception e2)
                        {
                            _logger.LogError(e2, "Failed to write to DLQ");
                        }
                    }
                }
                catch (OperationCanceledException) { break; }
                catch (Exception ex) { _logger.LogError(ex, "Consumer loop error"); }
            }
        }

        private async Task<bool> CallPostCheckoutAsync(Guid paymentId)
        {
            // Simulate POST checkout remote HTTP call
            await Task.Delay(10);
            return true;
        }
    }
}
