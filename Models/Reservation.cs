namespace ClubBAISTAutomation.Models
{
    public class Reservation
    {
        public int ReservationID { get; set; }
        public int MemberNumber { get; set; }
        public DateTime ReservationDate { get; set; } // Cannot book in the past 
        public TimeSpan ReservationTime { get; set; } // 8-minute intervals [cite: 15]
        public int NumberOfPlayers { get; set; } // Min 1, Max 4 [cite: 14]
        public string EmployeeName { get; set; } // Tracking clerk/staff [cite: 19]
    }
}
