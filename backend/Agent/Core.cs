namespace HrApp.Api.Agent
{
   
    public enum ChatRole { System, User, Assistant, Tool }
    public record ToolCall(string Id, string Name, string ArgumentsJson);

    public record ChatMessage(
        ChatRole Role,
        string Content,
        string? ToolCallId = null,
        IReadOnlyList<ToolCall>? ToolCalls = null
        );
    public record LlmResponse(string? Text, IReadOnlyList<ToolCall> ToolCalls);

    public record ToolDefinition(string Name, string Description, string JsonSchema);
    public interface ILlmClient
    {
        Task<LlmResponse> CompleteAsync(
            IReadOnlyList<ChatMessage> messages,
            IReadOnlyList<ToolDefinition> tools,
            CancellationToken ct);
    }
}
