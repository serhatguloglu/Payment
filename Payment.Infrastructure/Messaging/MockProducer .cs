using Confluent.Kafka;
using Microsoft.Extensions.Logging;
using System;
using System.Threading;
using System.Threading.Tasks;

namespace Payment.Infrastructure.Messaging
{
    public class MockProducer : IProducer<string, string>
    {
        private readonly ILogger<MockProducer> _logger;

        public MockProducer(ILogger<MockProducer> logger)
        {
            _logger = logger;
        }

        public void Dispose() { }

        public Handle Handle => default;
        public string Name => "MockProducer";

        // Orijinal overload
        public Task<DeliveryResult<string, string>> ProduceAsync(string topic, Message<string, string> message, CancellationToken cancellationToken = default)
        {
            _logger.LogInformation("[MOCK KAFKA] Produced message to {Topic}: {Message}", topic, message.Value);
            var result = new DeliveryResult<string, string>
            {
                Topic = topic,
                Message = message,
                Offset = new Offset(0),
                Partition = new Partition(0),
                Status = PersistenceStatus.Persisted
            };
            return Task.FromResult(result);
        }

        // Gerekli TopicPartition overload
        public Task<DeliveryResult<string, string>> ProduceAsync(TopicPartition topicPartition, Message<string, string> message, CancellationToken cancellationToken = default)
        {
            _logger.LogInformation("[MOCK KAFKA] Produced message to {TopicPartition}: {Message}", topicPartition.Topic, message.Value);
            var result = new DeliveryResult<string, string>
            {
                Topic = topicPartition.Topic,
                Partition = topicPartition.Partition,
                Message = message,
                Offset = new Offset(0),
                Status = PersistenceStatus.Persisted
            };
            return Task.FromResult(result);
        }

        // Diğer Produce metodları (sync)
        public void Produce(string topic, Message<string, string> message, Action<DeliveryReport<string, string>> deliveryHandler = null)
        {
            _logger.LogInformation("[MOCK KAFKA] Produced message to {Topic}: {Message}", topic, message.Value);
            deliveryHandler?.Invoke(new DeliveryReport<string, string>
            {
                Topic = topic,
                Message = message,
                Offset = new Offset(0),
                Partition = new Partition(0),
                Status = PersistenceStatus.Persisted
            });
        }

        public void Produce(TopicPartition topicPartition, Message<string, string> message, Action<DeliveryReport<string, string>> deliveryHandler = null)
        {
            _logger.LogInformation("[MOCK KAFKA] Produced message to {TopicPartition}: {Message}", topicPartition.Topic, message.Value);
            deliveryHandler?.Invoke(new DeliveryReport<string, string>
            {
                Topic = topicPartition.Topic,
                Partition = topicPartition.Partition,
                Message = message,
                Offset = new Offset(0),
                Status = PersistenceStatus.Persisted
            });
        }

        public void Flush(TimeSpan timeout) { }
        public int Flush(CancellationToken cancellationToken = default) => 0;
        public string AddBrokers(string brokers) => brokers;

        public int Poll(TimeSpan timeout)
        {
            throw new NotImplementedException();
        }

        int IProducer<string, string>.Flush(TimeSpan timeout)
        {
            throw new NotImplementedException();
        }

        void IProducer<string, string>.Flush(CancellationToken cancellationToken)
        {
            throw new NotImplementedException();
        }

        public void InitTransactions(TimeSpan timeout)
        {
            throw new NotImplementedException();
        }

        public void BeginTransaction()
        {
            throw new NotImplementedException();
        }

        public void CommitTransaction(TimeSpan timeout)
        {
            throw new NotImplementedException();
        }

        public void CommitTransaction()
        {
            throw new NotImplementedException();
        }

        public void AbortTransaction(TimeSpan timeout)
        {
            throw new NotImplementedException();
        }

        public void AbortTransaction()
        {
            throw new NotImplementedException();
        }

        public void SendOffsetsToTransaction(IEnumerable<TopicPartitionOffset> offsets, IConsumerGroupMetadata groupMetadata, TimeSpan timeout)
        {
            throw new NotImplementedException();
        }

        int IClient.AddBrokers(string brokers)
        {
            throw new NotImplementedException();
        }

        public void SetSaslCredentials(string username, string password)
        {
            throw new NotImplementedException();
        }
    }
}
