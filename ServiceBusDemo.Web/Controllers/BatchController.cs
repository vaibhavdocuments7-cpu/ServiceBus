// ============================================================================
// BatchController.cs - Send multiple messages in one network call
// ============================================================================

using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using ServiceBusDemo.Web.Models;
using ServiceBusDemo.Web.Services;

namespace ServiceBusDemo.Web.Controllers;

[Authorize]
public class BatchController : Controller
{
    private readonly IServiceBusProducer _producer;

    public BatchController(IServiceBusProducer producer)
    {
        _producer = producer;
    }

    [HttpGet]
    public IActionResult Index()
    {
        return View(new BatchMessageModel());
    }

    [HttpPost]
    public async Task<IActionResult> SendBatch(BatchMessageModel model)
    {
        if (!ModelState.IsValid || model.MessageCount < 1 || model.MessageCount > 50)
        {
            ViewBag.Error = "Message count must be between 1 and 50";
            return View("Index", model);
        }

        try
        {
            // Generate batch of messages
            var messages = new List<JobMessage>();
            var random = new Random();

            for (int i = 1; i <= model.MessageCount; i++)
            {
                messages.Add(new JobMessage
                {
                    Id = Guid.NewGuid().ToString(),
                    TopicName = model.TopicName,
                    Name = $"{model.NamePrefix}-{i}",
                    Email = $"{model.NamePrefix.ToLower()}{i}@example.com",
                    Department = model.Department,
                    Amount = model.BaseAmount + random.Next(100, 5000),
                    Description = $"Batch message #{i} of {model.MessageCount}",
                    CreatedAt = DateTime.UtcNow
                });
            }

            await _producer.SendBatchAsync(messages, model.TopicName);

            ViewBag.Success = $"Batch of {model.MessageCount} messages sent to '{model.TopicName}' topic!";
        }
        catch (Exception ex)
        {
            ViewBag.Error = $"Failed: {ex.Message}";
        }

        return View("Index", new BatchMessageModel());
    }
}
