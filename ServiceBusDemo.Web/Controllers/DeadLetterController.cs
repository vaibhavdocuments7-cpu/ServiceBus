// ============================================================================
// DeadLetterController.cs - View Dead Letter Queue messages
// ============================================================================

using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using ServiceBusDemo.Web.Models;
using ServiceBusDemo.Web.Services;

namespace ServiceBusDemo.Web.Controllers;

[Authorize]
public class DeadLetterController : Controller
{
    private readonly IDeadLetterService _dlqService;

    public DeadLetterController(IDeadLetterService dlqService)
    {
        _dlqService = dlqService;
    }

    [HttpGet]
    public IActionResult Index()
    {
        return View(new List<DeadLetterMessage>());
    }

    [HttpPost]
    public async Task<IActionResult> LoadDeadLetters(string source, string entityName)
    {
        var messages = new List<DeadLetterMessage>();

        try
        {
            if (source == "topic")
            {
                // Map entity name to topic + subscription
                var (topicName, subName) = entityName switch
                {
                    "account" => ("account-topic", "account-subscription"),
                    "hr" => ("hr-topic", "hr-subscription"),
                    "transaction" => ("transaction-topic", "transaction-subscription"),
                    _ => throw new ArgumentException($"Unknown entity: {entityName}")
                };
                messages = await _dlqService.PeekDeadLettersAsync(topicName, subName);
                ViewBag.Source = $"Topic: {topicName} / {subName}";
            }
            else if (source == "queue")
            {
                var queueName = entityName switch
                {
                    "order" => "order-queue",
                    "notification" => "notification-queue",
                    _ => throw new ArgumentException($"Unknown queue: {entityName}")
                };
                messages = await _dlqService.PeekQueueDeadLettersAsync(queueName);
                ViewBag.Source = $"Queue: {queueName}";
            }

            ViewBag.Success = $"Found {messages.Count} dead letter message(s)";
        }
        catch (Exception ex)
        {
            ViewBag.Error = $"Failed to read DLQ: {ex.Message}";
        }

        return View("Index", messages);
    }
}
