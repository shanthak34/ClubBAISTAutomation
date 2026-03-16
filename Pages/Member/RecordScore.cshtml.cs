
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.Data.SqlClient;
using ClubBAISTAutomation.Models;

namespace ClubBAISTAutomation.Pages.Member
{
    public class RecordScoreModel : PageModel
    {
        private readonly string _connectionString;
        public RecordScoreModel(IConfiguration config) => _connectionString = config.GetConnectionString("DefaultConnection");

        [BindProperty]
        public PlayerScore NewScore { get; set; }

        public void OnGet() { }

        public IActionResult OnPost()
        {
            int? memberNum = HttpContext.Session.GetInt32("UserMemberNum");
            if (memberNum == null) return RedirectToPage("/Member/MemberLogin");

            // 1. Logic: Sum the holes for Total Gross Score
            NewScore.TotalGrossScore = NewScore.H1 + NewScore.H2 + NewScore.H3 + NewScore.H4 + NewScore.H5 +
                                       NewScore.H6 + NewScore.H7 + NewScore.H8 + NewScore.H9 + NewScore.H10 +
                                       NewScore.H11 + NewScore.H12 + NewScore.H13 + NewScore.H14 + NewScore.H15 +
                                       NewScore.H16 + NewScore.H17 + NewScore.H18;

            // 2. Business Rule: Calculate Differential
            // Formula: (Score - Rating) * 113 / Slope
            NewScore.HandicapDifferential = (NewScore.TotalGrossScore - NewScore.CourseRating) * 113 / NewScore.SlopeRating;

            using (SqlConnection conn = new SqlConnection(_connectionString))
            {
                string sql = @"INSERT INTO Scores (MemberNumber, DatePlayed, GolfCourse, CourseRating, SlopeRating, 
                               H1, H2, H3, H4, H5, H6, H7, H8, H9, H10, H11, H12, H13, H14, H15, H16, H17, H18, 
                               TotalGrossScore, HandicapDifferential) 
                               VALUES (@MN, @DP, @GC, @CR, @SR, @H1, @H2, @H3, @H4, @H5, @H6, @H7, @H8, @H9, 
                               @H10, @H11, @H12, @H13, @H14, @H15, @H16, @H17, @H18, @TGS, @HD)";

                SqlCommand cmd = new SqlCommand(sql, conn);
                cmd.Parameters.AddWithValue("@MN", memberNum);
                cmd.Parameters.AddWithValue("@DP", NewScore.PlayDate);
                cmd.Parameters.AddWithValue("@GC", NewScore.CourseName);
                cmd.Parameters.AddWithValue("@CR", NewScore.CourseRating);
                cmd.Parameters.AddWithValue("@SR", NewScore.SlopeRating);

                // Tip: You can loop this in a real app, but for your project, adding them manually is fine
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
                cmd.Parameters.AddWithValue("@HD", NewScore.HandicapDifferential);

                conn.Open();
                cmd.ExecuteNonQuery();
            }

            return RedirectToPage("/Member/HandicapIndex");
        }
    }
}