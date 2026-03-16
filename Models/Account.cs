namespace ClubBAISTAutomation.Models
{
    public class Account
    {
        public int AccountID { get; set; }
        public string Username { get; set; }
        public string PasswordHash { get; set; } // For "System Security Feature" deliverable 
        public string Role { get; set; } // Admin, Member 
        public int? MemberNumber { get; set; } // Null for Staff accounts
    }
}
