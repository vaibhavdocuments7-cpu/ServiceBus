// ============================================================================
// AuthController.cs - Static Login Authentication
// ============================================================================
// PURPOSE:
//   Handles user authentication using STATIC credentials (no database).
//   Uses Cookie Authentication scheme.
//
// FLOW:
//   Login Page → POST credentials → Validate → Create Cookie → Redirect to Job page
//                                     ↓ (fail)
//                               Show error message
//
// AUTHENTICATION EXPLAINED:
//
// 1. Cookie Authentication:
//    - After successful login, server creates an encrypted cookie
//    - Browser sends this cookie with every request
//    - Server reads cookie to know who the user is
//    - WHY: Simplest auth for MVC (no tokens, no JWT)
//
// 2. Claims:
//    - Claims = facts about the user stored in the cookie
//    - ClaimTypes.Name = "admin" (who is the user)
//    - ClaimTypes.Role = "Admin" (what can they do)
//    - [Authorize] attribute checks if cookie exists with valid claims
//
// 3. Static Credentials:
//    - Hardcoded for DEMO purposes only
//    - In production: use Azure AD, Identity Server, or database
//
// WHAT HAPPENS IF NOT USED:
//   - Without [Authorize] on JobController → anyone can push messages
//   - Without cookie auth → no way to track who's logged in
//   - Without claims → no role-based access control
// ============================================================================

using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Mvc;
using ServiceBusDemo.Web.Models;
using System.Security.Claims;

namespace ServiceBusDemo.Web.Controllers;

public class AuthController : Controller
{
    // Static credentials - ONLY for demo/learning purposes
    // In production: Use Azure AD, ASP.NET Identity, or external auth provider
    private const string StaticUsername = "admin";
    private const string StaticPassword = "Admin@123";

    /// <summary>
    /// GET /Auth/Login - Show login page
    /// If already logged in, redirect to Job page
    /// </summary>
    [HttpGet]
    public IActionResult Index()
    {
        return RedirectToAction("Login");
    }

    [HttpGet]
    public IActionResult Login()
    {
        // User.Identity.IsAuthenticated checks if cookie exists
        if (User.Identity?.IsAuthenticated == true)
            return RedirectToAction("Index", "Job");

        return View();
    }

    /// <summary>
    /// POST /Auth/Login - Validate credentials and create auth cookie
    /// </summary>
    [HttpPost]
    public async Task<IActionResult> Login(LoginModel model)
    {
        if (model.Username == StaticUsername && model.Password == StaticPassword)
        {
            // Create claims (facts about the user stored in cookie)
            var claims = new List<Claim>
            {
                new(ClaimTypes.Name, model.Username),   // User's name
                new(ClaimTypes.Role, "Admin")            // User's role
            };

            // Create identity from claims (who is this user)
            var identity = new ClaimsIdentity(
                claims,
                CookieAuthenticationDefaults.AuthenticationScheme);

            // Create principal (the authenticated user object)
            var principal = new ClaimsPrincipal(identity);

            // SignInAsync creates the encrypted cookie and sends it to browser
            // Browser will send this cookie with every subsequent request
            await HttpContext.SignInAsync(
                CookieAuthenticationDefaults.AuthenticationScheme,
                principal);

            return RedirectToAction("Index", "Job");
        }

        ViewBag.Error = "Invalid username or password";
        return View(model);
    }

    /// <summary>
    /// POST /Auth/Logout - Delete auth cookie and redirect to login
    /// </summary>
    [HttpPost]
    public async Task<IActionResult> Logout()
    {
        // SignOutAsync deletes the cookie from browser
        await HttpContext.SignOutAsync(CookieAuthenticationDefaults.AuthenticationScheme);
        return RedirectToAction("Login");
    }
}
