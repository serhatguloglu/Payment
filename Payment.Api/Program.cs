using Confluent.Kafka;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Microsoft.OpenApi.Models;
using Payment.Application.Ports;
using Payment.Application.Services;
using Payment.Infrastructure.Background;
using Payment.Infrastructure.Gateways;
using Payment.Infrastructure.Messaging;
using Payment.Infrastructure.Persistence;
using Payment.Infrastructure.Repositories;

var builder = WebApplication.CreateBuilder(args);
var configuration = builder.Configuration;

//Uygulama içinde ödeme ve outbox kayıtlarını tutacak bir DbContext
//InMemory DB’nin transaction uyarısını görmezden gelelim
builder.Services.AddDbContext<PaymentDbContext>(opt =>
    opt.UseInMemoryDatabase("PaymentDb")
       .ConfigureWarnings(w => w.Ignore(InMemoryEventId.TransactionIgnoredWarning))
);


// Repositories & Outbox
builder.Services.AddScoped<IOutboxRepository, OutboxRepository>();//Kafka’ya gönderilecek mesajları OutboxMessage kayıtları
builder.Services.AddScoped<ISavedCardRepository, SavedCardRepository>();//Kullanıcının kayıtlı kart bilgileri.
builder.Services.AddScoped<IPaymentRepository, PaymentRepository>();//Kullanıcının payment bilgileri.

// Gateways (taklit sağlayıcılar)
//Farklı ödeme sağlayıcılarını taklit eden servisler. scope çünkü provider kısmında CardService DI yaptım.
builder.Services.AddScoped<IPaymentGateway, ProviderAService>();
builder.Services.AddScoped<IPaymentGateway, ProviderBService>();

// Arka plan kuyruğu 
builder.Services.AddSingleton<IBackgroundTaskQueue, BackgroundTaskQueue>();
builder.Services.AddHostedService<QueuedHostedService>();

// Routing service
builder.Services.AddScoped<IPaymentRoutingService, PaymentRoutingService>();

// Application service
//Tüm ödeme akışını kapsayan servis (validation, ledger, outbox, 3D/Non3D flow)
builder.Services.AddScoped<PaymentApplicationService>();

// Kafka producer config
var kafkaBootstrap = configuration.GetValue<string>("Kafka:BootstrapServers") ?? "localhost:9092";
var producerConfig = new ProducerConfig
{
    BootstrapServers = kafkaBootstrap,           // Kafka broker adresi
    EnableIdempotence = true,                    // Tekrar eden mesajların Kafka’ya tekrar yazılmasını önler. 
    Acks = Acks.All,                             // Tüm replica’ların mesajı onaylamasını bekler.
    CompressionType = CompressionType.Snappy,    // Mesajların sıkıştırma türü. 
    LingerMs = 5,                                // Mesajların batch’lenmesi için beklenen süre (ms). Küçük gecikmelerle daha büyük batch oluşturur.
    BatchSize = 64 * 1024                        // Mesaj batch boyutu (byte). 64KB, tek seferde gönderilecek maksimum batch boyutu.
};

//Kafka producer DI
//builder.Services.AddSingleton<IProducer<string, string>>(sp => new ProducerBuilder<string, string>(producerConfig).Build());

//Kafka Mock producer DI
//Localde Kafka kurulumu olmadığında
builder.Services.AddSingleton<IProducer<string, string>, MockProducer>();


// Kafka consumer config
var consumerConfig = new ConsumerConfig
{
    BootstrapServers = kafkaBootstrap, // Kafka broker adresi 
    GroupId = configuration.GetValue<string>("Kafka:GroupId") ?? "payment-service-group",// Consumer group ID. Aynı gruptaki tüketiciler mesajları paylaşır, her mesaj sadece bir tüketiciye gider.
    AutoOffsetReset = AutoOffsetReset.Earliest,// Eğer consumer, topic’e daha önce abone olmamışsa veya offset kaybolmuşsa, mesajları en baştan mı (Earliest) yoksa en yeniden mi (Latest) okuyacağını belirtir.
    EnableAutoCommit = false            // Offset’lerin otomatik commit edilmesini kapatır. Offset’leri manuel commit edelim, mesaj işleme garantisi kontrolü için DLQ yönetimi
};

builder.Services.AddSingleton(consumerConfig);

// Hosted services
builder.Services.AddHostedService<OutboxDispatcherService>();//Transactional Outbox mantığı. bu kısımda db den veri alır.  kafkaya veri gönderir. produce işlemi bu kısımda. 
builder.Services.AddHostedService<PaymentCreatedConsumer>(); //Kafka’dan gelen mesajları dinler
builder.Services.AddHostedService<CardSaveConsumer>(); //kart ekleme 
builder.Services.AddHostedService<PayCanceledConsumer>(); //ödeme başarız ise işlemleri geri alma 
builder.Services.AddHostedService<QueuedHostedService>(); //Arka plan kuyruklarını dinler


builder.Services.AddTransient<IConsumer<string, string>>(sp =>
{
    var cfg = sp.GetRequiredService<ConsumerConfig>();
    return new ConsumerBuilder<string, string>(cfg).Build();
});

builder.Services.AddControllers();
builder.Services.AddEndpointsApiExplorer();
builder.Services.AddSwaggerGen(c => c.SwaggerDoc("v1", new OpenApiInfo { Title = "PaymentService", Version = "v1" }));

var app = builder.Build();
app.UseSwagger();
app.UseSwaggerUI();

app.MapControllers();

app.Run();
