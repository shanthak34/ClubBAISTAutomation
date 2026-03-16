namespace ClubBAISTAutomation.Models
{
    public class MembershipApplication
    {
        public int ApplicationID { get; set; }
        public string LastName { get; set; } // [cite: 70]
        public string FirstName { get; set; } // [cite: 71]
        public string Address { get; set; } // [cite: 72]
        public string PostalCode { get; set; } // [cite: 73]
        public string Phone { get; set; } // [cite: 74]
        public string Email { get; set; } // [cite: 76]
        public DateTime DateOfBirth { get; set; } // [cite: 77]
        public string Occupation { get; set; } // [cite: 79]
        public string CompanyName { get; set; } // [cite: 79]
        public string MembershipTypeApplied { get; set; } // User selection [cite: 84]
        public decimal BaseCost { get; set; }

        // Foreign Keys to the Members table for sponsorship [cite: 62]
        public int Sponsor1MemberNumber { get; set; }
        public int Sponsor2MemberNumber { get; set; }

        public string ApplicationStatus { get; set; } // Pending, Accepted, Denied [cite: 66]
        public DateTime ApplicationDate { get; set; }
    }
}
