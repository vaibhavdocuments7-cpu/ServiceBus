// ============================================================================
// ScheduledMessageModel.cs - Model for scheduling messages for future delivery
// ============================================================================
// PURPOSE:
//   Allows user to send a message NOW that gets DELIVERED LATER.
//   The message sits in Service Bus invisibly until ScheduledTime arrives.
//
// USE CASES:
//   - "Send salary notification at 9 AM tomorrow"
//   - "Process refund after 24-hour cooling period"
//   - "Send reminder email in 30 minutes"
//
// HOW IT WORKS:
//   1. Producer sends message with ScheduledEnqueueTime
//   2. Service Bus stores it but does NOT deliver
//   3. At scheduled time → message becomes visible to consumers
//   4. Consumer processes normally
//
// WHY NOT USE A CRON JOB/SCHEDULER INSTEAD:
//   - No separate infrastructure needed (no Hangfire, no Windows Scheduler)
//   - Message survives app restarts (stored in Service Bus)
//   - Built-in retry and dead letter support
// ============================================================================

namespace ServiceBusDemo.Web.Models;

public class ScheduledMessageModel
{
    public string TopicName { get; set; } = string.Empty;
    public string Name { get; set; } = string.Empty;
    public string Email { get; set; } = string.Empty;
    public string Department { get; set; } = string.Empty;
    public decimal Amount { get; set; }
    public string Description { get; set; } = string.Empty;

    /// <summary>
    /// When to deliver the message (local time, converted to UTC internally)
    /// </summary>
    public DateTime ScheduledTime { get; set; } = DateTime.Now.AddMinutes(5);
}
