// ============================================================================
// QueueMessageModel.cs - Model for Queue (Point-to-Point) messaging
// ============================================================================
// PURPOSE:
//   Send messages to a QUEUE instead of a TOPIC.
//
// KEY DIFFERENCE:
//   QUEUE: One message → ONE consumer processes it (competing consumers)
//   TOPIC: One message → ALL subscribers get a copy
//
// WHEN TO USE QUEUE:
//   - Order processing (only one service should handle each order)
//   - Task assignment (assign to first available worker)
//   - Email sending (don't want duplicate emails)
//
// WHEN TO USE TOPIC:
//   - Notifications (multiple services need to know about an event)
//   - Event broadcasting (audit log + analytics + email all need the event)
// ============================================================================

namespace ServiceBusDemo.Web.Models;

public class QueueMessageModel
{
    /// <summary>
    /// Which queue to send to: "order" or "notification"
    /// </summary>
    public string QueueName { get; set; } = string.Empty;

    public string OrderId { get; set; } = string.Empty;
    public string CustomerName { get; set; } = string.Empty;
    public string CustomerEmail { get; set; } = string.Empty;
    public string ProductName { get; set; } = string.Empty;
    public decimal TotalAmount { get; set; }
    public int Quantity { get; set; } = 1;
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
}
