// ============================================================================
// DeadLetterMessage.cs - Model for displaying Dead Letter Queue messages
// ============================================================================
// PURPOSE:
//   Represents a message that FAILED processing and was moved to DLQ.
//
// WHY MESSAGES GO TO DLQ:
//   1. MaxDeliveryCount exceeded (too many retries, default: 10)
//   2. TTL expired (message sat too long without being consumed)
//   3. Explicitly dead-lettered by consumer code (bad format, invalid data)
//
// WHAT TO DO WITH DLQ MESSAGES:
//   - Investigate WHY it failed (check Reason + ErrorDescription)
//   - Fix the issue (bad data? consumer bug? missing dependency?)
//   - Resubmit the message to the original queue/topic
//   - OR delete if it's no longer relevant
// ============================================================================

namespace ServiceBusDemo.Web.Models;

public class DeadLetterMessage
{
    public string MessageId { get; set; } = string.Empty;
    public string Body { get; set; } = string.Empty;
    public string DeadLetterReason { get; set; } = string.Empty;
    public string DeadLetterErrorDescription { get; set; } = string.Empty;
    public string Subject { get; set; } = string.Empty;
    public string EntityPath { get; set; } = string.Empty;
    public int DeliveryCount { get; set; }
    public DateTimeOffset EnqueuedTime { get; set; }
    public long SequenceNumber { get; set; }
}
