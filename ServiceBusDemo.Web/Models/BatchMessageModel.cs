// ============================================================================
// BatchMessageModel.cs - Model for sending multiple messages at once
// ============================================================================
// PURPOSE:
//   Send multiple messages in a SINGLE network call for efficiency.
//
// WHY BATCH:
//   - 100 individual sends = 100 network round-trips = slow
//   - 1 batch send with 100 messages = 1 network round-trip = fast
//   - Batch is ATOMIC: all succeed or all fail
//
// LIMITS:
//   - Max batch size: 256 KB (Standard), 100 MB (Premium)
//   - If a message doesn't fit, TryAddMessage returns false
//
// WHAT IF NOT USED:
//   - Higher latency for bulk operations
//   - More network overhead
//   - Partial failures possible (some sent, some not)
// ============================================================================

namespace ServiceBusDemo.Web.Models;

public class BatchMessageModel
{
    public string TopicName { get; set; } = string.Empty;
    public string Department { get; set; } = string.Empty;

    /// <summary>
    /// How many messages to generate and send as a batch
    /// </summary>
    public int MessageCount { get; set; } = 5;

    /// <summary>
    /// Prefix for generated names (e.g., "Employee" → Employee-1, Employee-2...)
    /// </summary>
    public string NamePrefix { get; set; } = "Employee";

    /// <summary>
    /// Base amount (each message gets a slightly different amount)
    /// </summary>
    public decimal BaseAmount { get; set; } = 1000;
}
