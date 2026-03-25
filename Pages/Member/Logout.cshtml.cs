using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;

namespace ClubBAISTAutomation.Pages.Member
{
    public class LogoutModel : PageModel
    {
        public IActionResult OnGet()
        {
            // Clear all session data (member + staff)
            HttpContext.Session.Clear();

            // Redirect to home page, not login
            // (sending users back to login after logout is confusing UX)
            return RedirectToPage("/Index");
        }
    }
}
