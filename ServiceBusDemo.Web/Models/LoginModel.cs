// ============================================================================
// LoginModel.cs - Static Login Credentials Model
// ============================================================================
// PURPOSE:
//   Holds the username and password entered by the user on the login page.
//   This is a simple DTO (Data Transfer Object) used for model binding in MVC.
//
// WHY NEEDED:
//   - ASP.NET MVC needs a model class to bind form data from the login page
//   - Without this, you'd have to manually read form values from HttpContext
//
// WHAT HAPPENS IF NOT USED:
//   - You'd need to use [FromForm] string username, [FromForm] string password
//     in controller action parameters (messy, not scalable)
//   - No model validation support
// ============================================================================

namespace ServiceBusDemo.Web.Models;

public class LoginModel
{
    public string Username { get; set; } = string.Empty;
    public string Password { get; set; } = string.Empty;
}
