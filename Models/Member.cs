namespace ClubBAISTAutomation.Models
{
    public class Member
    {
        public int MemberNumber { get; set; } // Starts at 1000
        public string FirstName { get; set; }
        public string LastName { get; set; }
        public int LevelID { get; set; } // Link to MembershipLevel rules
        public bool IsShareholder { get; set; } // Necessary for Standing Tee Times [cite: 22]
        public int YearsAsMember { get; set; } // To validate sponsorship eligibility [cite: 63]
        public bool IsActive { get; set; } // [cite: 12]
    }
}
