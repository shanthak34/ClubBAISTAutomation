using ClubBAISTAutomation.Models;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.Data.SqlClient;

namespace ClubBAISTAutomation.Pages
{
    public class ApplyMembershipModel : PageModel
    {
        private readonly string _connectionString;

        public ApplyMembershipModel(IConfiguration configuration)
        {
            _connectionString = configuration.GetConnectionString("DefaultConnection");
        }

        [BindProperty]
        public MembershipApplication NewApp { get; set; } = new();

        // Sponsor names entered by the applicant (looked up on submit)
        [BindProperty]
        public string Sponsor1Name { get; set; } = "";

        [BindProperty]
        public string Sponsor2Name { get; set; } = "";

        // Resolved sponsor numbers (set after validation)
        public int? ResolvedSponsor1 { get; set; }
        public int? ResolvedSponsor2 { get; set; }

        public void OnGet() { }

        // ── AJAX: search shareholder by name ─────────────────────────────────
        // Called by the sponsor name inputs to show a live suggestion
        public IActionResult OnGetSearchSponsor(string name)
        {
            if (string.IsNullOrWhiteSpace(name) || name.Length < 2)
                return new JsonResult(new List<object>());

            var results = new List<object>();

            using (SqlConnection conn = new SqlConnection(_connectionString))
            {
                // BUSINESS RULE: Sponsor must be shareholder, active, 5+ years member
                string sql = @"
                    SELECT TOP 5
                        MemberNumber,
                        FirstName + ' ' + LastName AS FullName,
                        YearsAsMember
                    FROM Member
                    WHERE IsShareholder = 1
                      AND IsActive      = 1
                      AND YearsAsMember >= 5
                      AND FirstName + ' ' + LastName LIKE '%' + @Name + '%'
                    ORDER BY LastName, FirstName";

                using var cmd = new SqlCommand(sql, conn);
                cmd.Parameters.AddWithValue("@Name", name);
                conn.Open();

                using var reader = cmd.ExecuteReader();
                while (reader.Read())
                {
                    results.Add(new
                    {
                        memberNumber = reader.GetInt32(0),
                        fullName = reader.GetString(1),
                        years = reader.GetInt32(2)
                    });
                }
            }

            return new JsonResult(results);
        }

        // ── POST: Submit application ──────────────────────────────────────────
        public IActionResult OnPost()
        {
            // ── BUSINESS RULE: Age validation by membership type ──────────────
            var dob = NewApp.DateOfBirth;
            var today = DateTime.Today;
            int age = today.Year - dob.Year - (today.DayOfYear < dob.DayOfYear ? 1 : 0);

            string type = NewApp.MembershipTypeApplied ?? "";

            if (type.Contains("Pee Wee") && (age < 6 || age > 11))
            {
                ModelState.AddModelError("", "Pee Wee membership is for ages 6–11.");
                return Page();
            }
            if (type.Contains("Junior") && (age < 12 || age > 17))
            {
                ModelState.AddModelError("", "Junior membership is for ages 12–17.");
                return Page();
            }
            if (type.Contains("Intermediate") && (age < 18 || age > 24))
            {
                ModelState.AddModelError("", "Intermediate membership is for ages 18–24.");
                return Page();
            }

            // ── BUSINESS RULE: Validate both sponsors ─────────────────────────
            int? sponsor1Num = null;
            int? sponsor2Num = null;
            string sponsor1Error = "", sponsor2Error = "";

            using (SqlConnection conn = new SqlConnection(_connectionString))
            {
                conn.Open();

                sponsor1Num = ValidateSponsor(conn, Sponsor1Name, out sponsor1Error);
                sponsor2Num = ValidateSponsor(conn, Sponsor2Name, out sponsor2Error);

                if (sponsor1Num == null)
                {
                    ModelState.AddModelError("Sponsor1Name", sponsor1Error);
                }
                if (sponsor2Num == null)
                {
                    ModelState.AddModelError("Sponsor2Name", sponsor2Error);
                }
                if (sponsor1Num != null && sponsor2Num != null && sponsor1Num == sponsor2Num)
                {
                    ModelState.AddModelError("Sponsor2Name", "Sponsors must be two different members.");
                }

                if (!ModelState.IsValid) return Page();

                // ── BUSINESS RULE: Sponsor can only sponsor 2 applicants per year ──
                foreach (var (num, field) in new[] {
                    (sponsor1Num!.Value, "Sponsor1Name"),
                    (sponsor2Num!.Value, "Sponsor2Name") })
                {
                    using var countCmd = new SqlCommand(@"
                        SELECT COUNT(*) FROM MembershipApplications
                        WHERE (Sponsor1MemberNumber = @MN OR Sponsor2MemberNumber = @MN)
                          AND YEAR(ApplicationDate) = YEAR(GETDATE())", conn);
                    countCmd.Parameters.AddWithValue("@MN", num);
                    int count = (int)countCmd.ExecuteScalar();

                    if (count >= 2)
                    {
                        ModelState.AddModelError(field,
                            "This sponsor has already sponsored 2 applicants this year.");
                    }
                }

                if (!ModelState.IsValid) return Page();

                // ── All rules passed — insert application ─────────────────────
                string sql = @"
                    INSERT INTO MembershipApplications
                        (FirstName, LastName, Address, PostalCode, Phone, Email,
                         DateOfBirth, Occupation, CompanyName,
                         MembershipTypeApplied, BaseCost,
                         Sponsor1MemberNumber, Sponsor2MemberNumber,
                         ApplicationStatus)
                    VALUES
                        (@FN, @LN, @Addr, @PC, @Ph, @Email,
                         @DOB, @Occ, @Co,
                         @Type, @Cost,
                         @S1, @S2,
                         'Pending')";

                using var cmd = new SqlCommand(sql, conn);
                cmd.Parameters.AddWithValue("@FN", NewApp.FirstName);
                cmd.Parameters.AddWithValue("@LN", NewApp.LastName);
                cmd.Parameters.AddWithValue("@Addr", NewApp.Address);
                cmd.Parameters.AddWithValue("@PC", NewApp.PostalCode);
                cmd.Parameters.AddWithValue("@Ph", NewApp.Phone);
                cmd.Parameters.AddWithValue("@Email", NewApp.Email);
                cmd.Parameters.AddWithValue("@DOB", NewApp.DateOfBirth);
                cmd.Parameters.AddWithValue("@Occ", NewApp.Occupation);
                cmd.Parameters.AddWithValue("@Co", NewApp.CompanyName);
                cmd.Parameters.AddWithValue("@Type", NewApp.MembershipTypeApplied);
                cmd.Parameters.AddWithValue("@Cost", NewApp.BaseCost);
                cmd.Parameters.AddWithValue("@S1", sponsor1Num.Value);
                cmd.Parameters.AddWithValue("@S2", sponsor2Num.Value);
                cmd.ExecuteNonQuery();
            }

            TempData["SuccessMessage"] = "Your application has been submitted. " +
                "The membership committee reviews applications monthly — you will be contacted with a decision.";
            return RedirectToPage("/Index");
        }

        // ── Helper: validate a sponsor by full name ───────────────────────────
        private int? ValidateSponsor(SqlConnection conn, string name, out string error)
        {
            error = "";

            if (string.IsNullOrWhiteSpace(name))
            {
                error = "Sponsor name is required.";
                return null;
            }

            // Find matching active shareholder with 5+ years
            using var cmd = new SqlCommand(@"
                SELECT MemberNumber, YearsAsMember
                FROM   Member
                WHERE  FirstName + ' ' + LastName = @Name
                  AND  IsShareholder  = 1
                  AND  IsActive       = 1
                  AND  YearsAsMember >= 5", conn);

            cmd.Parameters.AddWithValue("@Name", name.Trim());
            using var reader = cmd.ExecuteReader();

            if (!reader.Read())
            {
                error = $"'{name}' was not found as an eligible shareholder sponsor. " +
                        "Sponsors must be active shareholders with 5+ years of membership.";
                return null;
            }

            return reader.GetInt32(0);
        }
    }
}
