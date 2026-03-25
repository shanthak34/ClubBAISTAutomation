using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.Data.SqlClient;
using ClubBAISTAutomation.Models;

namespace ClubBAISTAutomation.Pages.Staff
{
    public class MemberListModel : PageModel
    {
        private readonly string _connectionString;

        public MemberListModel(IConfiguration configuration)
        {
            _connectionString = configuration.GetConnectionString("DefaultConnection");
        }

        // ── Page data ─────────────────────────────────────────────────────────
        public List<MembershipApplication> Applications { get; set; } = new();
        public List<MemberSummary> Members { get; set; } = new();
        public List<ReservationSummary> Reservations { get; set; } = new();

        // ── Filter / tab state ────────────────────────────────────────────────
        [BindProperty(SupportsGet = true)]
        public string SearchTerm { get; set; } = "";

        [BindProperty(SupportsGet = true)]
        public string StatusFilter { get; set; } = "All";

        [BindProperty(SupportsGet = true)]
        public string ActiveTab { get; set; } = "applications";

        // ── Header stat cards ─────────────────────────────────────────────────
        public int TotalMembers { get; set; }
        public int ActiveMembers { get; set; }
        public int PendingApps { get; set; }
        public int TodayBookings { get; set; }

        // ── DTOs ──────────────────────────────────────────────────────────────
        public class MemberSummary
        {
            public int MemberNumber { get; set; }
            public string FirstName { get; set; } = "";
            public string LastName { get; set; } = "";
            public string Level { get; set; } = "";
            public bool IsActive { get; set; }
            public string Username { get; set; } = "";
        }

        public class ReservationSummary
        {
            public int ReservationID { get; set; }
            public string MemberName { get; set; } = "";
            public int MemberNumber { get; set; }
            public DateTime ReservationDate { get; set; }
            public TimeSpan ReservationTime { get; set; }
            public int NumberOfPlayers { get; set; }
        }

        // ── GET ───────────────────────────────────────────────────────────────
        public IActionResult OnGet()
        {
            if (HttpContext.Session.GetString("StaffRole") != "Admin")
                return RedirectToPage("/Staff/StaffLogin");

            using (SqlConnection conn = new SqlConnection(_connectionString))
            {
                conn.Open();
                LoadStats(conn);
                LoadApplications(conn);
                LoadMembers(conn);
                LoadReservations(conn);
            }
            return Page();
        }

        // ── Stats ─────────────────────────────────────────────────────────────
        private void LoadStats(SqlConnection conn)
        {
            using var cmd = new SqlCommand(@"
                SELECT
                    COUNT(*) AS Total,
                    SUM(CASE WHEN IsActive = 1 THEN 1 ELSE 0 END) AS Active,
                    (SELECT COUNT(*) FROM MembershipApplications WHERE ApplicationStatus = 'Pending') AS Pending,
                    (SELECT COUNT(*) FROM Reservations WHERE CAST(ReservationDate AS DATE) = CAST(GETDATE() AS DATE)) AS Today
                FROM Member", conn);

            using var r = cmd.ExecuteReader();
            if (r.Read())
            {
                TotalMembers = r.GetInt32(0);
                ActiveMembers = r.GetInt32(1);
                PendingApps = r.GetInt32(2);
                TodayBookings = r.GetInt32(3);
            }
        }

        // ── Applications ──────────────────────────────────────────────────────
        private void LoadApplications(SqlConnection conn)
        {
            using var cmd = new SqlCommand(@"
                SELECT ApplicationID, FirstName, LastName,
                       MembershipTypeApplied, ApplicationStatus, ApplicationDate
                FROM   MembershipApplications
                WHERE  (@Status = 'All' OR ApplicationStatus = @Status)
                  AND  (@Search = '' OR FirstName + ' ' + LastName LIKE '%' + @Search + '%')
                ORDER  BY ApplicationDate DESC", conn);

            cmd.Parameters.AddWithValue("@Status", StatusFilter ?? "All");
            cmd.Parameters.AddWithValue("@Search", SearchTerm ?? "");

            using var r = cmd.ExecuteReader();
            while (r.Read())
            {
                Applications.Add(new MembershipApplication
                {
                    ApplicationID = r.GetInt32(0),
                    FirstName = r.GetString(1),
                    LastName = r.GetString(2),
                    MembershipTypeApplied = r.GetString(3),
                    ApplicationStatus = r.GetString(4),
                    ApplicationDate = r.GetDateTime(5)
                });
            }
        }

        // ── Members ───────────────────────────────────────────────────────────
        private void LoadMembers(SqlConnection conn)
        {
            using var cmd = new SqlCommand(@"
                SELECT M.MemberNumber,
                       M.FirstName, M.LastName,
                       CASE M.LevelID WHEN 1 THEN 'Gold' WHEN 2 THEN 'Silver' ELSE 'Bronze' END AS Level,
                       M.IsActive,
                       ISNULL(A.Username, '—') AS Username
                FROM   Member M
                LEFT   JOIN Accounts A ON M.MemberNumber = A.MemberNumber AND A.Role = 'Member'
                WHERE  @Search = '' OR M.FirstName + ' ' + M.LastName LIKE '%' + @Search + '%'
                ORDER  BY M.LastName, M.FirstName", conn);

            cmd.Parameters.AddWithValue("@Search", SearchTerm ?? "");

            using var r = cmd.ExecuteReader();
            while (r.Read())
            {
                Members.Add(new MemberSummary
                {
                    MemberNumber = r.GetInt32(0),
                    FirstName = r.GetString(1),
                    LastName = r.GetString(2),
                    Level = r.GetString(3),
                    IsActive = r.GetBoolean(4),
                    Username = r.GetString(5)
                });
            }
        }

        // ── Reservations ──────────────────────────────────────────────────────
        private void LoadReservations(SqlConnection conn)
        {
            using var cmd = new SqlCommand(@"
                SELECT R.ReservationID,
                       M.FirstName + ' ' + M.LastName AS MemberName,
                       R.MemberNumber,
                       R.ReservationDate, R.ReservationTime, R.NumberOfPlayers
                FROM   Reservations R
                JOIN   Member M ON R.MemberNumber = M.MemberNumber
                WHERE  R.ReservationDate >= CAST(GETDATE() AS DATE)
                  AND  (@Search = '' OR M.FirstName + ' ' + M.LastName LIKE '%' + @Search + '%')
                ORDER  BY R.ReservationDate, R.ReservationTime", conn);

            cmd.Parameters.AddWithValue("@Search", SearchTerm ?? "");

            using var r = cmd.ExecuteReader();
            while (r.Read())
            {
                Reservations.Add(new ReservationSummary
                {
                    ReservationID = r.GetInt32(0),
                    MemberName = r.GetString(1),
                    MemberNumber = r.GetInt32(2),
                    ReservationDate = r.GetDateTime(3),
                    ReservationTime = r.GetTimeSpan(4),
                    NumberOfPlayers = r.GetInt32(5)
                });
            }
        }

        // ── POST: Approve / Reject / Waitlist / Hold ──────────────────────────
        public IActionResult OnPostUpdateStatus(int appId, string newStatus)
        {
            if (HttpContext.Session.GetString("StaffRole") != "Admin")
                return RedirectToPage("/Staff/StaffLogin");

            var allowed = new[] { "Accepted", "Denied", "Waitlisted", "On-hold" };
            if (!allowed.Contains(newStatus))
            {
                TempData["ErrorMessage"] = "Invalid status value.";
                return RedirectToPage(new { ActiveTab = "applications" });
            }

            using (SqlConnection conn = new SqlConnection(_connectionString))
            {
                conn.Open();
                SqlTransaction tx = conn.BeginTransaction();
                try
                {
                    // 1. Update status
                    using (var cmd = new SqlCommand(
                        "UPDATE MembershipApplications SET ApplicationStatus = @S WHERE ApplicationID = @ID",
                        conn, tx))
                    {
                        cmd.Parameters.AddWithValue("@S", newStatus);
                        cmd.Parameters.AddWithValue("@ID", appId);
                        cmd.ExecuteNonQuery();
                    }

                    // 2. If Accepted — create Member + Account (your original logic, preserved)
                    if (newStatus == "Accepted")
                    {
                        string firstName = "", lastName = "", memberType = "";

                        using (var getCmd = new SqlCommand(
                            "SELECT FirstName, LastName, MembershipTypeApplied FROM MembershipApplications WHERE ApplicationID = @ID",
                            conn, tx))
                        {
                            getCmd.Parameters.AddWithValue("@ID", appId);
                            using var r = getCmd.ExecuteReader();
                            if (r.Read())
                            {
                                firstName = r["FirstName"].ToString()!;
                                lastName = r["LastName"].ToString()!;
                                memberType = r["MembershipTypeApplied"].ToString()!;
                            }
                        }

                        int levelId = memberType switch
                        {
                            "Gold" => 1,
                            "Silver" => 2,
                            _ => 3
                        };

                        // Insert Member — OUTPUT returns new MemberNumber
                        int newMemberNumber;
                        using (var memberCmd = new SqlCommand(
                            @"INSERT INTO Member (FirstName, LastName, LevelID, IsShareholder, YearsAsMember, IsActive)
                              OUTPUT INSERTED.MemberNumber
                              VALUES (@FN, @LN, @LID, @IS, 0, 1)",
                            conn, tx))
                        {
                            memberCmd.Parameters.AddWithValue("@FN", firstName);
                            memberCmd.Parameters.AddWithValue("@LN", lastName);
                            memberCmd.Parameters.AddWithValue("@LID", levelId);
                            memberCmd.Parameters.AddWithValue("@IS", levelId == 1 ? 1 : 0);
                            newMemberNumber = (int)memberCmd.ExecuteScalar();
                        }

                        // Auto-generate username — append MemberNumber if duplicate
                        string baseUsername = (firstName[0].ToString() + lastName).ToLower().Replace(" ", "");
                        string username = baseUsername;

                        using (var checkCmd = new SqlCommand(
                            "SELECT COUNT(*) FROM Accounts WHERE Username = @U", conn, tx))
                        {
                            checkCmd.Parameters.AddWithValue("@U", username);
                            if ((int)checkCmd.ExecuteScalar() > 0)
                                username = baseUsername + newMemberNumber;
                        }

                        // Create login account with temporary password
                        using (var accountCmd = new SqlCommand(
                            "INSERT INTO Accounts (Username, PasswordHash, Role, MemberNumber) VALUES (@U, @P, 'Member', @MN)",
                            conn, tx))
                        {
                            accountCmd.Parameters.AddWithValue("@U", username);
                            accountCmd.Parameters.AddWithValue("@P", "Welcome2026!");
                            accountCmd.Parameters.AddWithValue("@MN", newMemberNumber);
                            accountCmd.ExecuteNonQuery();
                        }

                        TempData["SuccessMessage"] = $"Approved! Login created — Username: {username} | Temp password: Welcome2026!";
                    }
                    else
                    {
                        TempData["SuccessMessage"] = $"Application marked as {newStatus}.";
                    }

                    tx.Commit();
                    return RedirectToPage(new { ActiveTab = "applications" });
                }
                catch (Exception ex)
                {
                    tx.Rollback();
                    TempData["ErrorMessage"] = "Update failed: " + ex.Message;
                    return RedirectToPage(new { ActiveTab = "applications" });
                }
            }
        }

        // ── POST: Cancel a reservation ────────────────────────────────────────
        public IActionResult OnPostDeleteReservation(int reservationId)
        {
            if (HttpContext.Session.GetString("StaffRole") != "Admin")
                return RedirectToPage("/Staff/StaffLogin");

            using (SqlConnection conn = new SqlConnection(_connectionString))
            {
                using var cmd = new SqlCommand(
                    "DELETE FROM Reservations WHERE ReservationID = @ID", conn);
                cmd.Parameters.AddWithValue("@ID", reservationId);
                conn.Open();
                cmd.ExecuteNonQuery();
            }

            TempData["SuccessMessage"] = "Reservation cancelled.";
            return RedirectToPage(new { ActiveTab = "reservations" });
        }

        // ── POST: Update a reservation (staff edit) ───────────────────────────
        public IActionResult OnPostUpdateReservation(
            int reservationId, DateTime reservationDate, TimeSpan reservationTime, int numberOfPlayers)
        {
            if (HttpContext.Session.GetString("StaffRole") != "Admin")
                return RedirectToPage("/Staff/StaffLogin");

            if (reservationDate < DateTime.Today)
            {
                TempData["ErrorMessage"] = "Reservation date cannot be in the past.";
                return RedirectToPage(new { ActiveTab = "reservations" });
            }
            if (reservationDate.Month < 4 || reservationDate.Month > 9)
            {
                TempData["ErrorMessage"] = "Reservations must be within the golf season (April-September).";
                return RedirectToPage(new { ActiveTab = "reservations" });
            }
            if (numberOfPlayers < 1 || numberOfPlayers > 4)
            {
                TempData["ErrorMessage"] = "Number of players must be between 1 and 4.";
                return RedirectToPage(new { ActiveTab = "reservations" });
            }
            var slotStart = new TimeSpan(7, 0, 0);
            var slotEnd = new TimeSpan(18, 0, 0);
            if (reservationTime < slotStart || reservationTime > slotEnd)
            {
                TempData["ErrorMessage"] = "Tee time must be between 7:00 AM and 6:00 PM.";
                return RedirectToPage(new { ActiveTab = "reservations" });
            }
            if ((int)(reservationTime - slotStart).TotalMinutes % 8 != 0)
            {
                TempData["ErrorMessage"] = "Tee time must be a valid 8-minute slot (7:00, 7:08, 7:16...).";
                return RedirectToPage(new { ActiveTab = "reservations" });
            }

            using (SqlConnection conn = new SqlConnection(_connectionString))
            {
                using var cmd = new SqlCommand(
                    @"UPDATE Reservations
                      SET ReservationDate = @RD,
                          ReservationTime = @RT,
                          NumberOfPlayers = @NP
                      WHERE ReservationID = @ID", conn);
                cmd.Parameters.AddWithValue("@RD", reservationDate);
                cmd.Parameters.AddWithValue("@RT", reservationTime);
                cmd.Parameters.AddWithValue("@NP", numberOfPlayers);
                cmd.Parameters.AddWithValue("@ID", reservationId);
                conn.Open();
                cmd.ExecuteNonQuery();
            }

            TempData["SuccessMessage"] = "Reservation updated successfully.";
            return RedirectToPage(new { ActiveTab = "reservations" });
        }

        // ── POST: Toggle member active / inactive ─────────────────────────────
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
            return RedirectToPage(new { ActiveTab = "members" });
        }
    }
}
