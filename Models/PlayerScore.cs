namespace ClubBAISTAutomation.Models
{
    public class PlayerScore
    {
        public int ScoreID { get; set; }
        public int MemberNumber { get; set; }
        public DateTime PlayDate { get; set; }
        public string CourseName { get; set; }
        public string TeeColor { get; set; } // Added: Important for identifying which Rating/Slope to use
        public decimal CourseRating { get; set; }
        public int SlopeRating { get; set; }

        // Hole-by-hole scores (Required for detailed score tracking)
        public int H1 { get; set; }
        public int H2 { get; set; }
        public int H3 { get; set; }
        public int H4 { get; set; }
        public int H5 { get; set; }
        public int H6 { get; set; }
        public int H7 { get; set; }
        public int H8 { get; set; }
        public int H9 { get; set; }
        public int H10 { get; set; }
        public int H11 { get; set; }
        public int H12 { get; set; }
        public int H13 { get; set; }
        public int H14 { get; set; }
        public int H15 { get; set; }
        public int H16 { get; set; }
        public int H17 { get; set; }
        public int H18 { get; set; }

        public int TotalGrossScore { get; set; }
        public decimal HandicapDifferential { get; set; } // Calculated field for Handicap Index
    }
}