using HrApp.Api.Agent;
using HrApp.Api.Llm;
using static HrApp.Api.Auth.TokenService;

namespace HrApp.Api.Endpoints
{
    public record ChatRequest(string? Message);
    public static class ChatEndpoints
    {
        public static void MapChat(this WebApplication app)
        {
            app.MapPost("/api/chat", async (ChatRequest req, ClaimsPrincipal principal, ChatService chat, LlmInfo llm, CancellationToken ct) =>
            {
                if (string.IsNullOrWhiteSpace(req.Message) || req.Message.Length > 2000)
                    return Results.BadRequest(new { error = "Message must be 1 to 2000 characters." });

                var user = CurrentUser.From(principal);
                try
                {
                    var result = await chat.AskAsync(user, req.Message, ct);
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
        }
    }
}
