// ============================================================================
// ServiceBusConfig.cs - Configuration Model for Azure Service Bus
// ============================================================================
// PURPOSE:
//   Maps the "ServiceBus" section from appsettings.json to a strongly-typed class.
//   Used with IOptions<T> pattern for dependency injection.
//
// HOW IT WORKS:
//   appsettings.json:
//     "ServiceBus": {
//       "ConnectionString": "Endpoint=sb://...",
//       "AccountTopicName": "account-topic"
//     }
//   
//   Program.cs:
//     builder.Services.Configure<ServiceBusConfig>(config.GetSection("ServiceBus"));
//   
//   Service:
//     public MyService(IOptions<ServiceBusConfig> config) {
//       var connStr = config.Value.ConnectionString;  // ← Strongly typed!
//     }
//
// WHY NEEDED:
//   - Type safety: No magic strings like config["ServiceBus:ConnectionString"]
//   - IntelliSense support in IDE
//   - Easy to unit test (just create new ServiceBusConfig())
//   - Centralized configuration management
//
// WHAT HAPPENS IF NOT USED:
//   - Magic strings everywhere → typo in key name = runtime error
//   - No compile-time validation
//   - Configuration scattered across multiple files
//
// AZURE SERVICE BUS TOPICS EXPLAINED:
//   ┌─────────────────────────────────────────────────────────┐
//   │  Service Bus Namespace (your-namespace.servicebus.net) │
//   │                                                         │
//   │  ┌─────────────┐  ┌──────────┐  ┌──────────────────┐  │
//   │  │account-topic│  │ hr-topic │  │transaction-topic │  │
//   │  │  ┌────────┐ │  │ ┌──────┐ │  │ ┌──────────────┐ │  │
//   │  │  │sub-1   │ │  │ │sub-1 │ │  │ │sub-1         │ │  │
//   │  │  └────────┘ │  │ └──────┘ │  │ └──────────────┘ │  │
//   │  └─────────────┘  └──────────┘  └──────────────────┘  │
//   └─────────────────────────────────────────────────────────┘
// ============================================================================

namespace ServiceBusDemo.Web.Models;

public class ServiceBusConfig
{
    /// <summary>
    /// Connection string from Azure Portal → Service Bus → Shared access policies
    /// Format: "Endpoint=sb://your-namespace.servicebus.windows.net/;SharedAccessKeyName=...;SharedAccessKey=..."
    /// </summary>
    public string ConnectionString { get; set; } = string.Empty;

    /// <summary>
    /// Topic name for Account-related messages (balance updates, account creation)
    /// </summary>
    public string AccountTopicName { get; set; } = "account-topic";

    /// <summary>
    /// Topic name for HR-related messages (employee onboarding, salary changes)
    /// </summary>
    public string HrTopicName { get; set; } = "hr-topic";

    /// <summary>
    /// Topic name for Transaction-related messages (payments, transfers)
    /// </summary>
    public string TransactionTopicName { get; set; } = "transaction-topic";

    // ----------------------------------------------------------------
    // QUEUE NAMES (Point-to-Point messaging)
    // ----------------------------------------------------------------
    // Unlike Topics (pub/sub), Queues deliver to exactly ONE consumer
    // Use when: Only one service should process the message
    //
    // TOPIC vs QUEUE comparison:
    //   Topic:  Producer → Topic → Sub1 → Consumer1
    //                            → Sub2 → Consumer2  (ALL get the message)
    //   Queue:  Producer → Queue → Consumer           (ONE gets the message)
    // ----------------------------------------------------------------

    /// <summary>
    /// Queue for order processing (only one service should handle each order)
    /// </summary>
    public string OrderQueueName { get; set; } = "order-queue";

    /// <summary>
    /// Queue for email notifications (processed one at a time)
    /// </summary>
    public string NotificationQueueName { get; set; } = "notification-queue";
}
