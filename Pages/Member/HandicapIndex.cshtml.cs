using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.Data.SqlClient;


namespace ClubBAISTAutomation.Pages.Member
{
    public class HandicapIndexModel : PageModel
    {
        private readonly string _connectionString;

        public HandicapIndexModel(IConfiguration configuration)
        {
            _connectionString = configuration.GetConnectionString("DefaultConnection");
        }

        public string MemberName { get; set; } = "";
        public decimal HandicapIndex { get; set; }
        public List<ScoreRow> Rounds { get; set; } = new();

        public class ScoreRow
        {
            public int ScoreID { get; set; }
            public DateTime DatePlayed { get; set; }
            public string CourseName { get; set; } = "";
            public string TeeColor { get; set; } = "";
            public decimal CourseRating { get; set; }
            public int SlopeRating { get; set; }
            public int TotalGrossScore { get; set; }
            public decimal HandicapDifferential { get; set; }
            public bool UsedInIndex { get; set; }  // true = one of best 8
        }

        public IActionResult OnGet()
        {
            int? memberNum = HttpContext.Session.GetInt32("UserMemberNum");
            if (memberNum == null) return RedirectToPage("/Member/MemberLogin");

            using (SqlConnection conn = new SqlConnection(_connectionString))
            {
                conn.Open();

                // Member name
                using (var cmd = new SqlCommand(
                    "SELECT FirstName + ' ' + LastName FROM Member WHERE MemberNumber = @MN", conn))
                {
                    cmd.Parameters.AddWithValue("@MN", memberNum);
                    MemberName = cmd.ExecuteScalar()?.ToString() ?? "";
                }

                // Last 20 rounds ordered newest first
                using (var cmd = new SqlCommand(
                    @"SELECT TOP 20
                        ScoreId, DatePlayed, GolfCourse, TeeColor,
                        CourseRating, SlopeRating, TotalGrossScore, HandicapDifferential
                      FROM   Scores
                      WHERE  MemberNumber = @MN
                      ORDER  BY DatePlayed DESC", conn))
                {
                    cmd.Parameters.AddWithValue("@MN", memberNum);
                    using var r = cmd.ExecuteReader();
                    while (r.Read())
                    {
                        Rounds.Add(new ScoreRow
                        {
                            ScoreID = r.GetInt32(0),
                            DatePlayed = r.GetDateTime(1),
                            CourseName = r.GetString(2),
                            TeeColor = r.GetString(3),
                            CourseRating = r.GetDecimal(4),
                            SlopeRating = r.GetInt32(5),
                            TotalGrossScore = r.GetInt32(6),
                            HandicapDifferential = r.GetDecimal(7),
                        });
                    }
                }

                // Mark best 8 differentials (used in WHS handicap calculation)
                if (Rounds.Count > 0)
                {
                    var best8Ids = Rounds
                        .OrderBy(r => r.HandicapDifferential)
                        .Take(8)
                        .Select(r => r.ScoreID)
                        .ToHashSet();

                    foreach (var r in Rounds)
                        r.UsedInIndex = best8Ids.Contains(r.ScoreID);

                    // Handicap index = average of best 8 differentials
                    HandicapIndex = Math.Round(
                        Rounds.Where(r => r.UsedInIndex)
                              .Average(r => r.HandicapDifferential), 1);
                }
            }

            return Page();
        }
    }
}