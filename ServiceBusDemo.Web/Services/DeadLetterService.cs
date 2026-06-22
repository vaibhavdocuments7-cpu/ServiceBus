// ============================================================================
// DeadLetterService.cs - Read and manage Dead Letter Queue messages
// ============================================================================
// PURPOSE:
//   Peek at messages in the Dead Letter Queue (DLQ) for investigation.
//   DLQ messages are failed messages that need manual attention.
//
// DEAD LETTER QUEUE EXPLAINED:
//   ┌─────────────────────────────────────────────────────────┐
//   │  Normal message flow:                                    │
//   │    Producer → Topic/Queue → Consumer → Complete ✅       │
//   │                                                          │
//   │  Failed message flow:                                    │
//   │    Producer → Topic/Queue → Consumer → Fail ❌           │
//   │                                       → Retry (10x)     │
//   │                                       → Still fails     │
//   │                                       → DLQ 💀          │
//   │                                                          │
//   │  DLQ path for topic subscription:                        │
//   │    {topic}/Subscriptions/{sub}/$DeadLetterQueue          │
//   │                                                          │
//   │  DLQ path for queue:                                     │
//   │    {queue}/$DeadLetterQueue                              │
//   └─────────────────────────────────────────────────────────┘
//
// WHY MONITOR DLQ:
//   - Failed messages contain valuable data (customer orders, payments)
//   - Understanding WHY they failed helps fix bugs
//   - Resubmitting fixed messages prevents data loss
//
// WHAT IF NOT MONITORED:
//   - Silent data loss (messages disappear without anyone knowing)
//   - Customer orders never processed
//   - No visibility into system failures
// ============================================================================

using Azure.Messaging.ServiceBus;
using Microsoft.Extensions.Options;
using ServiceBusDemo.Web.Models;

namespace ServiceBusDemo.Web.Services;

public interface IDeadLetterService
{
    Task<List<DeadLetterMessage>> PeekDeadLettersAsync(string topicName, string subscriptionName, int maxMessages = 10);
    Task<List<DeadLetterMessage>> PeekQueueDeadLettersAsync(string queueName, int maxMessages = 10);
}

public class DeadLetterService : IDeadLetterService, IAsyncDisposable
{
    private readonly ServiceBusClient _client;
    private readonly ServiceBusConfig _config;

    public DeadLetterService(IOptions<ServiceBusConfig> config)
    {
        _config = config.Value;
        _client = new ServiceBusClient(_config.ConnectionString);
    }

    // ====================================================================
    // Peek DLQ messages from a TOPIC SUBSCRIPTION
    // ====================================================================
    // PEEK = read without removing (just look at what's there)
    // RECEIVE = read and lock (you must Complete or Abandon)
    //
    // We use Peek here because the UI just wants to DISPLAY the messages
    // without consuming them. The admin can then decide what to do.
    // ====================================================================
    public async Task<List<DeadLetterMessage>> PeekDeadLettersAsync(
        string topicName, string subscriptionName, int maxMessages = 10)
    {
        var messages = new List<DeadLetterMessage>();

        // Create a receiver specifically for the Dead Letter sub-queue
        var receiver = _client.CreateReceiver(
            topicName,
            subscriptionName,
            new ServiceBusReceiverOptions
            {
                SubQueue = SubQueue.DeadLetter // ← This targets the DLQ
            });

        try
        {
            // PeekMessagesAsync reads WITHOUT removing or locking
            var peekedMessages = await receiver.PeekMessagesAsync(maxMessages);

            foreach (var msg in peekedMessages)
            {
                messages.Add(new DeadLetterMessage
                {
                    MessageId = msg.MessageId,
                    Body = msg.Body.ToString(),
                    DeadLetterReason = msg.DeadLetterReason ?? "Unknown",
                    DeadLetterErrorDescription = msg.DeadLetterErrorDescription ?? "No description",
                    Subject = msg.Subject ?? "N/A",
                    EntityPath = $"{topicName}/{subscriptionName}",
                    DeliveryCount = (int)msg.DeliveryCount,
                    EnqueuedTime = msg.EnqueuedTime,
                    SequenceNumber = msg.SequenceNumber
                });
            }
        }
        catch (ServiceBusException ex) when (ex.Reason == ServiceBusFailureReason.MessagingEntityNotFound)
        {
            // Topic/subscription doesn't exist — not an error, just empty
        }
        finally
        {
            await receiver.DisposeAsync();
        }

        return messages;
    }

    // ====================================================================
    // Peek DLQ messages from a QUEUE
    // ====================================================================
    public async Task<List<DeadLetterMessage>> PeekQueueDeadLettersAsync(
        string queueName, int maxMessages = 10)
    {
        var messages = new List<DeadLetterMessage>();

        var receiver = _client.CreateReceiver(
            queueName,
            new ServiceBusReceiverOptions
            {
                SubQueue = SubQueue.DeadLetter
            });

        try
        {
            var peekedMessages = await receiver.PeekMessagesAsync(maxMessages);

            foreach (var msg in peekedMessages)
            {
                messages.Add(new DeadLetterMessage
                {
                    MessageId = msg.MessageId,
                    Body = msg.Body.ToString(),
                    DeadLetterReason = msg.DeadLetterReason ?? "Unknown",
                    DeadLetterErrorDescription = msg.DeadLetterErrorDescription ?? "No description",
                    Subject = msg.Subject ?? "N/A",
                    EntityPath = queueName,
                    DeliveryCount = (int)msg.DeliveryCount,
                    EnqueuedTime = msg.EnqueuedTime,
                    SequenceNumber = msg.SequenceNumber
                });
            }
        }
        catch (ServiceBusException ex) when (ex.Reason == ServiceBusFailureReason.MessagingEntityNotFound)
        {
            // Queue doesn't exist
        }
        finally
        {
            await receiver.DisposeAsync();
        }

        return messages;
    }

    public async ValueTask DisposeAsync()
    {
        await _client.DisposeAsync();
    }
}
