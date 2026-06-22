// ============================================================================
// JobController.cs - Push Jobs to Service Bus Topics
// ============================================================================
// PURPOSE:
//   Authenticated page where user selects a topic (Account/HR/Transaction),
//   fills in job details, and pushes the message to Azure Service Bus.
//
// FLOW:
//   [Authorize] checks cookie → Show form → User fills data → POST
//       ↓
//   Controller calls IServiceBusProducer.SendMessageAsync()
//       ↓
//   Producer sends to correct topic based on selection
//       ↓
//   Consumer (Console App) picks up message from subscription
//
// [Authorize] ATTRIBUTE EXPLAINED:
//   - Placed on controller = ALL actions require login
//   - If not logged in → redirected to /Auth/Login (configured in Program.cs)
//   - WHY: Prevents unauthorized users from pushing messages
//   - WHAT IF NOT USED: Anyone can send messages without logging in
//
// DEPENDENCY INJECTION:
//   IServiceBusProducer is injected via constructor
//   - WHY interface: Easy to mock in tests, swap implementations
//   - .NET DI resolves it to ServiceBusProducer (registered in Program.cs)
// ============================================================================

using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using ServiceBusDemo.Web.Models;
using ServiceBusDemo.Web.Services;

namespace ServiceBusDemo.Web.Controllers;

[Authorize] // ← Every action in this controller requires authentication
public class JobController : Controller
{
    private readonly IServiceBusProducer _producer;

    // Constructor Injection - .NET DI provides the producer instance
    public JobController(IServiceBusProducer producer)
    {
        _producer = producer;
    }

    /// <summary>
    /// GET /Job/Index - Show the job creation form
    /// </summary>
    [HttpGet]
    public IActionResult Index()
    {
        return View(new JobMessage());
    }

    /// <summary>
    /// POST /Job/SendJob - Validate and send job to Service Bus
    /// </summary>
    [HttpPost]
    public async Task<IActionResult> SendJob(JobMessage message)
    {
        if (!ModelState.IsValid)
        {
            ViewBag.Error = "Please fill all required fields";
            return View("Index", message);
        }

        try
        {
            // Generate unique ID and timestamp for this message
            message.Id = Guid.NewGuid().ToString();
            message.CreatedAt = DateTime.UtcNow;

            // Send to Service Bus via Producer
            await _producer.SendMessageAsync(message);

            ViewBag.Success = $"Message sent to '{message.TopicName}' topic successfully! (ID: {message.Id})";
        }
        catch (Exception ex)
        {
            // Show user-friendly error
            // In production: log to Application Insights, return generic error
            ViewBag.Error = $"Failed to send message: {ex.Message}";
        }

        // Return empty form for next message
        return View("Index", new JobMessage());
    }
}
