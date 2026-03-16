using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.Data.SqlClient;
using System.ComponentModel.DataAnnotations;

namespace ClubBAISTAutomation.Pages.Member
{
    public class MemberLoginModel : PageModel
    {
        private readonly string _connectionString;

        public MemberLoginModel(IConfiguration configuration)
        {
            _connectionString = configuration.GetConnectionString("DefaultConnection");
        }

        [BindProperty]
        [Required(ErrorMessage = "Username is required")]
        public string Username { get; set; }

        [BindProperty]
        [Required(ErrorMessage = "Password is required")]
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
                // Updated SQL to ensure we only log in 'Member' roles
                string sql = @"SELECT A.MemberNumber, M.LevelID 
                               FROM Accounts A 
                               JOIN Member M ON A.MemberNumber = M.MemberNumber 
                               WHERE A.Username = @U AND A.PasswordHash = @P AND A.Role = 'Member'";

                SqlCommand cmd = new SqlCommand(sql, conn);
                cmd.Parameters.AddWithValue("@U", Username);
                cmd.Parameters.AddWithValue("@P", Password);

                try
                {
                    conn.Open();
                    using (SqlDataReader reader = cmd.ExecuteReader())
                    {
                        if (reader.Read())
                        {
                            // 1. Extract values from the database
                            int memberNum = reader.GetInt32(0);
                            int levelId = reader.GetInt32(1);

                            // 2. Store both in Session for Business Rule validation
                            HttpContext.Session.SetInt32("UserMemberNum", memberNum);
                            HttpContext.Session.SetInt32("UserLevelID", levelId);

                            // 3. Redirect to Booking Page
                            return RedirectToPage("/Member/MemberDashboard");
                        }
                        else
                        {
                            ModelState.AddModelError(string.Empty, "Invalid credentials or account not active.");
                            return Page();
                        }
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