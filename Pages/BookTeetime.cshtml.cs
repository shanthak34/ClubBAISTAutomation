using ClubBAISTAutomation.Models;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.Data.SqlClient;

namespace ClubBAISTAutomation.Pages
{
    public class BookTeetimeModel : PageModel
    {
        private readonly string _connectionString;
        public BookTeetimeModel(IConfiguration config) => _connectionString = config.GetConnectionString("DefaultConnection");

        [BindProperty] public Reservation Reservation { get; set; }

        public IActionResult OnPost()
        {
            int? memberNum = HttpContext.Session.GetInt32("UserMemberNum");
            if (memberNum == null) return RedirectToPage("/MemberLogin");

            // Validate: 1-4 members allowed per reservation
            if (Reservation.NumberOfPlayers < 1 || Reservation.NumberOfPlayers > 4)
            {
                ModelState.AddModelError("", "Reservations must be for 1 to 4 golfers.");
                return Page();
            }

            // Validate: Cannot book in the past
            if (Reservation.ReservationDate < DateTime.Today)
            {
                ModelState.AddModelError("", "You cannot book a date in the past.");
                return Page();
            }

            using (SqlConnection conn = new SqlConnection(_connectionString))
            {
                string sql = @"INSERT INTO Reservations (MemberNumber, ReservationDate, ReservationTime, NumberOfPlayers) 
                           VALUES (@MN, @RD, @RT, @NP)";
                SqlCommand cmd = new SqlCommand(sql, conn);
                cmd.Parameters.AddWithValue("@MN", memberNum);
                cmd.Parameters.AddWithValue("@RD", Reservation.ReservationDate);
                cmd.Parameters.AddWithValue("@RT", Reservation.ReservationTime);
                cmd.Parameters.AddWithValue("@NP", Reservation.NumberOfPlayers);

                conn.Open();
                cmd.ExecuteNonQuery();
            }

            return RedirectToPage("/Index");
        }
    }
}
