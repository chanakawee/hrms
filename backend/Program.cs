using HrApp.Api.Agent;
using HrApp.Api.Auth;
using HrApp.Api.Data;
using HrApp.Api.Endpoints;
using HrApp.Api.Llm;
using HrApp.Api.Services;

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
s.AddAuthorization(o => o.FallbackPolicy = new Microsoft.AspNetCore.Authorization.AuthorizationPolicyBuilder()
.RequireAuthenticatedUser()
.Build());

// The assistant: a demo model and one call per question
builder.AddLlm();   // Demo, Nvidia, Groq or Gemini, chosen in appsettings.json

s.AddScoped<LeaveService>();

// Tools: everything that touches the database is scoped (one instance per request)
s.AddScoped<ITool, GetLeaveBalanceTool>();
s.AddScoped<ITool, GetHolidaysTool>();
s.AddScoped<ITool, CalculateLeaveDaysTool>();
s.AddScoped<ITool, GetMyLeaveRequestsTool>();
s.AddScoped<ToolRegistry>();
s.AddScoped<AgentLoop>();

var root = builder.Environment.ContentRootPath;
var agentFiles = Path.Combine(root, "AgentFiles");
s.AddSingleton(new PromptFiles(Path.Combine(agentFiles, "prompts")));
s.AddSingleton(new SkillCatalog(Path.Combine(agentFiles, "skills")));
s.AddSingleton(new MemoryFiles(Path.Combine(agentFiles, "memory")));
s.AddSingleton<ISessionStore>(new JsonlSessionStore(Path.Combine(root, "sessions")));
s.AddSingleton<ContextBuilder>();


var app = builder.Build();

// Create the database and the demo data on first run
using (var scop = app.Services.CreateScope())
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

app.MapGet("/", () => "Hello World!");
app.MapFallback("/api/{**rest}", () => Results.NotFound(new { error = "Not found." })).AllowAnonymous();
app.MapFallbackToFile("index.html").AllowAnonymous();



app.Run();
