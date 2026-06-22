// ============================================================================
// ScheduledController.cs - Schedule messages for future delivery
// ============================================================================

using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using ServiceBusDemo.Web.Models;
using ServiceBusDemo.Web.Services;

namespace ServiceBusDemo.Web.Controllers;

[Authorize]
public class ScheduledController : Controller
{
    private readonly IServiceBusProducer _producer;

    public ScheduledController(IServiceBusProducer producer)
    {
        _producer = producer;
    }

    [HttpGet]
    public IActionResult Index()
    {
        return View(new ScheduledMessageModel());
    }

    [HttpPost]
    public async Task<IActionResult> SendScheduled(ScheduledMessageModel model)
    {
        if (!ModelState.IsValid)
        {
            ViewBag.Error = "Please fill all required fields";
            return View("Index", model);
        }

        try
        {
            var jobMessage = new JobMessage
            {
                TopicName = model.TopicName,
                Name = model.Name,
                Email = model.Email,
                Department = model.Department,
                Amount = model.Amount,
                Description = model.Description,
                Id = Guid.NewGuid().ToString(),
                CreatedAt = DateTime.UtcNow
            };

            var scheduledTime = new DateTimeOffset(model.ScheduledTime, TimeZoneInfo.Local.GetUtcOffset(model.ScheduledTime));

            await _producer.SendScheduledMessageAsync(jobMessage, scheduledTime);

            ViewBag.Success = $"Message scheduled for delivery at {model.ScheduledTime:yyyy-MM-dd HH:mm} " +
                              $"on '{model.TopicName}' topic! (ID: {jobMessage.Id})";
        }
        catch (Exception ex)
        {
            ViewBag.Error = $"Failed: {ex.Message}";
        }

        return View("Index", new ScheduledMessageModel());
    }
}
