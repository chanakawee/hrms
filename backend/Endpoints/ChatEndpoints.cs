using HrApp.Api.Agent;
using static HrApp.Api.Auth.TokenService;

namespace HrApp.Api.Endpoints
{
    public record ChatRequest(string? Message);
    public static class ChatEndpoints
    {
        public static void MapChat(this WebApplication app)
        {
            app.MapPost("/api/chat", async (ChatRequest req, ClaimsPrincipal principal, ChatService chat, CancellationToken ct) =>
            {
                if (string.IsNullOrWhiteSpace(req.Message) || req.Message.Length > 2000)
                    return Results.BadRequest(new { error = "Message must be 1 to 2000 characters." });

                var user = CurrentUser.From(principal);
                var answer = await chat.AskAsync(user, req.Message, ct);
                return Results.Ok(new { answer });
            });
        }
    }
}
