using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.Data.SqlClient;
using System.ComponentModel.DataAnnotations;

namespace ClubBAISTAutomation.Pages.Staff
{
    public class StaffLoginModel : PageModel
    {
        private readonly string _connectionString;

        public StaffLoginModel(IConfiguration configuration)
        {
            _connectionString = configuration.GetConnectionString("DefaultConnection");
        }

        [BindProperty]
        [Required]
        public string Username { get; set; }

        [BindProperty]
        [Required]
        [DataType(DataType.Password)]
        public string Password { get; set; }

        public void OnGet() { }

        public IActionResult OnPost()
        {
            if (!ModelState.IsValid)
            {
                return Page();
            }

            using (SqlConnection conn = new SqlConnection(_connectionString))
            {
                // SQL query to verify credentials and ensure the user is an Admin 
                string sql = "SELECT Role FROM Accounts WHERE Username = @User AND PasswordHash = @Pass AND Role = 'Admin'";

                SqlCommand cmd = new SqlCommand(sql, conn);
                cmd.Parameters.AddWithValue("@User", Username);
                cmd.Parameters.AddWithValue("@Pass", Password); // In production, use Hashed Passwords 

                try
                {
                    conn.Open();
                    object result = cmd.ExecuteScalar();

                    if (result != null)
                    {
                        // Successfully logged in as Staff/Admin
                        // You can set up Authentication Cookies or Sessions here
                        return RedirectToPage("/Staff/MemberList");
                    }
                    else
                    {
                        ModelState.AddModelError(string.Empty, "Invalid username, password, or insufficient permissions.");
                        return Page();
                    }
                }
                catch (SqlException ex)
                {
                    ModelState.AddModelError(string.Empty, "Database error: " + ex.Message);
                    return Page();
                }
            }
        }
    }
}