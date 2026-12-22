using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;

namespace GadgetHubWeb.Pages
{
    // Shown for missing pages (Program.cs passes the status code) and for unhandled errors.
    [IgnoreAntiforgeryToken]
    [ResponseCache(NoStore = true)]
    public class ErrorModel : PageModel
    {
        [FromQuery(Name = "code")]
        public int? Code { get; set; }

        public bool IsNotFound => Code == StatusCodes.Status404NotFound;
    }
}
