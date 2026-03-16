using ClubBAISTAutomation.Models;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.Data.SqlClient;

public class ApplyMembershipModel : PageModel
{
    private readonly string _connectionString;

    public ApplyMembershipModel(IConfiguration configuration)
    {
        _connectionString = configuration.GetConnectionString("DefaultConnection");
    }

    [BindProperty]
    public MembershipApplication NewApp { get; set; }

    public void OnGet() { }

    public IActionResult OnPost()
    {
        if (!ModelState.IsValid) return Page();

        using (SqlConnection conn = new SqlConnection(_connectionString))
        {
            string sql = @"INSERT INTO MembershipApplications 
                (FirstName, LastName, Address, PostalCode, Phone, Email, DateOfBirth,Occupation,CompanyName, 
                 MembershipTypeApplied, BaseCost, Sponsor1MemberNumber, Sponsor2MemberNumber, ApplicationStatus)
                VALUES (@FN, @LN, @Addr, @PC, @Ph, @Email, @DOB,@occupation,@company, @Type, @Cost, @S1, @S2, 'Pending')";

            SqlCommand cmd = new SqlCommand(sql, conn);
            cmd.Parameters.AddWithValue("@FN", NewApp.FirstName);
            cmd.Parameters.AddWithValue("@LN", NewApp.LastName);
            cmd.Parameters.AddWithValue("@Addr", NewApp.Address);
            cmd.Parameters.AddWithValue("@PC", NewApp.PostalCode);
            cmd.Parameters.AddWithValue("@Ph", NewApp.Phone);
            cmd.Parameters.AddWithValue("@Email", NewApp.Email);
            cmd.Parameters.AddWithValue("@occupation", NewApp.Occupation);
            cmd.Parameters.AddWithValue("@company", NewApp.CompanyName);
            cmd.Parameters.AddWithValue("@DOB", NewApp.DateOfBirth);
            cmd.Parameters.AddWithValue("@Type", NewApp.MembershipTypeApplied);
            cmd.Parameters.AddWithValue("@Cost", NewApp.BaseCost);
            cmd.Parameters.AddWithValue("@S1", NewApp.Sponsor1MemberNumber);
            cmd.Parameters.AddWithValue("@S2", NewApp.Sponsor2MemberNumber);

            conn.Open();
            cmd.ExecuteNonQuery();
        }

        return RedirectToPage("Index"); // Redirect to home after success
    }
}