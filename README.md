# ============================================================================
#                AZURE SERVICE BUS DEMO - COMPLETE DOCUMENTATION
# ============================================================================
#
# Author: Vaibhav Gajanan Patil
# Created: 2026-06-22
# .NET Version: 8.0
# NuGet: Azure.Messaging.ServiceBus 7.20.1
#
# ============================================================================
# TABLE OF CONTENTS
# ============================================================================
#
# 1. What is Azure Service Bus?
# 2. Project Structure
# 3. Prerequisites & Setup
# 4. How to Run
# 5. Architecture Flow
# 6. Key Concepts Explained
# 7. Code Walkthrough
# 8. Configuration Details
# 9. What Happens If Not Used (for each component)
# 10. Interview Questions & Answers
# 11. Troubleshooting
#
# ============================================================================
# 1. WHAT IS AZURE SERVICE BUS?
# ============================================================================
#
# Azure Service Bus = Cloud-based MESSAGE BROKER
#
# Think of it as a POST OFFICE:
#   - Producer (sender) drops a letter (message) at the post office
#   - Post office stores it safely
#   - Consumer (receiver) picks it up when ready
#   - If receiver is busy/down, letter waits safely
#
# WHY USE IT:
#   - Decouple services (Producer doesn't need to know Consumer exists)
#   - Reliability (messages survive crashes, restarts)
#   - Load leveling (Consumer processes at its own speed)
#   - Async processing (don't block the user waiting for heavy work)
#
# QUEUE vs TOPIC:
#   ┌─────────────────────────────────────────────────────────┐
#   │  QUEUE (Point-to-Point):                                │
#   │                                                         │
#   │    Producer ──→ [Queue] ──→ Consumer                    │
#   │                                                         │
#   │    • One message → ONE consumer                         │
#   │    • Use for: Order processing, task assignment          │
#   │    • Like: One-to-one email                             │
#   ├─────────────────────────────────────────────────────────┤
#   │  TOPIC (Pub/Sub - used in this project):                │
#   │                                                         │
#   │                   ┌→ [Sub-1] → Consumer A               │
#   │    Producer ──→ [Topic]                                 │
#   │                   └→ [Sub-2] → Consumer B               │
#   │                                                         │
#   │    • One message → MULTIPLE consumers                   │
#   │    • Use for: Notifications, event broadcasting         │
#   │    • Like: TV channel (many viewers)                    │
#   └─────────────────────────────────────────────────────────┘
#
# ============================================================================
# 2. PROJECT STRUCTURE
# ============================================================================
#
# ServiceBus/
# │
# ├── ServiceBusDemo.sln                    ← Solution file
# ├── README.md                             ← This documentation
# ├── setup-azure-servicebus.ps1            ← Azure resource creation script
# │
# ├── ServiceBusDemo.Web/                   ← ASP.NET MVC Web App (PRODUCER)
# │   │
# │   ├── Program.cs                        ← Entry point, DI configuration
# │   │                                       WHY: Wires all services together
# │   │                                       IF NOT: App won't start
# │   │
# │   ├── appsettings.json                  ← Configuration (connection string)
# │   │                                       WHY: Externalize config from code
# │   │                                       IF NOT: Hardcoded = security risk
# │   │
# │   ├── Models/
# │   │   ├── LoginModel.cs                 ← Username/Password DTO
# │   │   │                                   WHY: Model binding for login form
# │   │   │                                   IF NOT: Manual form parsing
# │   │   │
# │   │   ├── JobMessage.cs                 ← Message payload (5 fields)
# │   │   │                                   WHY: Type-safe message structure
# │   │   │                                   IF NOT: Raw strings, no validation
# │   │   │
# │   │   └── ServiceBusConfig.cs           ← Config model for IOptions<T>
# │   │                                       WHY: Strongly-typed config
# │   │                                       IF NOT: Magic strings everywhere
# │   │
# │   ├── Controllers/
# │   │   ├── AuthController.cs             ← Login/Logout (static credentials)
# │   │   │                                   WHY: Gate access to job pusher
# │   │   │                                   IF NOT: Anyone can push messages
# │   │   │
# │   │   └── JobController.cs              ← Job form + send to Service Bus
# │   │                                       WHY: User interface for producer
# │   │                                       IF NOT: No way to send messages
# │   │
# │   ├── Services/
# │   │   └── ServiceBusProducer.cs         ← Sends messages to topics
# │   │                                       WHY: Encapsulates Service Bus logic
# │   │                                       IF NOT: Controller does everything
# │   │                                       FEATURES:
# │   │                                         - Single message send
# │   │                                         - Batch send
# │   │                                         - Scheduled send
# │   │                                         - Retry policy
# │   │                                         - Error handling
# │   │
# │   └── Views/
# │       ├── Auth/Login.cshtml             ← Login page UI
# │       └── Job/Index.cshtml              ← Job form + topic selector
# │
# └── ServiceBusDemo.Consumer/              ← Console App (CONSUMER)
#     │
#     ├── Program.cs                        ← Listens to all 3 topics
#     │                                       FEATURES:
#     │                                         - Message processing
#     │                                         - Dead Letter Queue monitor
#     │                                         - Complete/Abandon/DeadLetter
#     │                                         - Graceful shutdown
#     │                                         - Color-coded console output
#     │
#     └── appsettings.json                  ← Same Service Bus config
#
# ============================================================================
# 3. PREREQUISITES & SETUP
# ============================================================================
#
# STEP 1: Install .NET 8 SDK
#   https://dotnet.microsoft.com/download/dotnet/8.0
#
# STEP 2: Create Azure Service Bus Resources
#   Option A: Run the setup script:
#     .\setup-azure-servicebus.ps1
#
#   Option B: Manual (Azure Portal):
#     1. Create Service Bus Namespace (Standard tier - needed for Topics)
#     2. Create 3 Topics:
#        - account-topic
#        - hr-topic
#        - transaction-topic
#     3. Create Subscription under each topic:
#        - account-topic → account-subscription
#        - hr-topic → hr-subscription
#        - transaction-topic → transaction-subscription
#     4. Copy connection string from:
#        Namespace → Shared access policies → RootManageSharedAccessKey
#
# STEP 3: Update Connection String
#   Paste connection string in BOTH files:
#     - ServiceBusDemo.Web/appsettings.json
#     - ServiceBusDemo.Consumer/appsettings.json
#
# ============================================================================
# 4. HOW TO RUN
# ============================================================================
#
# Terminal 1 (Web Producer):
#   cd ServiceBusDemo.Web
#   dotnet run
#   → Open http://localhost:5000
#   → Login: admin / Admin@123
#
# Terminal 2 (Consumer):
#   cd ServiceBusDemo.Consumer
#   dotnet run
#   → Console shows incoming messages
#
# ============================================================================
# 5. ARCHITECTURE FLOW
# ============================================================================
#
# ┌──────────────────────────────────────────────────────────────────┐
# │                        FULL MESSAGE FLOW                         │
# ├──────────────────────────────────────────────────────────────────┤
# │                                                                  │
# │  [Browser]                                                       │
# │     │                                                            │
# │     │ 1. User fills form (Name, Email, Dept, Amount, Desc)      │
# │     │    Selects topic: Account / HR / Transaction               │
# │     │                                                            │
# │     ▼                                                            │
# │  [AuthController]                                                │
# │     │ Cookie auth check                                          │
# │     ▼                                                            │
# │  [JobController]                                                 │
# │     │ Calls IServiceBusProducer.SendMessageAsync()               │
# │     ▼                                                            │
# │  [ServiceBusProducer]                                            │
# │     │ 1. Serialize message to JSON                               │
# │     │ 2. Create ServiceBusMessage with metadata                  │
# │     │ 3. Set TTL, Subject, ApplicationProperties                 │
# │     │ 4. Send via ServiceBusSender                               │
# │     ▼                                                            │
# │  [Azure Service Bus - Topic]                                     │
# │     │ Topic stores message                                       │
# │     │ Routes to matching subscriptions                           │
# │     ▼                                                            │
# │  [Subscription]                                                  │
# │     │ Holds message until consumer picks it up                   │
# │     │ If TTL expires → Dead Letter Queue                         │
# │     ▼                                                            │
# │  [ServiceBusProcessor - Consumer]                                │
# │     │ 1. Receives message                                       │
# │     │ 2. Deserialize JSON to JobMessage                         │
# │     │ 3. Process (display in console)                            │
# │     │ 4. CompleteMessageAsync() → removes from subscription      │
# │     │    OR AbandonMessageAsync() → retry                        │
# │     │    OR DeadLetterMessageAsync() → DLQ                       │
# │     ▼                                                            │
# │  [Dead Letter Queue Monitor]                                     │
# │     Logs failed messages for investigation                       │
# │                                                                  │
# └──────────────────────────────────────────────────────────────────┘
#
# ============================================================================
# 6. KEY CONCEPTS EXPLAINED
# ============================================================================
#
# ┌────────────────────────────────────────────────────────────────┐
# │ CONCEPT              │ WHY NEEDED         │ WHAT IF NOT USED  │
# ├────────────────────────────────────────────────────────────────┤
# │ ServiceBusClient     │ TCP connection     │ Can't connect     │
# │ (Singleton)          │ to Service Bus     │ to Azure          │
# │                      │                    │                   │
# │ ServiceBusSender     │ Sends messages     │ Can't produce     │
# │                      │ to topic           │ messages          │
# │                      │                    │                   │
# │ ServiceBusProcessor  │ Listens for        │ Messages pile up, │
# │                      │ messages           │ never processed   │
# │                      │                    │                   │
# │ AutoComplete=false   │ Manual ack gives   │ true = message    │
# │                      │ control over       │ lost if crash     │
# │                      │ message lifecycle  │ during processing │
# │                      │                    │                   │
# │ Retry Policy         │ Handles transient  │ First network     │
# │                      │ failures           │ blip = failure    │
# │                      │                    │                   │
# │ Dead Letter Queue    │ Captures failed    │ Bad messages      │
# │                      │ messages for       │ block queue       │
# │                      │ investigation      │ forever           │
# │                      │                    │                   │
# │ PeekLock mode        │ Message locked     │ ReceiveAndDelete  │
# │                      │ during processing  │ = no retry on     │
# │                      │ safe retry         │ failure           │
# │                      │                    │                   │
# │ PrefetchCount        │ Pre-loads messages │ Without: 1 by 1   │
# │                      │ into local buffer  │ = slow throughput │
# │                      │ = faster           │                   │
# │                      │                    │                   │
# │ TimeToLive           │ Auto-cleanup of    │ Messages stay     │
# │                      │ old messages       │ forever = storage │
# │                      │                    │ costs increase    │
# │                      │                    │                   │
# │ ApplicationProperties│ Custom metadata    │ No filtering,     │
# │                      │ for filtering      │ no routing        │
# │                      │                    │                   │
# │ IOptions<T>          │ Strongly-typed     │ Magic strings     │
# │                      │ configuration      │ = runtime errors  │
# │                      │                    │                   │
# │ Cookie Auth          │ User identity      │ No access control │
# │                      │ tracking           │ anyone can push   │
# └────────────────────────────────────────────────────────────────┘
#
# ============================================================================
# 7. MESSAGE SETTLEMENT (CRITICAL CONCEPT)
# ============================================================================
#
# When consumer receives a message, it has 3 choices:
#
# ┌─────────────────────────────────────────────────────────────────┐
# │                                                                 │
# │  CompleteMessageAsync()                                         │
# │  ─────────────────────                                          │
# │  • Message REMOVED from subscription permanently               │
# │  • Use when: Processing succeeded                              │
# │  • If not called: Message redelivered after lock timeout        │
# │                                                                 │
# │  AbandonMessageAsync()                                          │
# │  ─────────────────────                                          │
# │  • Message put BACK in subscription for retry                   │
# │  • DeliveryCount increments by 1                                │
# │  • After MaxDeliveryCount (default 10) → Dead Letter Queue      │
# │  • Use when: Temporary failure (DB down, API timeout)           │
# │                                                                 │
# │  DeadLetterMessageAsync()                                       │
# │  ─────────────────────────                                      │
# │  • Message moved to Dead Letter Queue IMMEDIATELY               │
# │  • Use when: Message is permanently broken (bad JSON, invalid)  │
# │  • DLQ path: topic/subscriptions/sub/$deadletterqueue           │
# │  • Requires manual investigation                                │
# │                                                                 │
# └─────────────────────────────────────────────────────────────────┘
#
# ============================================================================
# 8. CONFIGURATION DETAILS (appsettings.json)
# ============================================================================
#
# {
#   "ServiceBus": {
#     "ConnectionString": "Endpoint=sb://your-ns.servicebus.windows.net/;
#                          SharedAccessKeyName=RootManageSharedAccessKey;
#                          SharedAccessKey=your-key-here",
#
#     // WHERE TO GET:
#     // Azure Portal → Service Bus Namespace → Shared access policies
#     // → RootManageSharedAccessKey → Primary Connection String
#
#     // SECURITY NOTE:
#     // RootManageSharedAccessKey has FULL access (Send + Listen + Manage)
#     // In production, create separate policies:
#     //   - "SendOnly" policy for Producer (Send permission only)
#     //   - "ListenOnly" policy for Consumer (Listen permission only)
#     //   - Never use Root key in production
#
#     "AccountTopicName": "account-topic",
#     "HrTopicName": "hr-topic",
#     "TransactionTopicName": "transaction-topic"
#   }
# }
#
# ============================================================================
# 9. INTERVIEW QUESTIONS & ANSWERS
# ============================================================================
#
# Q1: What is the difference between Queue and Topic?
# A1: Queue = point-to-point (one consumer), Topic = pub/sub (many consumers
#     via subscriptions). Topics support message filtering.
#
# Q2: What happens if the consumer is down?
# A2: Messages stay in the subscription until TTL expires. When consumer
#     comes back online, it picks up all pending messages. No data loss.
#
# Q3: What is Dead Letter Queue?
# A3: A special sub-queue where failed messages go. Messages land there when:
#     - MaxDeliveryCount exceeded (too many retries)
#     - TTL expired
#     - Explicitly dead-lettered by consumer code
#     DLQ must be monitored to investigate failures.
#
# Q4: Why AutoCompleteMessages = false?
# A4: With true, message is removed immediately when received. If processing
#     crashes, message is LOST. With false, YOU call Complete/Abandon/DeadLetter
#     giving full control. Message only removed on explicit Complete.
#
# Q5: What is PeekLock vs ReceiveAndDelete?
# A5: PeekLock = message locked (not visible to other consumers) while
#     processing. If lock expires without Complete, message reappears.
#     ReceiveAndDelete = message gone immediately. NO retry possible.
#     Always use PeekLock for reliable systems.
#
# Q6: How do you handle duplicate messages?
# A6: Three approaches:
#     - Enable duplicate detection on topic (MessageId based)
#     - Idempotent consumer (processing same message twice = same result)
#     - Track processed MessageIds in database
#
# Q7: How do subscription filters work?
# A7: Filters let subscriptions receive only matching messages.
#     SQL Filter: "Department = 'Finance' AND Amount > 10000"
#     Correlation Filter: Match on Subject, MessageId, custom properties
#     Without filters: Every subscription gets ALL messages.
#
# Q8: Why is ServiceBusClient registered as Singleton?
# A8: ServiceBusClient holds AMQP/TCP connections. Creating new connections
#     per request is expensive (TCP handshake, TLS negotiation).
#     Singleton = one connection shared across all requests = efficient.
#     If Scoped/Transient → connection leak → port exhaustion → crash.
#
# Q9: What is the message size limit?
# A9: Standard tier: 256 KB per message, Premium: 100 MB.
#     For larger data, use Claim Check pattern (store data in blob,
#     send reference in message).
#
# Q10: How is Service Bus different from Event Hub?
# A10: Service Bus = message broker (guaranteed delivery, ordering, DLQ)
#      Event Hub = event streaming (high throughput, partitioned, no DLQ)
#      Use Service Bus for: Commands, tasks, business transactions
#      Use Event Hub for: Telemetry, logs, IoT data streams
#
# ============================================================================
# 10. TROUBLESHOOTING
# ============================================================================
#
# ERROR: "MessagingEntityNotFound"
# FIX: Topic or subscription doesn't exist. Run setup-azure-servicebus.ps1
#
# ERROR: "Unauthorized access"
# FIX: Connection string is wrong or expired. Get new one from Azure Portal
#
# ERROR: "QuotaExceeded"
# FIX: Too many messages or too large. Check topic size limits
#
# ERROR: "ServiceBusy" (HTTP 503)
# FIX: Service is throttling. SDK retries automatically. Wait and retry.
#
# ERROR: Messages not appearing in Consumer
# FIX: Check subscription name matches. Check if messages are in DLQ.
#
# CLEANUP (Delete Azure resources to save money):
#   az group delete --name rg-servicebus-demo --yes
#
# ============================================================================
