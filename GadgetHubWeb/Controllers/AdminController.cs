using Microsoft.AspNetCore.Mvc;
using GadgetHubWeb.Services;

namespace GadgetHubWeb.Controllers
{
    [ApiController]
    [Route("api/admin")]
    public class AdminController : ControllerBase
    {
        private readonly AdminSessionStore _sessions;

        public AdminController(AdminSessionStore sessions)
        {
            _sessions = sessions;
        }

        [HttpPost("logout")]
        public IActionResult Logout([FromBody] AdminLogoutRequest request)
        {
            _sessions.Remove(request.SessionId);
            return Ok(new { success = true, message = "Admin logged out successfully" });
        }

        [HttpPost("verify")]
        public IActionResult VerifyAdminSession([FromBody] AdminVerifyRequest request)
        {
            if (_sessions.IsValid(request.SessionId))
            {
                return Ok(new
                {
                    success = true,
                    message = "Admin session valid",
                    admin = new
                    {
                        id = 1,
                        email = "admin@gadgethub.com",
                        name = "Administrator",
                        role = "admin"
                    }
                });
            }
            return Unauthorized(new { success = false, message = "Invalid admin session" });
        }
    }

    public class AdminLoginRequest
    {
        public string Email { get; set; } = "";
        public string Password { get; set; } = "";
    }

    public class AdminLogoutRequest
    {
        public string SessionId { get; set; } = "";
    }

    public class AdminVerifyRequest
    {
        public string SessionId { get; set; } = "";
    }
}
