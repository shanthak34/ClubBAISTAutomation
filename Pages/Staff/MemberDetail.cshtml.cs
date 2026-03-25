using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.Data.SqlClient;



namespace ClubBAISTAutomation.Pages.Staff
{
    public class MemberDetailModel : PageModel
    {
        private readonly string _connectionString;

        public MemberDetailModel(IConfiguration configuration)
        {
            _connectionString = configuration.GetConnectionString("DefaultConnection");
        }

        // ── Member profile ────────────────────────────────────────────────────
        public int MemberNumber { get; set; }
        public string FirstName { get; set; } = "";
        public string LastName { get; set; } = "";
        public string Level { get; set; } = "";
        public bool IsShareholder { get; set; }
        public int YearsAsMember { get; set; }
        public bool IsActive { get; set; }
        public string Username { get; set; } = "";

        // ── Upcoming reservations ─────────────────────────────────────────────
        public List<ReservationRow> Reservations { get; set; } = new();

        // ── Recent scores ─────────────────────────────────────────────────────
        public List<ScoreRow> Scores { get; set; } = new();
        public decimal HandicapIndex { get; set; }

        public class ReservationRow
        {
            public int ReservationID { get; set; }
            public DateTime ReservationDate { get; set; }
            public TimeSpan ReservationTime { get; set; }
            public int NumberOfPlayers { get; set; }
        }

        public class ScoreRow
        {
            public DateTime DatePlayed { get; set; }
            public string CourseName { get; set; } = "";
            public string TeeColor { get; set; } = "";
            public int TotalGrossScore { get; set; }
            public decimal HandicapDifferential { get; set; }
        }

        // ── GET ───────────────────────────────────────────────────────────────
        public IActionResult OnGet(int id)
        {
            if (HttpContext.Session.GetString("StaffRole") != "Admin")
                return RedirectToPage("/Staff/StaffLogin");

            using (SqlConnection conn = new SqlConnection(_connectionString))
            {
                conn.Open();

                // Member profile + username
                using (var cmd = new SqlCommand(
                    @"SELECT M.MemberNumber, M.FirstName, M.LastName,
                             CASE M.LevelID WHEN 1 THEN 'Gold' WHEN 2 THEN 'Silver' ELSE 'Bronze' END,
                             M.IsShareholder, M.YearsAsMember, M.IsActive,
                             ISNULL(A.Username, '—')
                      FROM   Member M
                      LEFT   JOIN Accounts A ON M.MemberNumber = A.MemberNumber AND A.Role = 'Member'
                      WHERE  M.MemberNumber = @ID", conn))
                {
                    cmd.Parameters.AddWithValue("@ID", id);
                    using var r = cmd.ExecuteReader();
                    if (!r.Read()) return NotFound();

                    MemberNumber = r.GetInt32(0);
                    FirstName = r.GetString(1);
                    LastName = r.GetString(2);
                    Level = r.GetString(3);
                    IsShareholder = r.GetBoolean(4);
                    YearsAsMember = r.GetInt32(5);
                    IsActive = r.GetBoolean(6);
                    Username = r.GetString(7);
                }

                // Upcoming reservations
                using (var cmd = new SqlCommand(
                    @"SELECT ReservationID, ReservationDate, ReservationTime, NumberOfPlayers
                      FROM   Reservations
                      WHERE  MemberNumber = @ID AND ReservationDate >= CAST(GETDATE() AS DATE)
                      ORDER  BY ReservationDate, ReservationTime", conn))
                {
                    cmd.Parameters.AddWithValue("@ID", id);
                    using var r = cmd.ExecuteReader();
                    while (r.Read())
                    {
                        Reservations.Add(new ReservationRow
                        {
                            ReservationID = r.GetInt32(0),
                            ReservationDate = r.GetDateTime(1),
                            ReservationTime = r.GetTimeSpan(2),
                            NumberOfPlayers = r.GetInt32(3)
                        });
                    }
                }

                // Last 5 scores
                using (var cmd = new SqlCommand(
                    @"SELECT TOP 5 DatePlayed, GolfCourse, TeeColor, TotalGrossScore, HandicapDifferential
                      FROM   Scores
                      WHERE  MemberNumber = @ID
                      ORDER  BY DatePlayed DESC", conn))
                {
                    cmd.Parameters.AddWithValue("@ID", id);
                    using var r = cmd.ExecuteReader();
                    while (r.Read())
                    {
                        Scores.Add(new ScoreRow
                        {
                            DatePlayed = r.GetDateTime(0),
                            CourseName = r.GetString(1),
                            TeeColor = r.GetString(2),
                            TotalGrossScore = r.GetInt32(3),
                            HandicapDifferential = r.GetDecimal(4)
                        });
                    }
                }

                // Handicap index (best 8 of last 20)
                using (var cmd = new SqlCommand(
                    @"SELECT AVG(HandicapDifferential)
                      FROM (
                          SELECT TOP 8 HandicapDifferential
                          FROM (
                              SELECT TOP 20 HandicapDifferential
                              FROM   Scores WHERE MemberNumber = @ID
                              ORDER  BY DatePlayed DESC
                          ) AS Last20
                          ORDER BY HandicapDifferential ASC
                      ) AS Best8", conn))
                {
                    cmd.Parameters.AddWithValue("@ID", id);
                    var result = cmd.ExecuteScalar();
                    HandicapIndex = (result != null && result != DBNull.Value)
                        ? Math.Round(Convert.ToDecimal(result), 1) : 0;
                }
            }

            return Page();
        }

        // ── POST: Toggle active from detail page ──────────────────────────────
        public IActionResult OnPostToggleActive(int memberNumber, bool currentStatus)
        {
            if (HttpContext.Session.GetString("StaffRole") != "Admin")
                return RedirectToPage("/Staff/StaffLogin");

            using (SqlConnection conn = new SqlConnection(_connectionString))
            {
                using var cmd = new SqlCommand(
                    "UPDATE Member SET IsActive = @A WHERE MemberNumber = @MN", conn);
                cmd.Parameters.AddWithValue("@A", currentStatus ? 0 : 1);
                cmd.Parameters.AddWithValue("@MN", memberNumber);
                conn.Open();
                cmd.ExecuteNonQuery();
            }

            TempData["SuccessMessage"] = currentStatus ? "Member deactivated." : "Member reactivated.";
            return RedirectToPage(new { id = memberNumber });
        }
    }
}