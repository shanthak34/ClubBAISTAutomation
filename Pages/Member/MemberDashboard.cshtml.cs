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

        // ── Bound properties ──────────────────────────────────────────────────
        [BindProperty]
        public Reservation NewReservation { get; set; } = new();

        [BindProperty]
        public PlayerScore NewScore { get; set; } = new();

        public List<Reservation> MyReservations { get; set; } = new();
        public decimal CurrentHandicap { get; set; }

        // Display helpers set in OnGet so the view can show the member's name/level
        public string MemberName { get; set; } = "";
        public string MemberLevel { get; set; } = "";   // "Gold", "Silver", "Bronze"
        public bool IsGoldMember { get; set; }

        // ── GET ───────────────────────────────────────────────────────────────
        public IActionResult OnGet()
        {
            int? memberNum = HttpContext.Session.GetInt32("UserMemberNum");
            int? levelId = HttpContext.Session.GetInt32("UserLevelID");

            if (memberNum == null) return RedirectToPage("/Member/MemberLogin");

            // Set level display string
            MemberLevel = levelId switch { 1 => "Gold", 2 => "Silver", 3 => "Bronze", _ => "Member" };
            IsGoldMember = (levelId == 1);

            // Safe default so the form is never null
            NewReservation = new Reservation { ReservationDate = DateTime.Today };

            using (SqlConnection conn = new SqlConnection(_connectionString))
            {
                conn.Open();

                // 1. Member display name
                using (var cmd = new SqlCommand(
                    "SELECT FirstName + ' ' + LastName FROM Member WHERE MemberNumber = @MN", conn))
                {
                    cmd.Parameters.AddWithValue("@MN", memberNum);
                    var name = cmd.ExecuteScalar();
                    MemberName = name?.ToString() ?? "";
                }

                // 2. Upcoming reservations (future only, ordered soonest first)
                using (var cmd = new SqlCommand(
                    @"SELECT ReservationID, ReservationDate, ReservationTime, NumberOfPlayers
                      FROM   Reservations
                      WHERE  MemberNumber = @MN
                        AND  ReservationDate >= CAST(GETDATE() AS DATE)
                      ORDER  BY ReservationDate, ReservationTime", conn))
                {
                    cmd.Parameters.AddWithValue("@MN", memberNum);
                    using var reader = cmd.ExecuteReader();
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

                // 3. Handicap index: average of best 8 differentials from last 20 rounds
                //    (WHS simplified – uses best 8 of most recent 20)
                using (var cmd = new SqlCommand(
                    @"SELECT AVG(HandicapDifferential)
                      FROM (
                          SELECT TOP 8 HandicapDifferential
                          FROM (
                              SELECT TOP 20 HandicapDifferential
                              FROM   Scores
                              WHERE  MemberNumber = @MN
                              ORDER  BY DatePlayed DESC
                          ) AS Last20
                          ORDER  BY HandicapDifferential ASC
                      ) AS Best8", conn))
                {
                    cmd.Parameters.AddWithValue("@MN", memberNum);
                    var result = cmd.ExecuteScalar();
                    CurrentHandicap = (result != null && result != DBNull.Value)
                        ? Math.Round(Convert.ToDecimal(result), 1)
                        : 0;
                }
            }

            return Page();
        }

        // ── POST: Book a tee time ─────────────────────────────────────────────
        public IActionResult OnPostBookTime()
        {
            int? memberNum = HttpContext.Session.GetInt32("UserMemberNum");
            int? levelId = HttpContext.Session.GetInt32("UserLevelID");

            if (memberNum == null) return RedirectToPage("/Member/MemberLogin");

            // BUSINESS RULE 4: Cannot book in the past
            if (NewReservation.ReservationDate < DateTime.Today)
            {
                TempData["ErrorMessage"] = "You cannot book a tee time in the past.";
                return RedirectToPage();
            }

            // BUSINESS RULE: Max 7-day advance window (all members per spec)
            if (NewReservation.ReservationDate > DateTime.Today.AddDays(7))
            {
                TempData["ErrorMessage"] = "Tee times can only be booked up to 7 days in advance.";
                return RedirectToPage();
            }

            // BUSINESS RULE: Golf season April 1 – September 30
            int month = NewReservation.ReservationDate.Month;
            if (month < 4 || month > 9)
            {
                TempData["ErrorMessage"] = "Reservations can only be made during the golf season (April 1 – September 30).";
                return RedirectToPage();
            }

            // BUSINESS RULE: Tee times must be a valid 8-minute slot starting 7:00 AM
            var seasonStart = new TimeSpan(7, 0, 0);
            var seasonEnd = new TimeSpan(18, 0, 0); // last slot ~6 PM
            var teeTime = NewReservation.ReservationTime;
            if (teeTime < seasonStart || teeTime > seasonEnd)
            {
                TempData["ErrorMessage"] = "Tee times must be between 7:00 AM and 6:00 PM.";
                return RedirectToPage();
            }
            int minutesFromStart = (int)(teeTime - seasonStart).TotalMinutes;
            if (minutesFromStart % 8 != 0)
            {
                TempData["ErrorMessage"] = "Please select a valid 8-minute tee time slot (7:00, 7:08, 7:16...).";
                return RedirectToPage();
            }

            // BUSINESS RULE 1: 1–4 players only
            if (NewReservation.NumberOfPlayers < 1 || NewReservation.NumberOfPlayers > 4)
            {
                TempData["ErrorMessage"] = "A reservation must have between 1 and 4 players.";
                return RedirectToPage();
            }

            // BUSINESS RULE 7: Validate time slot is allowed for this membership level
            // Gold = anytime | Silver = before 15:00 or after 17:30 on weekdays, after 11:00 on weekends
            // Bronze = before 15:00 or after 18:00 on weekdays, after 13:00 on weekends
            if (!IsTimeAllowed(NewReservation.ReservationDate, NewReservation.ReservationTime, levelId ?? 3))
            {
                TempData["ErrorMessage"] = "That tee time is not available for your membership level. " +
                                           "Please review the allowed playing hours.";
                return RedirectToPage();
            }

            // BUSINESS RULE 2: Member cannot have more than 4 upcoming reservations
            int existingCount = 0;
            using (SqlConnection conn = new SqlConnection(_connectionString))
            {
                conn.Open();
                using var countCmd = new SqlCommand(
                    @"SELECT COUNT(*) FROM Reservations
                      WHERE MemberNumber = @MN
                        AND ReservationDate >= CAST(GETDATE() AS DATE)", conn);
                countCmd.Parameters.AddWithValue("@MN", memberNum);
                existingCount = (int)countCmd.ExecuteScalar();
            }

            if (existingCount >= 4)
            {
                TempData["ErrorMessage"] = "You already have 4 upcoming reservations. " +
                                           "Please cancel one before booking another.";
                return RedirectToPage();
            }

            // All rules passed — insert
            using (SqlConnection conn = new SqlConnection(_connectionString))
            {
                conn.Open();
                using var cmd = new SqlCommand(
                    @"INSERT INTO Reservations (MemberNumber, ReservationDate, ReservationTime, NumberOfPlayers)
                      VALUES (@MN, @RD, @RT, @NP)", conn);
                cmd.Parameters.AddWithValue("@MN", memberNum);
                cmd.Parameters.AddWithValue("@RD", NewReservation.ReservationDate);
                cmd.Parameters.AddWithValue("@RT", NewReservation.ReservationTime);
                cmd.Parameters.AddWithValue("@NP", NewReservation.NumberOfPlayers);
                cmd.ExecuteNonQuery();
            }

            TempData["SuccessMessage"] = "Tee time successfully reserved!";
            return RedirectToPage();
        }

        // ── POST: Update a reservation (member edit) ────────────────────────
        public IActionResult OnPostUpdateReservation(
            int reservationId, DateTime reservationDate, TimeSpan reservationTime, int numberOfPlayers)
        {
            int? memberNum = HttpContext.Session.GetInt32("UserMemberNum");
            int? levelId = HttpContext.Session.GetInt32("UserLevelID");
            if (memberNum == null) return RedirectToPage("/Member/MemberLogin");

            // BUSINESS RULE 4: No past dates
            if (reservationDate < DateTime.Today)
            {
                TempData["ErrorMessage"] = "Reservation date cannot be in the past.";
                return RedirectToPage();
            }
            // Golf season only
            if (reservationDate.Month < 4 || reservationDate.Month > 9)
            {
                TempData["ErrorMessage"] = "Reservations can only be made during the golf season (April 1 – September 30).";
                return RedirectToPage();
            }
            // Max 7 days ahead
            if (reservationDate > DateTime.Today.AddDays(7))
            {
                TempData["ErrorMessage"] = "Tee times can only be booked up to 7 days in advance.";
                return RedirectToPage();
            }
            // Valid 8-minute slot
            var slotStart = new TimeSpan(7, 0, 0);
            var slotEnd = new TimeSpan(18, 0, 0);
            if (reservationTime < slotStart || reservationTime > slotEnd)
            {
                TempData["ErrorMessage"] = "Tee time must be between 7:00 AM and 6:00 PM.";
                return RedirectToPage();
            }
            if ((int)(reservationTime - slotStart).TotalMinutes % 8 != 0)
            {
                TempData["ErrorMessage"] = "Please select a valid 8-minute tee time slot.";
                return RedirectToPage();
            }
            // Time allowed for membership level
            if (!IsTimeAllowed(reservationDate, reservationTime, levelId ?? 3))
            {
                TempData["ErrorMessage"] = "That tee time is not available for your membership level.";
                return RedirectToPage();
            }

            using (SqlConnection conn = new SqlConnection(_connectionString))
            {
                // SECURITY: WHERE includes MemberNumber — member can only edit own reservations
                using var cmd = new SqlCommand(
                    @"UPDATE Reservations
                      SET ReservationDate = @RD, ReservationTime = @RT, NumberOfPlayers = @NP
                      WHERE ReservationID = @ID AND MemberNumber = @MN", conn);
                cmd.Parameters.AddWithValue("@RD", reservationDate);
                cmd.Parameters.AddWithValue("@RT", reservationTime);
                cmd.Parameters.AddWithValue("@NP", numberOfPlayers);
                cmd.Parameters.AddWithValue("@ID", reservationId);
                cmd.Parameters.AddWithValue("@MN", memberNum);
                conn.Open();
                cmd.ExecuteNonQuery();
            }

            TempData["SuccessMessage"] = "Reservation updated successfully.";
            return RedirectToPage();
        }

        // ── POST: Cancel a reservation ────────────────────────────────────────────
        public IActionResult OnPostDeleteReservation(int reservationId)
        {
            int? memberNum = HttpContext.Session.GetInt32("UserMemberNum");
            if (memberNum == null) return RedirectToPage("/Member/MemberLogin");

            using (SqlConnection conn = new SqlConnection(_connectionString))
            {
                // Security: WHERE includes MemberNumber so members can only delete their own
                using var cmd = new SqlCommand(
                    "DELETE FROM Reservations WHERE ReservationID = @ID AND MemberNumber = @MN", conn);
                cmd.Parameters.AddWithValue("@ID", reservationId);
                cmd.Parameters.AddWithValue("@MN", memberNum);
                conn.Open();
                cmd.ExecuteNonQuery();
            }

            TempData["SuccessMessage"] = "Reservation cancelled successfully.";
            return RedirectToPage();
        }

        // ── POST: Standing tee time request (Gold members only) ──────────────
        public IActionResult OnPostRequestStandingTime(
            string RequestedDayOfWeek,
            DateTime StartDate,
            DateTime EndDate,
            TimeSpan RequestedTeeTime)
        {
            int? memberNum = HttpContext.Session.GetInt32("UserMemberNum");
            int? levelId = HttpContext.Session.GetInt32("UserLevelID");

            // BUSINESS RULE: Gold (shareholder) members only
            if (levelId != 1)
            {
                TempData["ErrorMessage"] = "Only Gold members are eligible to request standing tee times.";
                return RedirectToPage();
            }

            // Validate inputs
            if (string.IsNullOrWhiteSpace(RequestedDayOfWeek))
            {
                TempData["ErrorMessage"] = "Please select a day of the week.";
                return RedirectToPage();
            }

            if (StartDate < DateTime.Today)
            {
                TempData["ErrorMessage"] = "Start date cannot be in the past.";
                return RedirectToPage();
            }

            if (EndDate <= StartDate)
            {
                TempData["ErrorMessage"] = "End date must be after the start date.";
                return RedirectToPage();
            }

            // BUSINESS RULE: One active standing tee time per member
            using (SqlConnection conn = new SqlConnection(_connectionString))
            {
                conn.Open();

                using var checkCmd = new SqlCommand(
                    @"SELECT COUNT(*) FROM StandingTeeTimeRequests
                      WHERE MemberNumber = @MN AND EndDate >= CAST(GETDATE() AS DATE)", conn);
                checkCmd.Parameters.AddWithValue("@MN", memberNum);
                int activeCount = (int)checkCmd.ExecuteScalar();

                if (activeCount > 0)
                {
                    TempData["ErrorMessage"] = "You already have an active standing tee time request. " +
                                               "Cancel it before submitting a new one.";
                    return RedirectToPage();
                }

                using var cmd = new SqlCommand(
                    @"INSERT INTO StandingTeeTimeRequests
                        (MemberNumber, RequestedDayOfWeek, RequestedTeeTime, StartDate, EndDate, IsApproved)
                      VALUES (@MN, @DW, @TT, @SD, @ED, 0)", conn);
                cmd.Parameters.AddWithValue("@MN", memberNum);
                cmd.Parameters.AddWithValue("@DW", RequestedDayOfWeek);
                cmd.Parameters.AddWithValue("@TT", RequestedTeeTime);
                cmd.Parameters.AddWithValue("@SD", StartDate);
                cmd.Parameters.AddWithValue("@ED", EndDate);
                cmd.ExecuteNonQuery();
            }

            TempData["SuccessMessage"] = "Standing tee time request submitted for Pro Shop approval.";
            return RedirectToPage();
        }

        // ── POST: Cancel standing tee time ────────────────────────────────────
        public IActionResult OnPostCancelStandingTime(int requestId)
        {
            int? memberNum = HttpContext.Session.GetInt32("UserMemberNum");
            if (memberNum == null) return RedirectToPage("/Member/MemberLogin");

            using (SqlConnection conn = new SqlConnection(_connectionString))
            {
                using var cmd = new SqlCommand(
                    "DELETE FROM StandingTeeTimeRequests WHERE RequestID = @ID AND MemberNumber = @MN", conn);
                cmd.Parameters.AddWithValue("@ID", requestId);
                cmd.Parameters.AddWithValue("@MN", memberNum);
                conn.Open();
                cmd.ExecuteNonQuery();
            }

            TempData["SuccessMessage"] = "Standing tee time request cancelled.";
            return RedirectToPage();
        }


        // ── POST: Record a score ──────────────────────────────────────────────
        public IActionResult OnPostRecordScore()
        {
            int? memberNum = HttpContext.Session.GetInt32("UserMemberNum");
            if (memberNum == null) return RedirectToPage("/Member/MemberLogin");

            if (NewScore.PlayDate < new DateTime(1753, 1, 1))
                NewScore.PlayDate = DateTime.Today;

            // BUSINESS RULE: Sum all 18 holes for gross score
            NewScore.TotalGrossScore =
                NewScore.H1 + NewScore.H2 + NewScore.H3 + NewScore.H4 + NewScore.H5 +
                NewScore.H6 + NewScore.H7 + NewScore.H8 + NewScore.H9 + NewScore.H10 +
                NewScore.H11 + NewScore.H12 + NewScore.H13 + NewScore.H14 + NewScore.H15 +
                NewScore.H16 + NewScore.H17 + NewScore.H18;

            // BUSINESS RULE: WHS Handicap Differential = (Score - Rating) * 113 / Slope
            NewScore.HandicapDifferential =
                (NewScore.TotalGrossScore - NewScore.CourseRating) * 113 / NewScore.SlopeRating;

            using (SqlConnection conn = new SqlConnection(_connectionString))
            {
                string sql = @"INSERT INTO Scores
                    (MemberNumber, DatePlayed, GolfCourse, TeeColor, CourseRating, SlopeRating,
                     H1,  H2,  H3,  H4,  H5,  H6,  H7,  H8,  H9,
                     H10, H11, H12, H13, H14, H15, H16, H17, H18,
                     TotalGrossScore, HandicapDifferential)
                    VALUES
                    (@MN, @DP, @GC, @TC, @CR, @SR,
                     @H1,  @H2,  @H3,  @H4,  @H5,  @H6,  @H7,  @H8,  @H9,
                     @H10, @H11, @H12, @H13, @H14, @H15, @H16, @H17, @H18,
                     @TGS, @HD)";

                SqlCommand cmd = new SqlCommand(sql, conn);
                cmd.Parameters.AddWithValue("@MN", memberNum);
                cmd.Parameters.AddWithValue("@DP", NewScore.PlayDate);
                cmd.Parameters.AddWithValue("@GC", NewScore.CourseName);
                cmd.Parameters.AddWithValue("@TC", NewScore.TeeColor);
                cmd.Parameters.AddWithValue("@CR", NewScore.CourseRating);
                cmd.Parameters.AddWithValue("@SR", NewScore.SlopeRating);
                cmd.Parameters.AddWithValue("@H1", NewScore.H1);
                cmd.Parameters.AddWithValue("@H2", NewScore.H2);
                cmd.Parameters.AddWithValue("@H3", NewScore.H3);
                cmd.Parameters.AddWithValue("@H4", NewScore.H4);
                cmd.Parameters.AddWithValue("@H5", NewScore.H5);
                cmd.Parameters.AddWithValue("@H6", NewScore.H6);
                cmd.Parameters.AddWithValue("@H7", NewScore.H7);
                cmd.Parameters.AddWithValue("@H8", NewScore.H8);
                cmd.Parameters.AddWithValue("@H9", NewScore.H9);
                cmd.Parameters.AddWithValue("@H10", NewScore.H10);
                cmd.Parameters.AddWithValue("@H11", NewScore.H11);
                cmd.Parameters.AddWithValue("@H12", NewScore.H12);
                cmd.Parameters.AddWithValue("@H13", NewScore.H13);
                cmd.Parameters.AddWithValue("@H14", NewScore.H14);
                cmd.Parameters.AddWithValue("@H15", NewScore.H15);
                cmd.Parameters.AddWithValue("@H16", NewScore.H16);
                cmd.Parameters.AddWithValue("@H17", NewScore.H17);
                cmd.Parameters.AddWithValue("@H18", NewScore.H18);
                cmd.Parameters.AddWithValue("@TGS", NewScore.TotalGrossScore);
                cmd.Parameters.AddWithValue("@HD", NewScore.HandicapDifferential);
                conn.Open();
                cmd.ExecuteNonQuery();
            }

            TempData["SuccessMessage"] = "Scorecard submitted! Handicap differential: " +
                                         NewScore.HandicapDifferential.ToString("F1");
            return RedirectToPage();
        }

        // ── Helper: Membership time-slot validation ───────────────────────────
        // Based on the Club BAIST playing hours table in the business problem doc
        private bool IsTimeAllowed(DateTime date, TimeSpan time, int levelId)
        {
            // Gold: anytime within operating hours (7 AM – 6 PM already validated above)
            if (levelId == 1) return true;

            bool isWeekend = date.DayOfWeek == DayOfWeek.Saturday
                          || date.DayOfWeek == DayOfWeek.Sunday;

            if (levelId == 2) // Silver
            {
                if (isWeekend) return time >= new TimeSpan(11, 0, 0);
                return time < new TimeSpan(15, 0, 0) || time >= new TimeSpan(17, 30, 0);
            }

            if (levelId == 3) // Bronze
            {
                if (isWeekend) return time >= new TimeSpan(13, 0, 0);
                return time < new TimeSpan(15, 0, 0) || time >= new TimeSpan(18, 0, 0);
            }

            return false;
        }
    }
}