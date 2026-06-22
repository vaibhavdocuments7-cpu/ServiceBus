// ============================================================================
// Program.cs - Service Bus CONSUMER (Topic Subscription Listener)
// ============================================================================
// PURPOSE:
//   Console application that LISTENS to Azure Service Bus topics via
//   subscriptions and processes incoming messages.
//   This is the CONSUMER in the Producer-Consumer pattern.
//
// ARCHITECTURE:
//   ┌──────────────┐     ┌─────────────────┐     ┌──────────────────┐
//   │  Web App      │     │  Service Bus     │     │  This Consumer   │
//   │  (Producer)   │────→│  Topics          │────→│  (Listener)      │
//   │               │     │                  │     │                  │
//   │  Sends JSON   │     │  account-topic   │     │  Reads JSON      │
//   │  messages     │     │  hr-topic        │     │  Processes data   │
//   │               │     │  transaction-t.  │     │  Completes msg    │
//   └──────────────┘     └─────────────────┘     └──────────────────┘
//
// KEY CONCEPTS:
//
// 1. ServiceBusProcessor:
//    - Long-running message pump that continuously listens for messages
//    - WHY: Don't need manual polling loop (while(true) { receive... })
//    - Handles connection management, reconnection, error recovery
//    - WHAT IF NOT USED: You'd need to write polling logic + error handling
//
// 2. AutoCompleteMessages = false:
//    - YOU decide when to mark message as processed
//    - CompleteMessageAsync() → removes from subscription (success)
//    - AbandonMessageAsync() → puts back in queue (retry later)
//    - DeadLetterMessageAsync() → moves to Dead Letter Queue (permanent failure)
//    - WHY: Prevents data loss. If app crashes mid-processing, message retries
//    - WHAT IF true: Message removed immediately upon receipt. If crash → LOST!
//
// 3. MaxConcurrentCalls:
//    - How many messages to process simultaneously
//    - MaxConcurrentCalls = 2 means 2 threads processing in parallel
//    - Higher = more throughput but more CPU/memory
//    - WHAT IF too high: Can overwhelm downstream systems (DB, API)
//    - WHAT IF 1: Sequential processing (safe but slow)
//
// 4. Dead Letter Queue (DLQ):
//    - Special sub-queue where FAILED messages go
//    - Messages go to DLQ when:
//      a) Max delivery count exceeded (default: 10 attempts)
//      b) Message TTL expired
//      c) You explicitly call DeadLetterMessageAsync()
//    - WHY: So failed messages don't block the queue forever
//    - DLQ path: "topic/subscriptions/sub-name/$deadletterqueue"
//    - WHAT IF NOT MONITORED: Failed messages pile up silently
//
// 5. Message Settlement:
//    ┌────────────────────────────────────────────────────────┐
//    │  Message received by Consumer                          │
//    │      ↓                                                 │
//    │  Process successfully?                                 │
//    │      YES → CompleteMessageAsync()  → REMOVED from sub  │
//    │      NO  → Temporary error?                            │
//    │              YES → AbandonMessageAsync() → RETRY later │
//    │              NO  → DeadLetterMessageAsync() → DLQ      │
//    └────────────────────────────────────────────────────────┘
//
// 6. Subscription Filters (configured in Azure):
//    - Default: All messages from topic go to all subscriptions
//    - SQL Filter: "Department = 'Finance' AND Amount > 10000"
//    - Correlation Filter: Match on Subject, MessageId, etc.
//    - WHY: One topic, different subscribers get different messages
//    - Example: HR subscription only gets HR-related messages
// ============================================================================

using Azure.Messaging.ServiceBus;
using Microsoft.Extensions.Configuration;
using System.Text.Json;

Console.WriteLine("╔══════════════════════════════════════════════════════════╗");
Console.WriteLine("║   Azure Service Bus Consumer - Topic Subscription       ║");
Console.WriteLine("║   Listens to: account-topic, hr-topic, transaction-topic║");
Console.WriteLine("╚══════════════════════════════════════════════════════════╝");
Console.WriteLine();

// ────────────────────────────────────────────────────────────
// 1. LOAD CONFIGURATION
// ────────────────────────────────────────────────────────────
// Reads appsettings.json for Service Bus connection string and topic names
// WHY separate config file: Don't hardcode connection strings in code
// WHAT IF hardcoded: Can't change without recompiling + security risk
var config = new ConfigurationBuilder()
    .SetBasePath(Directory.GetCurrentDirectory())
    .AddJsonFile("appsettings.json", optional: false)
    .Build();

var connectionString = config["ServiceBus:ConnectionString"]
    ?? throw new InvalidOperationException("ServiceBus:ConnectionString not configured in appsettings.json");

// ────────────────────────────────────────────────────────────
// 2. DEFINE TOPICS AND SUBSCRIPTIONS
// ────────────────────────────────────────────────────────────
// Each topic has a subscription that this consumer listens on
// In Azure, you need to CREATE these before running:
//   - Topic: account-topic → Subscription: account-subscription
//   - Topic: hr-topic → Subscription: hr-subscription
//   - Topic: transaction-topic → Subscription: transaction-subscription
//
// SUBSCRIPTION EXPLAINED:
//   Topic is like a TV channel (broadcasts messages)
//   Subscription is like a DVR (records messages for a specific consumer)
//   Multiple subscriptions can listen to same topic independently
var topics = new[]
{
    new { TopicName = config["ServiceBus:AccountTopicName"] ?? "account-topic", SubscriptionName = "account-subscription" },
    new { TopicName = config["ServiceBus:HrTopicName"] ?? "hr-topic", SubscriptionName = "hr-subscription" },
    new { TopicName = config["ServiceBus:TransactionTopicName"] ?? "transaction-topic", SubscriptionName = "transaction-subscription" }
};

// ────────────────────────────────────────────────────────────
// 3. CREATE SERVICE BUS CLIENT
// ────────────────────────────────────────────────────────────
// Same retry options as Producer for consistency
var clientOptions = new ServiceBusClientOptions
{
    RetryOptions = new ServiceBusRetryOptions
    {
        MaxRetries = 3,
        Delay = TimeSpan.FromSeconds(2),
        MaxDelay = TimeSpan.FromSeconds(30),
        Mode = ServiceBusRetryMode.Exponential
    }
};

var client = new ServiceBusClient(connectionString, clientOptions);
var processors = new List<ServiceBusProcessor>();

// ────────────────────────────────────────────────────────────
// 4. CREATE PROCESSORS FOR EACH TOPIC/SUBSCRIPTION
// ────────────────────────────────────────────────────────────
foreach (var topic in topics)
{
    // --------------------------------------------------------
    // Processor Options
    // --------------------------------------------------------
    var processorOptions = new ServiceBusProcessorOptions
    {
        // ⚠️ CRITICAL: false = YOU control when message is removed
        // true = message removed as soon as callback starts (dangerous!)
        // If your processing crashes with true → message is LOST
        // With false → message goes back to queue for retry
        AutoCompleteMessages = false,

        // How many messages to process at the same time
        // 2 = moderate parallelism (safe for most scenarios)
        // Increase for high-throughput, decrease for ordered processing
        MaxConcurrentCalls = 2,

        // How long to wait for a message before checking again
        // Shorter = more responsive, but more network calls
        MaxAutoLockRenewalDuration = TimeSpan.FromMinutes(5),

        // PrefetchCount: How many messages to pre-fetch into local buffer
        // Higher = faster processing (less network), but more memory
        // 0 = fetch one at a time (safest, slowest)
        PrefetchCount = 10,

        // ReceiveMode:
        // PeekLock (default): Message locked while processing, then Complete/Abandon
        // ReceiveAndDelete: Message deleted immediately on receive (NO retry possible!)
        // ALWAYS use PeekLock for reliable processing
        ReceiveMode = ServiceBusReceiveMode.PeekLock
    };

    var processor = client.CreateProcessor(topic.TopicName, topic.SubscriptionName, processorOptions);

    // ────────────────────────────────────────────────────
    // MESSAGE HANDLER: Called when a new message arrives
    // ────────────────────────────────────────────────────
    processor.ProcessMessageAsync += async args =>
    {
        try
        {
            var body = args.Message.Body.ToString();
            var message = JsonSerializer.Deserialize<JobMessage>(body);

            // Color-code by topic for visual clarity in console
            Console.ForegroundColor = topic.TopicName switch
            {
                "account-topic" => ConsoleColor.Cyan,
                "hr-topic" => ConsoleColor.Green,
                "transaction-topic" => ConsoleColor.Yellow,
                _ => ConsoleColor.White
            };

            Console.WriteLine($"\n╔══ [{DateTime.Now:HH:mm:ss}] Message received on: {topic.TopicName} ══╗");
            Console.WriteLine($"║  ID:          {message?.Id}");
            Console.WriteLine($"║  Name:        {message?.Name}");
            Console.WriteLine($"║  Email:       {message?.Email}");
            Console.WriteLine($"║  Department:  {message?.Department}");
            Console.WriteLine($"║  Amount:      {message?.Amount:C}");
            Console.WriteLine($"║  Description: {message?.Description}");
            Console.WriteLine($"║  Created:     {message?.CreatedAt:yyyy-MM-dd HH:mm:ss UTC}");
            Console.WriteLine($"║  Delivery #:  {args.Message.DeliveryCount}");
            Console.WriteLine($"╚══════════════════════════════════════════════════════════════╝");
            Console.ResetColor();

            // ──────────────────────────────────────────────
            // COMPLETE: Message processed successfully
            // ──────────────────────────────────────────────
            // This REMOVES the message from the subscription
            // If you don't call this (and AutoComplete is false):
            //   → Lock expires → Message becomes visible again → Redelivered
            //   → After MaxDeliveryCount (default 10) → Goes to Dead Letter Queue
            await args.CompleteMessageAsync(args.Message);
        }
        catch (JsonException ex)
        {
            // ──────────────────────────────────────────────
            // DEAD LETTER: Message is permanently broken
            // ──────────────────────────────────────────────
            // Move to Dead Letter Queue because retrying won't fix bad JSON
            // DLQ stores the message for manual inspection
            Console.ForegroundColor = ConsoleColor.Red;
            Console.WriteLine($"\n❌ Invalid JSON in message. Moving to Dead Letter Queue.");
            Console.WriteLine($"   Error: {ex.Message}");
            Console.ResetColor();

            await args.DeadLetterMessageAsync(
                args.Message,
                deadLetterReason: "InvalidMessageFormat",
                deadLetterErrorDescription: $"Failed to deserialize JSON: {ex.Message}");
        }
        catch (Exception ex)
        {
            // ──────────────────────────────────────────────
            // ABANDON: Temporary failure, retry later
            // ──────────────────────────────────────────────
            // Message goes back to subscription and will be redelivered
            // DeliveryCount increments. After MaxDeliveryCount → DLQ
            Console.ForegroundColor = ConsoleColor.Red;
            Console.WriteLine($"\n⚠️ Processing failed (will retry). Error: {ex.Message}");
            Console.WriteLine($"   Delivery attempt: {args.Message.DeliveryCount}");
            Console.ResetColor();

            await args.AbandonMessageAsync(args.Message);
        }
    };

    // ────────────────────────────────────────────────────
    // ERROR HANDLER: Called for infrastructure errors
    // ────────────────────────────────────────────────────
    // This handles errors OUTSIDE of message processing:
    //   - Connection lost to Service Bus
    //   - Authentication failure
    //   - Topic/Subscription not found
    // The processor auto-reconnects for transient errors
    processor.ProcessErrorAsync += args =>
    {
        Console.ForegroundColor = ConsoleColor.Red;
        Console.WriteLine($"\n🔥 SERVICE BUS ERROR on {topic.TopicName}:");
        Console.WriteLine($"   Source:    {args.ErrorSource}");
        Console.WriteLine($"   Entity:   {args.EntityPath}");
        Console.WriteLine($"   Error:    {args.Exception.Message}");
        Console.ResetColor();
        return Task.CompletedTask;
    };

    // Start the processor (begins listening)
    await processor.StartProcessingAsync();
    processors.Add(processor);
    Console.WriteLine($"✅ Listening on topic: {topic.TopicName} → subscription: {topic.SubscriptionName}");
}

// ────────────────────────────────────────────────────────────
// 5. DEAD LETTER QUEUE PROCESSOR (OPTIONAL BUT RECOMMENDED)
// ────────────────────────────────────────────────────────────
// Monitors dead letter queues to alert about failed messages
// In production: Send alerts to email/Teams/PagerDuty
Console.WriteLine("\n📋 Starting Dead Letter Queue monitors...");

var dlqProcessors = new List<ServiceBusProcessor>();
foreach (var topic in topics)
{
    // SubQueue.DeadLetter tells the processor to read from DLQ
    var dlqProcessor = client.CreateProcessor(topic.TopicName, topic.SubscriptionName, new ServiceBusProcessorOptions
    {
        AutoCompleteMessages = false,
        MaxConcurrentCalls = 1,
        SubQueue = SubQueue.DeadLetter // ← This reads from Dead Letter Queue
    });

    dlqProcessor.ProcessMessageAsync += async args =>
    {
        Console.ForegroundColor = ConsoleColor.DarkRed;
        Console.WriteLine($"\n💀 DEAD LETTER on {topic.TopicName}:");
        Console.WriteLine($"   Reason:  {args.Message.DeadLetterReason}");
        Console.WriteLine($"   Error:   {args.Message.DeadLetterErrorDescription}");
        Console.WriteLine($"   Body:    {args.Message.Body.ToString()[..Math.Min(200, args.Message.Body.ToString().Length)]}");
        Console.WriteLine($"   Action:  Review and resubmit manually, or fix the issue");
        Console.ResetColor();

        // Complete to remove from DLQ after logging
        // In production: Save to database, send alert, then complete
        await args.CompleteMessageAsync(args.Message);
    };

    dlqProcessor.ProcessErrorAsync += args =>
    {
        // DLQ errors are usually not critical
        return Task.CompletedTask;
    };

    await dlqProcessor.StartProcessingAsync();
    dlqProcessors.Add(dlqProcessor);
}
Console.WriteLine("✅ Dead Letter Queue monitors active");

// ────────────────────────────────────────────────────────────
// 6. QUEUE LISTENERS (Point-to-Point)
// ────────────────────────────────────────────────────────────
// Unlike topics, queue messages go to only ONE consumer
// If multiple instances of this app run, they SHARE the queue
// (competing consumers pattern = automatic load balancing)
Console.WriteLine("\n📋 Starting Queue listeners...");

var queues = new[]
{
    new { QueueName = config["ServiceBus:OrderQueueName"] ?? "order-queue" },
    new { QueueName = config["ServiceBus:NotificationQueueName"] ?? "notification-queue" }
};

foreach (var queue in queues)
{
    var queueProcessor = client.CreateProcessor(queue.QueueName, new ServiceBusProcessorOptions
    {
        AutoCompleteMessages = false,
        MaxConcurrentCalls = 2,
        PrefetchCount = 5
    });

    queueProcessor.ProcessMessageAsync += async args =>
    {
        try
        {
            var body = args.Message.Body.ToString();

            Console.ForegroundColor = ConsoleColor.Magenta;
            Console.WriteLine($"\n╔══ [{DateTime.Now:HH:mm:ss}] QUEUE message on: {queue.QueueName} ══╗");
            Console.WriteLine($"║  MessageId:  {args.Message.MessageId}");
            Console.WriteLine($"║  Subject:    {args.Message.Subject}");
            Console.WriteLine($"║  Body:       {(body.Length > 150 ? body[..150] + "..." : body)}");
            Console.WriteLine($"║  Delivery #: {args.Message.DeliveryCount}");
            Console.WriteLine($"╚══════════════════════════════════════════════════════════════╝");
            Console.ResetColor();

            await args.CompleteMessageAsync(args.Message);
        }
        catch (Exception ex)
        {
            Console.ForegroundColor = ConsoleColor.Red;
            Console.WriteLine($"\n⚠️ Queue processing failed: {ex.Message}");
            Console.ResetColor();
            await args.AbandonMessageAsync(args.Message);
        }
    };

    queueProcessor.ProcessErrorAsync += args =>
    {
        if (args.Exception is ServiceBusException sbEx && sbEx.Reason == ServiceBusFailureReason.MessagingEntityNotFound)
        {
            // Queue doesn't exist yet — not a critical error
            return Task.CompletedTask;
        }
        Console.ForegroundColor = ConsoleColor.Red;
        Console.WriteLine($"\n🔥 QUEUE ERROR on {queue.QueueName}: {args.Exception.Message}");
        Console.ResetColor();
        return Task.CompletedTask;
    };

    await queueProcessor.StartProcessingAsync();
    processors.Add(queueProcessor);
    Console.WriteLine($"✅ Listening on queue: {queue.QueueName}");
}

// ────────────────────────────────────────────────────────────
// 7. KEEP RUNNING UNTIL USER STOPS
// ────────────────────────────────────────────────────────────
Console.WriteLine("\n══════════════════════════════════════════════════════════");
Console.WriteLine("🎧 Consumer is running and listening for messages...");
Console.WriteLine("   Listening on: 3 Topics + 2 Queues + DLQ monitors");
Console.WriteLine("   Press any key to stop gracefully.");
Console.WriteLine("══════════════════════════════════════════════════════════\n");

Console.ReadKey();

// ────────────────────────────────────────────────────────────
// 7. GRACEFUL SHUTDOWN
// ────────────────────────────────────────────────────────────
// WHY graceful: StopProcessingAsync waits for in-flight messages
// to finish before shutting down. Prevents message loss.
// WHAT IF NOT DONE: In-flight messages may be abandoned → redelivered
Console.WriteLine("\n⏳ Stopping processors gracefully...");

foreach (var processor in processors.Concat(dlqProcessors))
{
    await processor.StopProcessingAsync();
    await processor.DisposeAsync();
}
await client.DisposeAsync();

Console.WriteLine("👋 Consumer stopped. All connections closed.");

// ============================================================================
// Message model for deserialization (same structure as Web project)
// In production: Share this via a common NuGet package or shared project
// ============================================================================
public class JobMessage
{
    public string Id { get; set; } = string.Empty;
    public string TopicName { get; set; } = string.Empty;
    public string Name { get; set; } = string.Empty;
    public string Email { get; set; } = string.Empty;
    public string Department { get; set; } = string.Empty;
    public decimal Amount { get; set; }
    public string Description { get; set; } = string.Empty;
    public DateTime CreatedAt { get; set; }
}
