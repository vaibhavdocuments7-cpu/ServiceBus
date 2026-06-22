// ============================================================================
// Program.cs - Application Entry Point & Service Configuration
// ============================================================================
// PURPOSE:
//   Configures all services (DI container), middleware pipeline, and routes.
//   This is WHERE everything gets wired together.
//
// MIDDLEWARE PIPELINE ORDER (CRITICAL - ORDER MATTERS!):
//   Request → UseStaticFiles → UseRouting → UseAuthentication → UseAuthorization → Controller
//
//   WHY ORDER MATTERS:
//   - UseAuthentication MUST come before UseAuthorization
//   - UseRouting MUST come before UseAuthorization
//   - If wrong order → auth doesn't work, 401/403 errors
//
// SERVICE LIFETIME EXPLAINED:
//   - Singleton:  ONE instance for entire app lifetime (ServiceBusClient)
//   - Scoped:     ONE instance per HTTP request (DbContext)
//   - Transient:  NEW instance every time requested
//
//   ServiceBusProducer = Singleton because:
//     - ServiceBusClient holds expensive TCP connections
//     - Creating new connections per request = performance disaster
//     - WHAT IF Scoped: 1000 requests = 1000 TCP connections = port exhaustion
// ============================================================================

using Microsoft.AspNetCore.Authentication.Cookies;
using ServiceBusDemo.Web.Models;
using ServiceBusDemo.Web.Services;

var builder = WebApplication.CreateBuilder(args);

// ────────────────────────────────────────────────────────────
// 1. CONFIGURATION: Bind "ServiceBus" section from appsettings.json
// ────────────────────────────────────────────────────────────
// This maps JSON config to ServiceBusConfig class using IOptions<T> pattern
// WHY: Strongly-typed config > magic strings
// WHAT IF NOT DONE: Can't inject IOptions<ServiceBusConfig> in Producer
builder.Services.Configure<ServiceBusConfig>(
    builder.Configuration.GetSection("ServiceBus"));

// ────────────────────────────────────────────────────────────
// 2. REGISTER ALL SERVICES (Singleton)
// ────────────────────────────────────────────────────────────
// Registers IServiceBusProducer → ServiceBusProducer mapping in DI container
// When controller asks for IServiceBusProducer, DI gives ServiceBusProducer
// Singleton = same instance reused across all requests
builder.Services.AddSingleton<IServiceBusProducer, ServiceBusProducer>();

// Queue Producer: Sends messages to QUEUES (point-to-point, one consumer)
builder.Services.AddSingleton<IQueueProducer, QueueProducer>();

// Dead Letter Service: Reads failed messages from Dead Letter Queues
builder.Services.AddSingleton<IDeadLetterService, DeadLetterService>();

// ────────────────────────────────────────────────────────────
// 3. COOKIE AUTHENTICATION
// ────────────────────────────────────────────────────────────
// Configures how .NET handles login/logout
// WHY Cookie (not JWT): MVC apps use cookies (browser handles automatically)
//                       JWT is for APIs where client sends token in header
//
// WHAT IF NOT CONFIGURED:
//   - [Authorize] attribute won't work
//   - No login redirect
//   - 401 Unauthorized returned as raw text (no user-friendly redirect)
builder.Services.AddAuthentication(CookieAuthenticationDefaults.AuthenticationScheme)
    .AddCookie(options =>
    {
        // Where to redirect if user is not logged in
        options.LoginPath = "/Auth/Login";

        // Where to redirect on logout
        options.LogoutPath = "/Auth/Logout";

        // Cookie expires after 1 hour (user must re-login)
        options.ExpireTimeSpan = TimeSpan.FromHours(1);
    });

// ────────────────────────────────────────────────────────────
// 4. MVC SERVICES
// ────────────────────────────────────────────────────────────
builder.Services.AddControllersWithViews();

var app = builder.Build();

// ════════════════════════════════════════════════════════════
// MIDDLEWARE PIPELINE (ORDER IS CRITICAL!)
// ════════════════════════════════════════════════════════════

if (!app.Environment.IsDevelopment())
{
    app.UseExceptionHandler("/Home/Error");
}

// Serve CSS, JS, images from wwwroot folder
app.UseStaticFiles();

// Enable routing (maps URLs to controllers)
app.UseRouting();

// Check WHO the user is (read cookie, set User.Identity)
// MUST be before UseAuthorization
app.UseAuthentication();

// Check WHAT the user can do (enforce [Authorize] attributes)
// MUST be after UseAuthentication
app.UseAuthorization();

// ────────────────────────────────────────────────────────────
// 5. DEFAULT ROUTE
// ────────────────────────────────────────────────────────────
// Default action = Index (standard MVC convention)
// Cookie auth LoginPath handles redirect to /Auth/Login when not authenticated
app.MapControllerRoute(
    name: "default",
    pattern: "{controller=Auth}/{action=Index}/{id?}");

app.Run();
