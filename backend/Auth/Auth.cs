using HrApp.Api.Data;

namespace HrApp.Api.Auth
{
    public class JwtOptions
    {
        public string Key { get; set; } = "";
        public string Issuer { get; set; } = "HrmsApi";
        public string Audience { get; set; } = "HrmsApi";
        public int ExpiryMinutes { get; set; } = 60;
    }

    public class TokenService(IOptions<JwtOptions> options)
    {
        public (string Token, DateTime ExpiresAt) Create(Employee e, string departmentName)
        {
            var o = options.Value;
            var expires = DateTime.UtcNow.AddMinutes(o.ExpiryMinutes);

            var claims = new List<Claim>
            {
                new("sub", e.Id.ToString()),
                new("email", e.Email),
                new("name", e.FullName),
                new("role",e.Role.ToString()),
                new("dept", departmentName)
            };

            var key = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(o.Key));
            var token = new JwtSecurityToken(o.Issuer, o.Audience, claims, expires: expires,
                signingCredentials: new SigningCredentials(key, SecurityAlgorithms.HmacSha256));

            return (new JwtSecurityTokenHandler().WriteToken(token), expires);

        }

        public record CurrentUser(int Id, string Name, UserRole Role)
        {
            public bool IsHr => Role == UserRole.Hr;
            public bool IsManagerOrHr => Role is UserRole.Manager or UserRole.Hr;

            public static CurrentUser From(ClaimsPrincipal p) => new(
                int.Parse(p.FindFirstValue("sub")!),
                p.FindFirstValue("name") ?? "",
                Enum.Parse<UserRole>(p.FindFirstValue("role")!)
                );
        }

        public record UserDto(int Id, string FullName, string Email, string Role, string Department, string JobTitle)
        {
            public static UserDto Of(Employee e) =>
                new(e.Id, e.FullName, e.Email, e.Role.ToString(), e.Department?.Name ?? "", e.JobTitle);
        }

        public record LoginRequest(string? Email, string? Password);
        public record LoginResponse(string Token, DateTime ExpireAt, UserDto User);


        public static class AuthEndPoints
        {
            public static void MapAuth(this WebApplication app)
            {
                var group = app.MapGroup("/api/auth");
                group.MapPost("/login", async (LoginRequest req, HrDbContext db, TokenService tokens,
                    IPasswordHasher<Employee> hasher) =>
                {
                    var email = (req.Email ?? "").Trim().ToLowerInvariant();
                    var user = await db.Employees.Include(e => e.Department).FirstOrDefaultAsync(e => e.Email == email);

                    if (user is null || !user.IsActive ||
                    hasher.VerifyHashedPassword(user, user.PasswordHash, req.Password ?? "") == PasswordVerificationResult.Failed)
                        return Results.Json(new { error = "Invalid email or password." }, statusCode: 401);

                    var (token, expires) = tokens.Create(user, user.Department?.Name ?? "");
                    return Results.Ok(new LoginResponse(token, expires, UserDto.Of(user)));
                }).AllowAnonymous();

                group.MapGet("/me", async (ClaimsPrincipal principle, HrDbContext db) =>
                {
                    var id = CurrentUser.From(principle).Id;
                    var e = await db.Employees.Include(x => x.Department).FirstOrDefaultAsync(x => x.Id == id);
                    return e is null ? Results.Unauthorized() : Results.Ok(UserDto.Of(e));
                });
            }
        }
    }
}
