// ============================================================================
// JobMessage.cs - Message Payload Model
// ============================================================================
// PURPOSE:
//   Defines the structure of the message that gets pushed to Azure Service Bus.
//   This SAME model is used by both Producer (Web) and Consumer (Console).
//
// FIELDS EXPLAINED:
//   TopicName   → Determines WHICH topic to send to (account/hr/transaction)
//   Id          → Unique message identifier (used for deduplication)
//   Name        → Person's name (employee/customer)
//   Email       → Contact email
//   Department  → Which department this job belongs to
//   Amount      → Monetary value (salary for HR, balance for Account, etc.)
//   Description → What this job is about
//   CreatedAt   → Timestamp for tracking when message was created
//
// WHY NEEDED:
//   - Structured message format ensures Producer and Consumer speak same language
//   - JSON serialization needs a class to serialize/deserialize
//   - Without this, you'd send raw strings (error-prone, no type safety)
//
// WHAT HAPPENS IF NOT USED:
//   - Producer sends random JSON → Consumer can't parse it
//   - No IntelliSense, no compile-time checking
//   - Debugging becomes nightmare (what field is missing?)
// ============================================================================

namespace ServiceBusDemo.Web.Models;

public class JobMessage
{
    /// <summary>
    /// Which topic to route this message to: "account", "hr", or "transaction"
    /// </summary>
    public string TopicName { get; set; } = string.Empty;

    /// <summary>
    /// Unique identifier - used by Service Bus for deduplication
    /// If same ID is sent twice, Service Bus can detect duplicate
    /// </summary>
    public string Id { get; set; } = Guid.NewGuid().ToString();

    /// <summary>
    /// Person's name associated with this job
    /// </summary>
    public string Name { get; set; } = string.Empty;

    /// <summary>
    /// Contact email for notifications
    /// </summary>
    public string Email { get; set; } = string.Empty;

    /// <summary>
    /// Department: Finance, Engineering, HR, etc.
    /// </summary>
    public string Department { get; set; } = string.Empty;

    /// <summary>
    /// Monetary amount: salary, transaction amount, account balance
    /// </summary>
    public decimal Amount { get; set; }

    /// <summary>
    /// Human-readable description of what this job does
    /// </summary>
    public string Description { get; set; } = string.Empty;

    /// <summary>
    /// UTC timestamp when this message was created
    /// </summary>
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
}
