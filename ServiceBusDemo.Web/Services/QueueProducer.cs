// ============================================================================
// QueueProducer.cs - Sends messages to Azure Service Bus QUEUES
// ============================================================================
// PURPOSE:
//   Unlike TopicProducer (pub/sub), QueueProducer sends to QUEUES where
//   each message is processed by exactly ONE consumer.
//
// QUEUE vs TOPIC:
//   ┌────────────────────────────────────────────────────────────────┐
//   │  QUEUE (this service):                                         │
//   │    Producer → [Queue] → ONE Consumer takes the message         │
//   │    Competing consumers: If 3 consumers listen, each message    │
//   │    goes to only ONE of them (load balancing)                   │
//   │                                                                │
//   │  TOPIC (ServiceBusProducer.cs):                                │
//   │    Producer → [Topic] → Sub1 → Consumer1 (gets copy)           │
//   │                       → Sub2 → Consumer2 (gets copy)           │
//   │    All subscribers get EVERY message                           │
//   └────────────────────────────────────────────────────────────────┘
//
// WHEN TO USE QUEUE:
//   ✅ Order processing (one service handles each order)
//   ✅ Email sending (prevent duplicate emails)
//   ✅ Task distribution across worker pool
//   ✅ Sequential processing with FIFO guarantee (Sessions)
//
// WHEN TO USE TOPIC:
//   ✅ Event notifications (audit + email + analytics all need it)
//   ✅ Broadcasting state changes
//   ✅ Multiple microservices reacting to same event
// ============================================================================

using Azure.Messaging.ServiceBus;
using Microsoft.Extensions.Options;
using ServiceBusDemo.Web.Models;
using System.Text.Json;

namespace ServiceBusDemo.Web.Services;

public interface IQueueProducer
{
    Task SendToQueueAsync(QueueMessageModel message);
}

public class QueueProducer : IQueueProducer, IAsyncDisposable
{
    private readonly ServiceBusClient _client;
    private readonly ServiceBusConfig _config;
    private readonly ILogger<QueueProducer> _logger;

    public QueueProducer(IOptions<ServiceBusConfig> config, ILogger<QueueProducer> logger)
    {
        _config = config.Value;
        _logger = logger;

        _client = new ServiceBusClient(_config.ConnectionString, new ServiceBusClientOptions
        {
            RetryOptions = new ServiceBusRetryOptions
            {
                MaxRetries = 3,
                Delay = TimeSpan.FromSeconds(2),
                Mode = ServiceBusRetryMode.Exponential
            }
        });
    }

    // ====================================================================
    // Send a message to a QUEUE (not a topic)
    // ====================================================================
    // The key difference from topic sending:
    //   - CreateSender(queueName) instead of CreateSender(topicName)
    //   - No subscriptions needed — message goes directly to consumer
    //   - If multiple consumers listen on same queue, only ONE gets it
    // ====================================================================
    public async Task SendToQueueAsync(QueueMessageModel message)
    {
        var queueName = message.QueueName.ToLower() switch
        {
            "order" => _config.OrderQueueName,
            "notification" => _config.NotificationQueueName,
            _ => throw new ArgumentException($"Invalid queue: {message.QueueName}")
        };

        // CreateSender works for BOTH queues and topics
        // Service Bus SDK doesn't differentiate — it just sends to the entity name
        var sender = _client.CreateSender(queueName);
        try
        {
            message.OrderId = $"ORD-{DateTime.Now:yyyyMMdd}-{Guid.NewGuid().ToString()[..6].ToUpper()}";
            message.CreatedAt = DateTime.UtcNow;

            var json = JsonSerializer.Serialize(message);
            var sbMessage = new ServiceBusMessage(json)
            {
                ContentType = "application/json",
                MessageId = message.OrderId,
                Subject = message.QueueName,
                TimeToLive = TimeSpan.FromHours(24),

                // Session ID enables FIFO ordering within a session
                // All messages with same SessionId are processed in order
                // Uncomment below for ordered processing:
                // SessionId = message.CustomerEmail,

                ApplicationProperties =
                {
                    ["CustomerName"] = message.CustomerName,
                    ["TotalAmount"] = (double)message.TotalAmount,
                    ["Source"] = "WebApp"
                }
            };

            await sender.SendMessageAsync(sbMessage);
            _logger.LogInformation("Queue message {OrderId} sent to '{Queue}'", message.OrderId, queueName);
        }
        finally
        {
            await sender.DisposeAsync();
        }
    }

    public async ValueTask DisposeAsync()
    {
        await _client.DisposeAsync();
    }
}
