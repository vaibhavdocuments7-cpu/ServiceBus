// ============================================================================
// ServiceBusProducer.cs - Message Producer Service
// ============================================================================
// PURPOSE:
//   Sends messages to Azure Service Bus TOPICS.
//   This is the PRODUCER in the Producer-Consumer pattern.
//
// FLOW:
//   User fills form → Controller calls Producer → Producer sends to Topic
//                                                        ↓
//                                              Topic routes to Subscriptions
//                                                        ↓
//                                              Consumer picks up message
//
// KEY CONCEPTS:
//
// 1. ServiceBusClient:
//    - Entry point to Azure Service Bus
//    - Thread-safe, should be SINGLETON (one per app)
//    - WHY: Creating new connections is expensive (TCP handshake)
//    - WHAT IF NOT: Connection leak, port exhaustion, app crashes
//
// 2. ServiceBusSender:
//    - Sends messages to a specific Topic/Queue
//    - Created from ServiceBusClient
//    - Should be disposed after use
//
// 3. ServiceBusMessage:
//    - The actual message envelope
//    - Body: Your JSON data
//    - ContentType: "application/json" (tells consumer how to parse)
//    - Subject: Category label (helps with filtering)
//    - MessageId: Unique ID (used for deduplication)
//    - TimeToLive: How long message stays if not consumed
//    - ScheduledEnqueueTime: Delay delivery (send now, deliver later)
//
// 4. Retry Policy:
//    - WHY: Network is unreliable (temporary failures happen)
//    - Service Bus SDK has BUILT-IN retry (exponential backoff)
//    - Default: 3 retries with exponential delay
//    - WHAT IF NOT: First network blip = message lost
//
// 5. Topic vs Queue:
//    ┌──────────────────────────────────────────────────────┐
//    │  QUEUE (Point-to-Point):                             │
//    │    Producer → Queue → ONE Consumer                   │
//    │    Use when: Only one service should process message  │
//    │                                                      │
//    │  TOPIC (Pub/Sub):                                    │
//    │    Producer → Topic → Subscription1 → Consumer1      │
//    │                     → Subscription2 → Consumer2      │
//    │    Use when: Multiple services need same message      │
//    └──────────────────────────────────────────────────────┘
//
// WHAT HAPPENS IF PRODUCER FAILS:
//   - Message is NOT sent → User sees error on UI
//   - No data loss (message was never in Service Bus)
//   - Retry policy handles temporary failures automatically
// ============================================================================

using Azure.Messaging.ServiceBus;
using Microsoft.Extensions.Options;
using ServiceBusDemo.Web.Models;
using System.Text.Json;

namespace ServiceBusDemo.Web.Services;

// --------------------------------------------------------------------------
// Interface: Abstraction for dependency injection and testability
// WHY: Controllers depend on interface, not concrete class
//      → Easy to mock in unit tests
//      → Easy to swap implementation (e.g., use RabbitMQ instead)
// --------------------------------------------------------------------------
public interface IServiceBusProducer
{
    /// <summary>
    /// Sends a job message to the appropriate Service Bus topic
    /// </summary>
    Task SendMessageAsync(JobMessage message);

    /// <summary>
    /// Sends a batch of messages (more efficient for multiple messages)
    /// </summary>
    Task SendBatchAsync(IEnumerable<JobMessage> messages, string topicName);

    /// <summary>
    /// Sends a scheduled message (delivered at a future time)
    /// </summary>
    Task SendScheduledMessageAsync(JobMessage message, DateTimeOffset scheduledTime);
}

// --------------------------------------------------------------------------
// Implementation: Concrete producer that talks to Azure Service Bus
// --------------------------------------------------------------------------
public class ServiceBusProducer : IServiceBusProducer, IAsyncDisposable
{
    private readonly ServiceBusClient _client;
    private readonly ServiceBusConfig _config;
    private readonly ILogger<ServiceBusProducer> _logger;

    public ServiceBusProducer(IOptions<ServiceBusConfig> config, ILogger<ServiceBusProducer> logger)
    {
        _config = config.Value;
        _logger = logger;

        // ----------------------------------------------------------------
        // ServiceBusClient with Retry Options
        // ----------------------------------------------------------------
        // WHY configure retry:
        //   - Network issues are TEMPORARY (DNS failure, timeout)
        //   - Without retry, one blip = lost message
        //   - Exponential backoff prevents overwhelming the server
        //
        // WHAT HAPPENS IF NOT CONFIGURED:
        //   - SDK uses DEFAULT retry (3 attempts, exponential)
        //   - Default is usually fine, but custom gives you control
        // ----------------------------------------------------------------
        var clientOptions = new ServiceBusClientOptions
        {
            RetryOptions = new ServiceBusRetryOptions
            {
                // How many times to retry before giving up
                MaxRetries = 3,

                // Wait time between retries (increases exponentially)
                // 1st retry: ~2 sec, 2nd: ~4 sec, 3rd: ~8 sec
                Delay = TimeSpan.FromSeconds(2),

                // Maximum delay between retries (cap the backoff)
                MaxDelay = TimeSpan.FromSeconds(30),

                // Exponential = each retry waits longer (recommended)
                // Fixed = same delay every time
                Mode = ServiceBusRetryMode.Exponential,

                // Total time allowed for all retries combined
                TryTimeout = TimeSpan.FromSeconds(60)
            },

            // Transport type: AMQP (default) or AMQP over WebSockets
            // Use WebSockets if port 5671 is blocked by firewall
            TransportType = ServiceBusTransportType.AmqpTcp
        };

        _client = new ServiceBusClient(_config.ConnectionString, clientOptions);
    }

    // ====================================================================
    // SendMessageAsync - Send single message to topic
    // ====================================================================
    public async Task SendMessageAsync(JobMessage message)
    {
        // Resolve which topic to send to based on user's selection
        var topicName = ResolveTopicName(message.TopicName);

        // Create a sender for that specific topic
        var sender = _client.CreateSender(topicName);
        try
        {
            // Serialize the message to JSON
            var jsonBody = JsonSerializer.Serialize(message);

            // --------------------------------------------------------
            // Create ServiceBusMessage with metadata
            // --------------------------------------------------------
            var serviceBusMessage = new ServiceBusMessage(jsonBody)
            {
                // Tells consumer how to deserialize the body
                ContentType = "application/json",

                // Subject = label for filtering
                // Subscriptions can filter by Subject to receive only specific messages
                // Example: Subscription with filter "Subject = 'hr'" gets only HR messages
                Subject = message.TopicName,

                // Unique ID prevents duplicate processing
                // If same MessageId is sent within deduplication window, 2nd is ignored
                MessageId = message.Id,

                // How long message lives in topic before being auto-deleted
                // If no consumer picks it up in 24 hours, it's gone
                // WHAT IF NOT SET: Uses topic's default TTL (can be days or infinite)
                TimeToLive = TimeSpan.FromHours(24),

                // Custom properties for filtering and routing
                // Subscriptions can use SQL-like filters on these properties
                // Example filter: "Department = 'Finance' AND Amount > 10000"
                ApplicationProperties =
                {
                    ["Department"] = message.Department,
                    ["Amount"] = (double)message.Amount,
                    ["Source"] = "WebApp",
                    ["Priority"] = message.Amount > 10000 ? "High" : "Normal"
                }
            };

            // Send the message
            await sender.SendMessageAsync(serviceBusMessage);

            _logger.LogInformation(
                "Message {MessageId} sent to topic '{Topic}' | Name: {Name} | Amount: {Amount}",
                message.Id, topicName, message.Name, message.Amount);
        }
        catch (ServiceBusException ex) when (ex.Reason == ServiceBusFailureReason.ServiceBusy)
        {
            // Service Bus is throttling us - too many requests
            _logger.LogWarning("Service Bus is busy. Message {Id} will be retried by SDK.", message.Id);
            throw;
        }
        catch (ServiceBusException ex) when (ex.Reason == ServiceBusFailureReason.MessagingEntityNotFound)
        {
            // Topic doesn't exist - need to create it in Azure first
            _logger.LogError("Topic '{Topic}' not found! Create it in Azure Portal first.", topicName);
            throw new InvalidOperationException($"Topic '{topicName}' does not exist. Please create it in Azure Service Bus.", ex);
        }
        finally
        {
            // Always dispose the sender to free resources
            await sender.DisposeAsync();
        }
    }

    // ====================================================================
    // SendBatchAsync - Send multiple messages efficiently
    // ====================================================================
    // WHY USE BATCH:
    //   - Sending 100 messages one-by-one = 100 network calls
    //   - Sending 100 messages as batch = 1 network call
    //   - Batch is ATOMIC: all succeed or all fail
    //
    // WHAT IF NOT USED:
    //   - More network overhead
    //   - Slower for bulk operations
    //   - Possible partial failures (some sent, some not)
    // ====================================================================
    public async Task SendBatchAsync(IEnumerable<JobMessage> messages, string topicName)
    {
        var resolvedTopic = ResolveTopicName(topicName);
        var sender = _client.CreateSender(resolvedTopic);

        try
        {
            // CreateMessageBatchAsync creates a batch that respects size limits
            using var messageBatch = await sender.CreateMessageBatchAsync();

            foreach (var message in messages)
            {
                var json = JsonSerializer.Serialize(message);
                var sbMessage = new ServiceBusMessage(json)
                {
                    ContentType = "application/json",
                    Subject = message.TopicName,
                    MessageId = message.Id
                };

                // TryAddMessage returns false if batch is full (256KB limit)
                if (!messageBatch.TryAddMessage(sbMessage))
                {
                    // Batch is full - send current batch and create new one
                    _logger.LogWarning("Batch full. Sending partial batch of {Count} messages.", messageBatch.Count);
                    await sender.SendMessagesAsync(messageBatch);
                    // Note: In production, create a new batch and continue
                    throw new InvalidOperationException("Message too large for batch. Split into smaller messages.");
                }
            }

            // Send the batch
            await sender.SendMessagesAsync(messageBatch);
            _logger.LogInformation("Batch of {Count} messages sent to '{Topic}'", messageBatch.Count, resolvedTopic);
        }
        finally
        {
            await sender.DisposeAsync();
        }
    }

    // ====================================================================
    // SendScheduledMessageAsync - Send now, deliver later
    // ====================================================================
    // USE CASES:
    //   - "Send salary notification at 9 AM tomorrow"
    //   - "Process this transaction after 30 minutes cooling period"
    //   - "Remind HR about pending approvals every Monday"
    //
    // HOW IT WORKS:
    //   Message is stored in Service Bus but NOT visible to consumers
    //   until the scheduled time arrives.
    //
    // WHAT IF NOT USED:
    //   - You'd need a separate scheduler (Hangfire, CRON) + database
    //   - More infrastructure to manage
    // ====================================================================
    public async Task SendScheduledMessageAsync(JobMessage message, DateTimeOffset scheduledTime)
    {
        var topicName = ResolveTopicName(message.TopicName);
        var sender = _client.CreateSender(topicName);

        try
        {
            var json = JsonSerializer.Serialize(message);
            var sbMessage = new ServiceBusMessage(json)
            {
                ContentType = "application/json",
                Subject = message.TopicName,
                MessageId = message.Id,

                // This is the key: message won't be delivered until this time
                ScheduledEnqueueTime = scheduledTime
            };

            // Returns a sequence number that can be used to cancel the scheduled message
            var sequenceNumber = await sender.ScheduleMessageAsync(sbMessage, scheduledTime);

            _logger.LogInformation(
                "Scheduled message {Id} for {Time}. Sequence: {Seq}",
                message.Id, scheduledTime, sequenceNumber);
        }
        finally
        {
            await sender.DisposeAsync();
        }
    }

    // ====================================================================
    // Helper: Resolve topic name from user selection
    // ====================================================================
    private string ResolveTopicName(string topicSelection)
    {
        return topicSelection.ToLower() switch
        {
            "account" => _config.AccountTopicName,
            "hr" => _config.HrTopicName,
            "transaction" => _config.TransactionTopicName,
            _ => throw new ArgumentException(
                $"Invalid topic '{topicSelection}'. Valid options: account, hr, transaction")
        };
    }

    // ====================================================================
    // Cleanup: Dispose Service Bus client connection
    // ====================================================================
    // WHY IAsyncDisposable:
    //   - ServiceBusClient holds AMQP connections (TCP sockets)
    //   - If not disposed, connections leak → port exhaustion → app crashes
    //   - .NET DI container auto-calls DisposeAsync on app shutdown
    // ====================================================================
    public async ValueTask DisposeAsync()
    {
        await _client.DisposeAsync();
    }
}
