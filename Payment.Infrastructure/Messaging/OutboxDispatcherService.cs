using Confluent.Kafka;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Payment.Infrastructure.Repositories;
using Microsoft.Extensions.DependencyInjection;
using System;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;

namespace Payment.Infrastructure.Messaging
{
    public class OutboxDispatcherService : BackgroundService
    {
        private readonly IServiceScopeFactory _scopeFactory;
        private readonly IProducer<string, string> _producer;
        private readonly ILogger<OutboxDispatcherService> _logger;
        private readonly TimeSpan _pollDelay = TimeSpan.FromSeconds(2);
        private readonly int _maxAttempts = 5;

        public OutboxDispatcherService(IServiceScopeFactory scopeFactory,
                                       IProducer<string, string> producer,
                                       ILogger<OutboxDispatcherService> logger)
        {
            _scopeFactory = scopeFactory;
            _producer = producer;
            _logger = logger;
        }

        protected override async Task ExecuteAsync(CancellationToken stoppingToken)
        {
            while (!stoppingToken.IsCancellationRequested)
            {
                try
                {
                    using var scope = _scopeFactory.CreateScope();
                    var _outbox = scope.ServiceProvider.GetRequiredService<IOutboxRepository>();

                    // 100 adet bekleyen mesajı al
                    var pending = (await _outbox.GetPendingAsync(100)).ToList();

                    foreach (var msg in pending)
                    {
                        bool sent = false;
                        int attempt = msg.Attempt;

                        while (!sent && attempt < _maxAttempts)
                        {
                            try
                            {
                                // Kafka üret
                                var dr = await _producer.ProduceAsync(
                                    msg.Topic,
                                    new Message<string, string> { Key = msg.Key, Value = msg.Payload }
                                );

                                // Başarılıysa işaretle
                                await _outbox.MarkSentAsync(msg.Id);
                                sent = true;
                            }
                            catch (ProduceException<string, string> ex)
                            {
                                attempt++;
                                msg.Attempt = attempt;
                                _logger.LogError(ex, "Outbox mesajı {Id} gönderilemedi Attempt {Attempt}", msg.Id, attempt);

                                if (attempt >= _maxAttempts)
                                {
                                    await _outbox.MoveToDeadLetterAsync(msg, ex.ToString());
                                    break;
                                }

                                // Retry öncesi kısa delay
                                await Task.Delay(TimeSpan.FromSeconds(attempt), stoppingToken);
                            }
                        }
                    }
                }
                catch (Exception ex)
                {
                    _logger.LogError(ex, "Outbox dispatcher main loop failed");
                }

                await Task.Delay(_pollDelay, stoppingToken);
            }
        }
    }
}
