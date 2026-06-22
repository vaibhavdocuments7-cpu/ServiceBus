// ============================================================================
// QueueController.cs - Send messages to Queue (Point-to-Point)
// ============================================================================

using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using ServiceBusDemo.Web.Models;
using ServiceBusDemo.Web.Services;

namespace ServiceBusDemo.Web.Controllers;

[Authorize]
public class QueueController : Controller
{
    private readonly IQueueProducer _queueProducer;

    public QueueController(IQueueProducer queueProducer)
    {
        _queueProducer = queueProducer;
    }

    [HttpGet]
    public IActionResult Index()
    {
        return View(new QueueMessageModel());
    }

    [HttpPost]
    public async Task<IActionResult> SendToQueue(QueueMessageModel message)
    {
        if (!ModelState.IsValid)
        {
            ViewBag.Error = "Please fill all required fields";
            return View("Index", message);
        }

        try
        {
            await _queueProducer.SendToQueueAsync(message);
            ViewBag.Success = $"Message sent to '{message.QueueName}' queue! (OrderId: {message.OrderId})";
        }
        catch (Exception ex)
        {
            ViewBag.Error = $"Failed: {ex.Message}";
        }

        return View("Index", new QueueMessageModel());
    }
}
