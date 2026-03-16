namespace ClubBAISTAutomation.Models
{
    public class MembershipLevel
    {
        public int LevelID { get; set; }
        public string LevelName { get; set; } // e.g., Gold, Silver, Bronze
        public string MembershipType { get; set; } // e.g., Shareholder, Associate 
        public decimal AnnualFee { get; set; }
        public decimal FoodAndBevMinimum { get; set; } // Default $500.00 
    }
}
