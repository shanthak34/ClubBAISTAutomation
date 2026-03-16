using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using ClubBAISTAutomation.Models;

using Microsoft.Data.SqlClient;

namespace ClubBAISTAutomation.Pages.Staff
{

    public class MemberListModel : PageModel
    {
        private readonly string _connectionString;

        public MemberListModel(IConfiguration configuration)
        {
            _connectionString = configuration.GetConnectionString("DefaultConnection");
        }

        public List<MembershipApplication> Applications { get; set; } = new List<MembershipApplication>();

        public void OnGet()
        {
            using (SqlConnection conn = new SqlConnection(_connectionString))
            {
                // Fetching all records to show the full list 
                string sql = "SELECT ApplicationID, FirstName, LastName, MembershipTypeApplied, ApplicationStatus, ApplicationDate FROM MembershipApplications ORDER BY ApplicationDate DESC";
                SqlCommand cmd = new SqlCommand(sql, conn);

                conn.Open();
                using (SqlDataReader reader = cmd.ExecuteReader())
                {
                    while (reader.Read())
                    {
                        Applications.Add(new MembershipApplication
                        {
                            ApplicationID = (int)reader["ApplicationID"],
                            FirstName = reader["FirstName"].ToString(),
                            LastName = reader["LastName"].ToString(),
                            MembershipTypeApplied = reader["MembershipTypeApplied"].ToString(),
                            ApplicationStatus = reader["ApplicationStatus"].ToString(),
                            ApplicationDate = (DateTime)reader["ApplicationDate"]
                        });
                    }
                }
            }
        }


        public IActionResult OnPostUpdateStatus(int appId, string newStatus)
        {
            using (SqlConnection conn = new SqlConnection(_connectionString))
            {
                conn.Open();
                SqlTransaction transaction = conn.BeginTransaction();

                try
                {
                    // 1. Always update the application status first
                    string sqlUpdate = "UPDATE MembershipApplications SET ApplicationStatus = @Status WHERE ApplicationID = @ID";
                    SqlCommand cmdUpdate = new SqlCommand(sqlUpdate, conn, transaction);
                    cmdUpdate.Parameters.AddWithValue("@Status", newStatus);
                    cmdUpdate.Parameters.AddWithValue("@ID", appId);
                    cmdUpdate.ExecuteNonQuery();

                    // 2. Only run the Account Creation logic if the status was changed to 'Accepted'
                    if (newStatus == "Accepted")
                    {
                        // Retrieve data for the new Member record
                        string getDetailsSql = "SELECT FirstName, LastName, Occupation, CompanyName, MembershipTypeApplied FROM MembershipApplications WHERE ApplicationID = @ID";
                        SqlCommand getCmd = new SqlCommand(getDetailsSql, conn, transaction);
                        getCmd.Parameters.AddWithValue("@ID", appId);

                        string firstName = "", lastName = "", memberType = "";
                        using (SqlDataReader reader = getCmd.ExecuteReader())
                        {
                            if (reader.Read())
                            {
                                firstName = reader["FirstName"].ToString();
                                lastName = reader["LastName"].ToString();
                                memberType = reader["MembershipTypeApplied"].ToString();
                            }
                        }

                        // Insert into Member table
                        string insertMemberSql = @"INSERT INTO Member (FirstName, LastName, LevelID, IsShareholder, YearsAsMember, IsActive) 
                                           OUTPUT INSERTED.MemberNumber
                                           VALUES (@FN, @LN, @LID, @IS, 0, 1)";
                        SqlCommand memberCmd = new SqlCommand(insertMemberSql, conn, transaction);
                        memberCmd.Parameters.AddWithValue("@FN", firstName);
                        memberCmd.Parameters.AddWithValue("@LN", lastName);
                        memberCmd.Parameters.AddWithValue("@LID", memberType == "Gold" ? 1 : 2);
                        memberCmd.Parameters.AddWithValue("@IS", memberType == "Gold" ? 1 : 0);

                        int newMemberNumber = (int)memberCmd.ExecuteScalar();

                        // Create the Login Account
                        string username = (firstName.Substring(0, 1) + lastName).ToLower();
                        string createAccountSql = @"INSERT INTO Accounts (Username, PasswordHash, Role, MemberNumber) 
                                            VALUES (@U, @P, 'Member', @MN)";
                        SqlCommand accountCmd = new SqlCommand(createAccountSql, conn, transaction);
                        accountCmd.Parameters.AddWithValue("@U", username);
                        accountCmd.Parameters.AddWithValue("@P", "Welcome2026!");
                        accountCmd.Parameters.AddWithValue("@MN", newMemberNumber);
                        accountCmd.ExecuteNonQuery();

                        TempData["SuccessMessage"] = $"Approved! User: {username}";
                    }

                    transaction.Commit();
                    return RedirectToPage();
                }
                catch (Exception ex)
                {
                    transaction.Rollback();
                    ModelState.AddModelError("", "Update failed: " + ex.Message);
                    return Page();
                }
            }
        }

    }
}

