using ClubBAISTAutomation.DAL;
using ClubBAISTAutomation.Models;

namespace ClubBAISTAutomation.BLL
{
    public class ClubController
    {
        private readonly BAISTSystem _dal;
        public ClubController(string connectionString) => _dal = new BAISTSystem(connectionString);

        // Logic for Staff/Member Login
        public int? VerifyUser(string user, string pass, string role) => _dal.Login(user, pass, role);

        // Logic for Review Page
        public List<MembershipApplication> ViewAllApplications() => _dal.GetApplications();

        public bool ProcessApplication(int id, string status) => _dal.UpdateApplicationStatus(id, status);

        // Logic for Booking with Validations
        public bool BookTeeTime(Reservation res)
        {
            // Rule 1: Max 4 players
            if (res.NumberOfPlayers < 1 || res.NumberOfPlayers > 4) return false;

            // Rule 4: Validate dates (cannot book in past)
            if (res.ReservationDate < DateTime.Today) return false;

            return _dal.AddReservation(res);
        }
    }
}