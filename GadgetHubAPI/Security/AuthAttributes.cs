using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Filters;

namespace GadgetHubAPI.Security
{
    public class RequireAdminAttribute : TypeFilterAttribute
    {
        public RequireAdminAttribute() : base(typeof(RequireAdminFilter)) { }
    }

    public class RequireCustomerAttribute : TypeFilterAttribute
    {
        public RequireCustomerAttribute() : base(typeof(RequireCustomerFilter)) { }
    }

    public class RequireAdminFilter : IAsyncActionFilter
    {
        private readonly SessionValidator _validator;

        public RequireAdminFilter(SessionValidator validator) => _validator = validator;

        public async Task OnActionExecutionAsync(ActionExecutingContext context, ActionExecutionDelegate next)
        {
            if (!await _validator.IsAdminAsync(context.HttpContext.Request))
            {
                context.Result = new UnauthorizedObjectResult(new { success = false, message = "Admin login required" });
                return;
            }
            context.HttpContext.Items["IsAdmin"] = true;
            await next();
        }
    }

    public class RequireCustomerFilter : IAsyncActionFilter
    {
        private readonly SessionValidator _validator;

        public RequireCustomerFilter(SessionValidator validator) => _validator = validator;

        public async Task OnActionExecutionAsync(ActionExecutingContext context, ActionExecutionDelegate next)
        {
            var request = context.HttpContext.Request;
            var customerId = await _validator.GetCustomerIdAsync(request);
            if (customerId != null)
            {
                context.HttpContext.Items["CustomerId"] = customerId.Value;
            }
            else if (await _validator.IsAdminAsync(request))
            {
                context.HttpContext.Items["IsAdmin"] = true;
            }
            else
            {
                context.Result = new UnauthorizedObjectResult(new { success = false, message = "Login required" });
                return;
            }
            await next();
        }
    }

    public static class HttpContextAuthExtensions
    {
        public static bool IsAdmin(this HttpContext context) => context.Items.ContainsKey("IsAdmin");

        // The main admin signs in through the web app; extra admin accounts carry their account id.
        public static bool IsMainAdmin(this HttpContext context) =>
            context.IsAdmin() && !context.Items.ContainsKey(SessionValidator.AdminAccountIdKey);

        public static int? CustomerId(this HttpContext context) =>
            context.Items.TryGetValue("CustomerId", out var id) ? (int)id! : null;
    }
}
