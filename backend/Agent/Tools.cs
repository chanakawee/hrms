using HrApp.Api.Data;
using HrApp.Api.Services;
using System.Text.Json;
using static HrApp.Api.Auth.TokenService;

namespace HrApp.Api.Agent
{
    public interface ITool
    {
        ToolDefinition Definition { get; }
        Task<string> ExecuteAsync(string argsJson, CurrentUser user, CancellationToken ct);
    }

    public static class ToolArgs
    {
        private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);

        public const string EmptySchema = """{"type":"object","properties":{}}""";
        public const string DateRangeSchema = """{"type":"object","properties":{"from":{"type":"string","format":"date"},"to":{"type":"string","format":"date"}},"required":["from","to"]}""";
        public const string RequestIdSchema = """{"type":"object","properties":{"requestId":{"type":"integer"}},"required":["requestId"]}""";
        public static T Parse<T>(string json) =>
            JsonSerializer.Deserialize<T>(json, Json) ?? throw new ArgumentException("Invalid tool arguments");
    }

    public class ToolRegistry(IEnumerable<ITool> tools)
    {
        private readonly Dictionary<string, ITool> __byName = tools.ToDictionary(t => t.Definition.Name);
        public IReadOnlyList<ToolDefinition> Definitions => __byName.Values.Select(t => t.Definition).ToList();
        public ITool? Find(string name) => __byName.GetValueOrDefault(name);
    }

    public class GetLeaveBalanceTool(HrDbContext db) : ITool
    {
        public ToolDefinition Definition => new("get_leave_balance",
            "Get the signed-in employee's remaining leave days for each leave type.", ToolArgs.EmptySchema);

        public async Task<string> ExecuteAsync(string argsJson, CurrentUser user, CancellationToken ct)
        {
            var rows = await db.LeaveBalances.Where(b => b.EmployeeId == user.Id)
                .Select(b => new { b.LeaveType, b.RemainingDays }).ToListAsync(ct);
            return JsonSerializer.Serialize(rows);
        }
    }

    public class GetHolidaysTool(HrDbContext db) : ITool
    {
        private record Args(DateOnly from, DateOnly to);
        public ToolDefinition Definition => new("get_holidays",
            "List public holidays between to days(yyyy-MM-dd). Weekends are not listed.", ToolArgs.DateRangeSchema);

        public async Task<string> ExecuteAsync(string argsJson, CurrentUser user, CancellationToken ct)
        {
            var a = ToolArgs.Parse<Args>(argsJson);
            var rows = (await db.Holidays.Where(h => h.Date >= a.from && h.Date <= a.to).OrderBy(h => h.Date).ToListAsync(ct)).
                Select(h => $"{h.Date:yyyy-MM-dd} {h.Name}").ToList();
            return rows.Count == 0 ? "No public holidays in that range" : string.Join("\n", rows);
        }
    }

    public class CalculateLeaveDaysTool(LeaveService leaveService, HrDbContext db) : ITool
    {
        private record Args(DateOnly From, DateOnly To);
        public ToolDefinition Definition => new("calculate_leave_days",
            "Count the leave days between two dates (yyyy-MM-dd). Weekends and public holidays are not counted. Always" +
            " use this instead of counting days yourself.", ToolArgs.DateRangeSchema);

        public async Task<string> ExecuteAsync(string argsJson, CurrentUser user, CancellationToken ct)
        {
            var a = ToolArgs.Parse<Args>(argsJson);
            var days = await leaveService.CountWorkingDaysAsync(a.From, a.To, ct);
            var holidays = (await db.Holidays.Where(h => h.Date >= a.From && h.Date <= a.To).ToListAsync(ct))
                .Select(h => $"{h.Date:yyyy-MM-dd} {h.Name}").ToList();

            return $"{days} working days from {a.From:yyyy-MM-dd} to {a.To:yyyy-MM-dd}. " +
               "Weekends and public holidays are not counted. " +
               (holidays.Count == 0 ? "No public holidays in range." : "Holidays in range: " + string.Join(", ", holidays) + ".");

        }
    }

    public class GetMyLeaveRequestsTool(LeaveService leave) : ITool
    {
        public ToolDefinition Definition => new("get_my_leave_requests",
            "List the signed-in employee's own leave requests with their status", ToolArgs.EmptySchema);

        public async Task<string> ExecuteAsync(string argsJson, CurrentUser user, CancellationToken ct)
        {
            var rows = (await leave.Query(user, "mine").OrderByDescending(r => r.From).Take(20).ToListAsync(ct))
                .Select(r => new
                {
                    r.Id,
                    r.LeaveType,
                    From = r.From.ToString("yyyy-MM-dd"),
                    To = r.To.ToString("yyyy-MM-dd"),
                    r.Days,
                    Status = r.Status.ToString()
                }).ToList();
            return rows.Count == 0 ? "No leave requests." : JsonSerializer.Serialize(rows);
        }
    }

    public class SubmitLeaveRequestTool(LeaveService leave) : ITool
    {
        private record Args(string LeaveType, DateOnly From, DateOnly To, string? Reason);
        public ToolDefinition Definition => new("submit_leave_request",
        "Submit a leave request for the signed-in employee. Dates are yyyy-MM-dd. " +
        "Call calculate_leave_days first and confirm the days with the user.",
        """
        {"type":"object","properties":{
          "leaveType":{"type":"string","enum":["Annual","Sick","Casual"]},
          "from":{"type":"string","format":"date"},
          "to":{"type":"string","format":"date"},
          "reason":{"type":"string"}},
         "required":["leaveType","from","to"]}
        """);

        public async Task<string> ExecuteAsync(string argsJson, CurrentUser user, CancellationToken ct)
        {
            var a = ToolArgs.Parse<Args>(argsJson);
            var (ok, message, req) = await leave.SubmitAsync(user, a.LeaveType, a.From, a.To, a.Reason, ct);
            return ok ? $"Submitted. Request id {req!.Id}, {req.Days} working days, status Pending." : $"Rejected: {message}";
        }       

    }
    public class CancelLeaveRequestTool(LeaveService leave) : ITool
    {
        private record Args(int RequestId);
        public ToolDefinition Definition => new("cancel_leave_request",
    "Cancel one of the signed-in employee's own pending leave requests by id.", ToolArgs.RequestIdSchema);

        public async Task<string> ExecuteAsync(string argsJson, CurrentUser user, CancellationToken ct)
        {
            var a = ToolArgs.Parse<Args>(argsJson);
            var (_, message) = await leave.CancelAsync(user, a.RequestId, ct);
            return message;
        }
    }

    public class ListTeamPendingRequestsTool(LeaveService leave) : ITool
    {
        public ToolDefinition Definition => new("list_team_pending_requests",
    "List pending leave requests the signed-in manager can decide (their team; HR sees everyone).", ToolArgs.EmptySchema);

        public async Task<string> ExecuteAsync(string argsJson, CurrentUser user, CancellationToken ct)
        {
            var q = leave.Query(user, user.IsHr ? "all": "team")
                .Where(r => r.Status == RequestStatus.Pending && r.EmployeeId != user.Id);
            var rows = (await q.OrderBy(r => r.From).Take(20).ToListAsync(ct)).Select(r => new
            {
                r.Id,
                Employee = r.Employee?.FullName,
                r.LeaveType,
                From = r.From.ToString("yyyy-MM-dd"),
                To = r.To.ToString("yyyy-MM-dd"),
                r.Days,
                r.Reason
            }).ToList();
            return rows.Count == 0 ? "No pending requests." : JsonSerializer.Serialize(rows);
        }
    }

    public class ApproveLeaveRequestTool(LeaveService leave) : ITool
    {
        private record Args(int RequestId, bool Approve);
        public ToolDefinition Definition => new("approve_leave_request",
    "Approve or reject a pending leave request the signed-in manager is allowed to decide.",
    """{"type":"object","properties":{"requestId":{"type":"integer"},"approve":{"type":"boolean"}},"required":["requestId","approve"]}""");

        public async Task<string> ExecuteAsync(string argsJson, CurrentUser user, CancellationToken ct)
        {
            var a = ToolArgs.Parse<Args>(argsJson);
            var (_, message) = await leave.DecideAsync(user, a.RequestId, a.Approve, null, ct);
            return message;
        }
    }

    public class LeavePolicyAgentTool(ILlmClient llm, PolicyDocs docs, ILoggerFactory logs) : ITool
    {
        private record Args(string Question);

        public ToolDefinition Definition => new("check_leave_policy",
            "Ask the HR policy expert about leave rules such as carry-over, sick-leave certificates or notice periods. " +
            "It does not read or change any employee data.",
            """{"type":"object","properties":{"question":{"type":"string"}},"required":["question"]}""");

        public async Task<string> ExecuteAsync(string argsJson, CurrentUser user, CancellationToken ct)
        {
            var question = ToolArgs.Parse<Args>(argsJson).Question;

            // A second, separate loop: its own tools, its own context, and a smaller budget than the main agent.
            var loop = new AgentLoop(llm,
                new ToolRegistry([new ListPolicySectionsTool(docs), new ReadPolicySectionTool(docs)]),
                new AllowAllPolicy(), new NoApproval(), new NullSessionStore(),
                logs.CreateLogger<AgentLoop>())
            { MaxSteps = 4 };

            var messages = new List<ChatMessage>
        {
            new(ChatRole.System,
                "You are an HR policy expert. Use list_policy_sections and read_policy_section to find the answer. " +
                "Answer only from the policy. If the policy does not cover the question, say so. " +
                "Keep the answer under three sentences."),
            new(ChatRole.User, question)
        };

            var result = await loop.RunAsync(messages, user, "policy-agent", ct);
            return result.Answer;
        }
    }
}
