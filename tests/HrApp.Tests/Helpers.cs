using HrApp.Api.Agent;
using HrApp.Api.Data;
using HrApp.Api.Services;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using static HrApp.Api.Auth.TokenService;


namespace HrApp.Tests
{
    public class FakeLlmClient(params LlmResponse[] script) : ILlmClient
    {
        private readonly Queue<LlmResponse> _script = new(script);
        public Task<LlmResponse> CompleteAsync(IReadOnlyList<ChatMessage> messages,
            IReadOnlyList<ToolDefinition> tools,
            CancellationToken ct) =>
            Task.FromResult(_script.Dequeue());
    }

    // A model that asks for a tool every single time, to prove the loop stops.
    public class AlwaysAsksForToolLlm : ILlmClient
    {
        public int Calls { get; private set; }
        public Task<LlmResponse> CompleteAsync(IReadOnlyList<ChatMessage> messages,
            IReadOnlyList<ToolDefinition> tools, CancellationToken ct)
        {
            Calls++;
            return Task.FromResult(new LlmResponse(null, [new ToolCall("c" + Calls, "t", "{}")]));
        }
    }

    public class FixedTool(string name, string result, bool throws = false) : ITool
    {
        public int Calls { get; private set; }
        public ToolDefinition Definition => new(name, "Test Tool", ToolArgs.EmptySchema);

        public Task<string> ExecuteAsync(string argsJson, CurrentUser user, CancellationToken ct)
        {
            Calls++;
            if (throws) throw new InvalidOperationException("boom");
            return Task.FromResult(result);
        }

    }

    public static class TestDb
    {
        public static async Task<HrDbContext> CreateAsync()
        {
            var options = new DbContextOptionsBuilder<HrDbContext>().UseInMemoryDatabase(Guid.NewGuid().ToString()).Options;
            var db = new HrDbContext(options);
            await Seeder.SeedAsync(db, new PasswordHasher<Employee>());
            return db;

        }
        public static async Task<CurrentUser> UserAsync(HrDbContext db, string email)
        {
            var e = await db.Employees.FirstAsync(x => x.Email == email);
            return new CurrentUser(e.Id, e.FullName, e.Role);
        }

        public static DateOnly FutureMonday()
        {
            var d = Clock.Today.AddDays(21);
            return d.AddDays((8 - (int)d.DayOfWeek) % 7);
        }
    }

    public class InMemorySessionStore : ISessionStore
    {
        private readonly Dictionary<string, List<ChatMessage>> _data = new();

        public Task AppendAsync(string sessionId, ChatMessage message)
        {
            if (!_data.TryGetValue(sessionId, out var list))
                _data[sessionId] = list = new();
            list.Add(message);
            return Task.CompletedTask;
        }

        public Task<List<ChatMessage>> LoadAsync(string sessionId) =>
            Task.FromResult(_data.TryGetValue(sessionId, out var list) ? list.ToList() : new List<ChatMessage>());
    }
    public class AlwaysAnswerApproval(bool answer = true) : IApprovalService
    {
        public Task<bool> AskAsync(string toolName, string argsJson, CurrentUser user, CancellationToken ct) =>
            Task.FromResult(answer);
    }

    public class RecordingLlm(params LlmResponse[] script) : ILlmClient
    {
        private readonly Queue<LlmResponse> _script = new(script);
        public List<IReadOnlyList<ChatMessage>> Calls { get; } = [];
        public List<string[]> ToolNames { get; } = [];
        public Task<LlmResponse> CompleteAsync(
            IReadOnlyList<ChatMessage> messages, IReadOnlyList<ToolDefinition> tools, CancellationToken ct)
        {
            Calls.Add(messages.ToList());
            ToolNames.Add(tools.Select(t => t.Name).ToArray());
            return Task.FromResult(_script.Dequeue());
        }
    }
}
