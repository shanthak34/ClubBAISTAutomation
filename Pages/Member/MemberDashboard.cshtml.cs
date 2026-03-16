using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.Data.SqlClient;
using ClubBAISTAutomation.Models;

namespace ClubBAISTAutomation.Pages.Member
{
    public class MemberDashboardModel : PageModel
    {
        private readonly string _connectionString;

        public MemberDashboardModel(IConfiguration configuration)
        {
            _connectionString = configuration.GetConnectionString("DefaultConnection");
        }

        // We bind both models so the forms can map to them
        [BindProperty]
        public Reservation NewReservation { get; set; }
        public List<Reservation> MyReservations { get; set; } = new List<Reservation>();
        public decimal CurrentHandicap { get; set; }

        [BindProperty]
        public PlayerScore NewScore { get; set; }

        public IActionResult OnGet() // Changed void to IActionResult
        {
            int? memberNum = HttpContext.Session.GetInt32("UserMemberNum");

            // Gatekeeper: If not logged in, send them back to login page
            if (memberNum == null)
            {
                return RedirectToPage("/Member/MemberLogin");
            }
            
            if (memberNum != null)
            {
                FetchReservations((int)memberNum);
            }

            // Initialize with default values
            NewReservation = new Reservation { ReservationDate = DateTime.Today };
            NewScore = new PlayerScore { PlayDate = DateTime.Today };

            using (SqlConnection conn = new SqlConnection(_connectionString))
            {
                string sql = @"
            SELECT AVG(HandicapDifferential) 
            FROM (
                SELECT TOP 10 HandicapDifferential 
                FROM (
                    SELECT TOP 20 HandicapDifferential, DatePlayed 
                    FROM Scores 
                    WHERE MemberNumber = @MN 
                    ORDER BY DatePlayed DESC
                ) AS Last20 
                ORDER BY HandicapDifferential ASC
            ) AS Best10";

                SqlCommand cmd = new SqlCommand(sql, conn);
                cmd.Parameters.AddWithValue("@MN", memberNum);

                conn.Open();
                var result = cmd.ExecuteScalar();
                CurrentHandicap = (result != DBNull.Value && result != null) ? Convert.ToDecimal(result) : 0;
            }

            return Page();
        }
        private void FetchReservations(int memberNum)
        {
            using (SqlConnection conn = new SqlConnection(_connectionString))
            {
                // Only show future reservations
                string sql = "SELECT ReservationID, ReservationDate, ReservationTime, NumberOfPlayers " +
                             "FROM Reservations WHERE MemberNumber = @MN AND ReservationDate >= GETDATE() " +
                             "ORDER BY ReservationDate ASC";
                SqlCommand cmd = new SqlCommand(sql, conn);
                cmd.Parameters.AddWithValue("@MN", memberNum);
                conn.Open();
                SqlDataReader reader = cmd.ExecuteReader();
                while (reader.Read())
                {
                    MyReservations.Add(new Reservation
                    {
                        ReservationID = reader.GetInt32(0),
                        ReservationDate = reader.GetDateTime(1),
                        ReservationTime = reader.GetTimeSpan(2),
                        NumberOfPlayers = reader.GetInt32(3)
                    });
                }
            }
        }

        // --- HANDLER 1: TEE TIME BOOKING ---
        public IActionResult OnPostBookTime()
        {
            int? memberNum = HttpContext.Session.GetInt32("UserMemberNum");
            int? levelId = HttpContext.Session.GetInt32("UserLevelID");

            if (memberNum == null) return RedirectToPage("/Member/MemberLogin");

            // BUSINESS RULE: Advance Booking Window
            int daysAllowed = (levelId == 1) ? 7 : 2;
            if (NewReservation.ReservationDate > DateTime.Today.AddDays(daysAllowed))
            {
                ModelState.AddModelError("NewReservation.ReservationDate", $"Your membership level only allows booking {daysAllowed} days in advance.");
                return Page();
            }

            using (SqlConnection conn = new SqlConnection(_connectionString))
            {
                string sql = @"INSERT INTO Reservations (MemberNumber, ReservationDate, ReservationTime, NumberOfPlayers) 
                               VALUES (@MN, @RD, @RT, @NP)";
                SqlCommand cmd = new SqlCommand(sql, conn);
                cmd.Parameters.AddWithValue("@MN", memberNum);
                cmd.Parameters.AddWithValue("@RD", NewReservation.ReservationDate);
                cmd.Parameters.AddWithValue("@RT", NewReservation.ReservationTime);
                cmd.Parameters.AddWithValue("@NP", NewReservation.NumberOfPlayers);

                conn.Open();
                cmd.ExecuteNonQuery();
            }

            TempData["SuccessMessage"] = "Tee time successfully reserved!";
            return RedirectToPage();
        }
        public IActionResult OnPostDeleteReservation(int reservationId)
        {
            int? memberNum = HttpContext.Session.GetInt32("UserMemberNum");
            using (SqlConnection conn = new SqlConnection(_connectionString))
            {
                // Security check: Ensure the reservation belongs to the logged-in member
                string sql = "DELETE FROM Reservations WHERE ReservationID = @ID AND MemberNumber = @MN";
                SqlCommand cmd = new SqlCommand(sql, conn);
                cmd.Parameters.AddWithValue("@ID", reservationId);
                cmd.Parameters.AddWithValue("@MN", memberNum);
                conn.Open();
                cmd.ExecuteNonQuery();
            }
            TempData["SuccessMessage"] = "Reservation cancelled successfully.";
            return RedirectToPage();
        }

        // --- HANDLER 2: RECORD SCORE ---
        public IActionResult OnPostRecordScore()
        {
            int? memberNum = HttpContext.Session.GetInt32("UserMemberNum");
            if (memberNum == null) return RedirectToPage("/Member/MemberLogin");
            if (NewScore.PlayDate < new DateTime(1753, 1, 1))
            {
                NewScore.PlayDate = DateTime.Today;
            }

            // BUSINESS RULE: Total Score Calculation
            NewScore.TotalGrossScore = NewScore.H1 + NewScore.H2 + NewScore.H3 + NewScore.H4 + NewScore.H5 +
                                       NewScore.H6 + NewScore.H7 + NewScore.H8 + NewScore.H9 + NewScore.H10 +
                                       NewScore.H11 + NewScore.H12 + NewScore.H13 + NewScore.H14 + NewScore.H15 +
                                       NewScore.H16 + NewScore.H17 + NewScore.H18;

            // BUSINESS RULE: Handicap Differential Formula
            // (Score - Rating) * 113 / Slope
            decimal differential = (NewScore.TotalGrossScore - NewScore.CourseRating) * 113 / NewScore.SlopeRating;

            using (SqlConnection conn = new SqlConnection(_connectionString))
            {
                string sql = @"INSERT INTO Scores (MemberNumber, DatePlayed, GolfCourse, TeeColor, CourseRating, SlopeRating, 
                               H1, H2, H3, H4, H5, H6, H7, H8, H9, H10, H11, H12, H13, H14, H15, H16, H17, H18, 
                               TotalGrossScore, HandicapDifferential) 
                               VALUES (@MN, @DP, @GC, @TC, @CR, @SR, 
                               @H1, @H2, @H3, @H4, @H5, @H6, @H7, @H8, @H9, @H10, @H11, @H12, @H13, @H14, @H15, @H16, @H17, @H18, 
                               @TGS, @HD)";

                SqlCommand cmd = new SqlCommand(sql, conn);
                cmd.Parameters.AddWithValue("@MN", memberNum);
                cmd.Parameters.AddWithValue("@DP", NewScore.PlayDate);
                cmd.Parameters.AddWithValue("@GC", NewScore.CourseName);
                cmd.Parameters.AddWithValue("@TC", NewScore.TeeColor);
                cmd.Parameters.AddWithValue("@CR", NewScore.CourseRating);
                cmd.Parameters.AddWithValue("@SR", NewScore.SlopeRating);

                // Add Hole Parameters H1-H18
                cmd.Parameters.AddWithValue("@H1", NewScore.H1); cmd.Parameters.AddWithValue("@H2", NewScore.H2);
                cmd.Parameters.AddWithValue("@H3", NewScore.H3); cmd.Parameters.AddWithValue("@H4", NewScore.H4);
                cmd.Parameters.AddWithValue("@H5", NewScore.H5); cmd.Parameters.AddWithValue("@H6", NewScore.H6);
                cmd.Parameters.AddWithValue("@H7", NewScore.H7); cmd.Parameters.AddWithValue("@H8", NewScore.H8);
                cmd.Parameters.AddWithValue("@H9", NewScore.H9); cmd.Parameters.AddWithValue("@H10", NewScore.H10);
                cmd.Parameters.AddWithValue("@H11", NewScore.H11); cmd.Parameters.AddWithValue("@H12", NewScore.H12);
                cmd.Parameters.AddWithValue("@H13", NewScore.H13); cmd.Parameters.AddWithValue("@H14", NewScore.H14);
                cmd.Parameters.AddWithValue("@H15", NewScore.H15); cmd.Parameters.AddWithValue("@H16", NewScore.H16);
                cmd.Parameters.AddWithValue("@H17", NewScore.H17); cmd.Parameters.AddWithValue("@H18", NewScore.H18);
               
                cmd.Parameters.AddWithValue("@TGS", NewScore.TotalGrossScore);
                cmd.Parameters.AddWithValue("@HD", differential);

                conn.Open();
                cmd.ExecuteNonQuery();
            }

            TempData["SuccessMessage"] = "Scorecard submitted and differential calculated!";
            return RedirectToPage();
        }
        public IActionResult OnPostRequestStandingTime(string RequestedDayOfWeek, DateTime StartDate, DateTime EndDate, TimeSpan RequestedTeeTime)
        {
            int? memberNum = HttpContext.Session.GetInt32("UserMemberNum");
            int? levelId = HttpContext.Session.GetInt32("UserLevelID");

            // BUSINESS RULE: Only Gold Members (Level 1) can request standing tee times
            if (levelId != 1)
            {
                TempData["ErrorMessage"] = "Only Gold members are eligible to request standing tee times.";
                return RedirectToPage();
            }

            // Basic Validation: Ensure End Date is after Start Date
            if (EndDate <= StartDate)
            {
                TempData["ErrorMessage"] = "End Date must be after the Start Date.";
                return RedirectToPage();
            }

            using (SqlConnection conn = new SqlConnection(_connectionString))
            {
                string sql = @"INSERT INTO StandingTeeTimeRequests 
                       (MemberNumber, RequestedDayOfWeek, RequestedTeeTime, StartDate, EndDate, IsApproved) 
                       VALUES (@MN, @DW, @TT, @SD, @ED, 0)";

                SqlCommand cmd = new SqlCommand(sql, conn);
                cmd.Parameters.AddWithValue("@MN", memberNum);
                cmd.Parameters.AddWithValue("@DW", RequestedDayOfWeek);
                cmd.Parameters.AddWithValue("@TT", RequestedTeeTime);
                cmd.Parameters.AddWithValue("@SD", StartDate);
                cmd.Parameters.AddWithValue("@ED", EndDate);

                conn.Open();
                cmd.ExecuteNonQuery();
            }

            TempData["SuccessMessage"] = "Standing Tee Time request submitted for Pro Shop approval.";
            return RedirectToPage();
        }
    }
}