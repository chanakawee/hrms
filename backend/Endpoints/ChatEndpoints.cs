using HrApp.Api.Agent;
using HrApp.Api.Llm;
using System.Text.RegularExpressions;
using static HrApp.Api.Auth.TokenService;

namespace HrApp.Api.Endpoints
{
    public record ChatRequest(string? SessionId, string? Message);
    public record ApprovalDecision(bool Approved);
    public static class ChatEndpoints
    {
        public static void MapChat(this WebApplication app)
        {
            app.MapPost("/api/chat", async (ChatRequest req, ClaimsPrincipal principal, 
                ISessionStore sessions, ContextBuilder context, AgentLoop loop, LlmInfo llm, CancellationToken ct) =>
            {
                var user = CurrentUser.From(principal);

                if (!Regex.IsMatch(req.SessionId ?? "", "^[a-zA-Z0-9-]{1,50}$"))
                    return Results.BadRequest(new { error = "Bad session id." });

                if (string.IsNullOrWhiteSpace(req.Message) || req.Message.Length > 2000)
                    return Results.BadRequest(new { error = "Message must be 1 to 2000 characters." });

                var sessionId = $"{user.Id}-{req.SessionId}"; // a session belong to one user
                var history = await sessions.LoadAsync(sessionId);
                var messages = context.Build(history, user, req.Message);
                await sessions.AppendAsync(sessionId, messages[^1]); // save the question, the loop will save the rest
                try
                {
                    var result = await loop.RunAsync(messages,user, sessionId, ct);
                    return Results.Ok(new
                    {
                        answer = result.Answer,
                        provider = llm.Provider,
                        tools = result.ToolsUsed.Distinct()
                    });
                }
                catch (HttpRequestException ex) // provider error: bad key, retired model, rate limit
                {
                    return Results.Json(new { error = "The AI provider failed. " + ex.Message }, statusCode: 502);
                }
                catch (TaskCanceledException) when (!ct.IsCancellationRequested) // 60 seconds timeout
                {
                    return Results.Json(new { error = "The AI provider took long to answer. " }, statusCode: 504);
                }
            });

            app.MapGet("/api/approvals/pending", (ClaimsPrincipal principal, ApiApprovalService approvals) =>
            Results.Ok(approvals.PendingFor(CurrentUser.From(principal).Id)));

            app.MapPost("/api/approvals/{id}", (string id, ApprovalDecision d, ClaimsPrincipal principle, ApiApprovalService approvals)=>
            approvals.Resolve(id, CurrentUser.From(principle).Id, d.Approved)? Results.Ok(): Results.NotFound());
        }
    }
}
