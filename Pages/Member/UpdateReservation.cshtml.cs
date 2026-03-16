using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.Data.SqlClient;
using ClubBAISTAutomation.Models;

namespace ClubBAISTAutomation.Pages.Member
{
    public class UpdateReservationModel : PageModel
    {
        private readonly string _connectionString;
        public UpdateReservationModel(IConfiguration config) => _connectionString = config.GetConnectionString("DefaultConnection");

        [BindProperty]
        public Reservation ExistingReservation { get; set; }

        public IActionResult OnGet(int id)
        {
            int? memberNum = HttpContext.Session.GetInt32("UserMemberNum");
            if (memberNum == null) return RedirectToPage("/Member/MemberLogin");

            using (SqlConnection conn = new SqlConnection(_connectionString))
            {
                string sql = "SELECT ReservationID, ReservationDate, ReservationTime, NumberOfPlayers " +
                             "FROM Reservations WHERE ReservationID = @ID AND MemberNumber = @MN";
                SqlCommand cmd = new SqlCommand(sql, conn);
                cmd.Parameters.AddWithValue("@ID", id);
                cmd.Parameters.AddWithValue("@MN", memberNum);
                conn.Open();
                using (SqlDataReader reader = cmd.ExecuteReader())
                {
                    if (reader.Read())
                    {
                        ExistingReservation = new Reservation
                        {
                            ReservationID = reader.GetInt32(0),
                            ReservationDate = reader.GetDateTime(1),
                            ReservationTime = reader.GetTimeSpan(2),
                            NumberOfPlayers = reader.GetInt32(3)
                        };
                    }
                    else { return RedirectToPage("/Member/MemberDashboard"); }
                }
            }
            return Page();
        }

        public IActionResult OnPost()
        {
            int? levelId = HttpContext.Session.GetInt32("UserLevelID");

            // Business Rule: Validate booking window again during update
            int daysAllowed = (levelId == 1) ? 7 : 2;
            if (ExistingReservation.ReservationDate > DateTime.Today.AddDays(daysAllowed))
            {
                ModelState.AddModelError("", $"Update failed: Your level only allows booking {daysAllowed} days in advance.");
                return Page();
            }

            using (SqlConnection conn = new SqlConnection(_connectionString))
            {
                string sql = "UPDATE Reservations SET ReservationDate = @RD, ReservationTime = @RT, NumberOfPlayers = @NP " +
                             "WHERE ReservationID = @ID AND MemberNumber = @MN";
                SqlCommand cmd = new SqlCommand(sql, conn);
                cmd.Parameters.AddWithValue("@RD", ExistingReservation.ReservationDate);
                cmd.Parameters.AddWithValue("@RT", ExistingReservation.ReservationTime);
                cmd.Parameters.AddWithValue("@NP", ExistingReservation.NumberOfPlayers);
                cmd.Parameters.AddWithValue("@ID", ExistingReservation.ReservationID);
                cmd.Parameters.AddWithValue("@MN", HttpContext.Session.GetInt32("UserMemberNum"));

                conn.Open();
                cmd.ExecuteNonQuery();
            }
            TempData["SuccessMessage"] = "Reservation updated successfully!";
            return RedirectToPage("/Member/MemberDashboard");
        }
    }
}
