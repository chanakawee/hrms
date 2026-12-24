using HrApp.Api.Agent;
using HrApp.Api.Auth;
using HrApp.Api.Data;
using HrApp.Api.Endpoints;
using HrApp.Api.Llm;

var builder = WebApplication.CreateBuilder(args);
var s = builder.Services;

s.AddDbContext<HrDbContext>(o => o.UseSqlServer(builder.Configuration.GetConnectionString("Default")));
s.AddSingleton<IPasswordHasher<Employee>, PasswordHasher<Employee>>();

var jwt = builder.Configuration.GetSection("Jwt").Get<JwtOptions>() ?? new JwtOptions();
if (jwt.Key.Length < 32)
    throw new InvalidOperationException("Jwt:Key must be at least 32 characters. Set it with: dotnet user-secrets set \"Jwt:key\" \"<long random text>\"");

s.Configure<JwtOptions>(builder.Configuration.GetSection("Jwt"));
s.AddSingleton<TokenService>();

s.AddAuthentication(JwtBearerDefaults.AuthenticationScheme).AddJwtBearer(o =>
{
    o.MapInboundClaims = false; // keep the short claim names: sub, role, name
    o.TokenValidationParameters = new TokenValidationParameters
    {
        ValidateIssuer = true,
        ValidIssuer = jwt.Issuer,
        ValidateAudience = true,
        ValidAudience = jwt.Audience,
        ValidateIssuerSigningKey = true,
        IssuerSigningKey = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(jwt.Key)),
        ValidateLifetime = true,
        RoleClaimType = "role",
        NameClaimType = "name"
    };
});

// Everything needs a signed-in user unless an endpoint says AllowAnonymous.
s.AddAuthorization(o=>o.FallbackPolicy = new Microsoft.AspNetCore.Authorization.AuthorizationPolicyBuilder()
.RequireAuthenticatedUser()
.Build());

// The assistant: a demo model and one call per question
s.AddSingleton<ILlmClient, DemoLlmClient>();  // TODO swaps this line for a real model
s.AddSingleton<ChatService>();


var app = builder.Build();

// Create the database and the demo data on first run
using(var scop = app.Services.CreateScope())
{
    var db = scop.ServiceProvider.GetRequiredService<HrDbContext>();
    await db.Database.EnsureCreatedAsync();
    await Seeder.SeedAsync(db, scop.ServiceProvider.GetRequiredService<IPasswordHasher<Employee>>());
}

app.UseDefaultFiles();
app.UseStaticFiles();
app.UseAuthentication();
app.UseAuthorization();

app.MapAuth();
app.MapLeave();
app.MapChat();

app.MapFallback("/api/{**rest}", () => Results.NotFound(new { error = "Not found." })).AllowAnonymous();
app.MapFallbackToFile("index.html").AllowAnonymous();

app.MapGet("/", () => "Hello World!");

app.Run();
