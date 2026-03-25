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
        [Required(ErrorMessage = "Username is required.")]
        public string Username { get; set; }

        [BindProperty]
        [Required(ErrorMessage = "Password is required.")]
        [DataType(DataType.Password)]
        public string Password { get; set; }

        public void OnGet() { }

        public IActionResult OnPost()
        {
            if (!ModelState.IsValid) return Page();

            using (SqlConnection conn = new SqlConnection(_connectionString))
            {
                // SECURITY: Role = 'Admin' enforced — members cannot log in here
                // Retrieve MemberNumber so we can track who is logged in for audit purposes
                string sql = @"SELECT A.MemberNumber, A.Role
                               FROM   Accounts A
                               WHERE  A.Username     = @User
                                 AND  A.PasswordHash = @Pass
                                 AND  A.Role         = 'Admin'";

                SqlCommand cmd = new SqlCommand(sql, conn);
                cmd.Parameters.AddWithValue("@User", Username);
                cmd.Parameters.AddWithValue("@Pass", Password);

                try
                {
                    conn.Open();
                    using (SqlDataReader reader = cmd.ExecuteReader())
                    {
                        if (reader.Read())
                        {
                            // Store staff identity in session for use across staff pages
                            HttpContext.Session.SetInt32("StaffMemberNum", reader.GetInt32(0));
                            HttpContext.Session.SetString("StaffRole", reader.GetString(1));

                            return RedirectToPage("/Staff/MemberList");
                        }
                        else
                        {
                            // Deliberately vague — don't reveal whether the account exists
                            ModelState.AddModelError(string.Empty,
                                "Invalid username or password. Access denied.");
                            return Page();
                        }
                    }
                }
                catch (SqlException ex)
                {
                    // Log server-side in production — never expose raw SQL errors to users
                    Console.WriteLine("StaffLogin SQL error: " + ex.Message);
                    ModelState.AddModelError(string.Empty,
                        "A database error occurred. Please try again.");
                    return Page();
                }
            }
        }
    }
}