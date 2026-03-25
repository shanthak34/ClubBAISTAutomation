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

        public string ErrorMessage { get; set; } = "";

        public void OnGet() { }

        public IActionResult OnPost()
        {
            if (!ModelState.IsValid) return Page();

            using (SqlConnection conn = new SqlConnection(_connectionString))
            {
                // SECURITY: Role-based login — Member only
                // BUSINESS RULE 6: IsActive = 1 — only active members can log in
                string sql = @"SELECT A.MemberNumber, M.LevelID
                               FROM   Accounts A
                               JOIN   Member   M ON A.MemberNumber = M.MemberNumber
                               WHERE  A.Username     = @U
                                 AND  A.PasswordHash = @P
                                 AND  A.Role         = 'Member'
                                 AND  M.IsActive     = 1";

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
                            int memberNum = reader.GetInt32(0);
                            int levelId = reader.GetInt32(1);

                            // Store in session for business rule checks throughout the app
                            HttpContext.Session.SetInt32("UserMemberNum", memberNum);
                            HttpContext.Session.SetInt32("UserLevelID", levelId);

                            return RedirectToPage("/Member/MemberDashboard");
                        }
                        else
                        {
                            // Deliberately vague — don't reveal whether account exists or is inactive
                            ModelState.AddModelError(string.Empty,
                                "Invalid credentials or account is not active.");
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