using System.Text.Json;

namespace HrApp.Api.Agent
{
    public interface ISessionStore
    {
        Task AppendAsync(string sessionId, ChatMessage message);
        Task<List<ChatMessage>> LoadAsync(string sessionId);
    }

    public class JsonlSessionStore(string folder) : ISessionStore
    {
        private readonly SemaphoreSlim _lock = new(1, 1);
        private string PathFor(string id) => Path.Combine(folder, id, "transcript.jsonl");
        public async Task AppendAsync(string sessionId, ChatMessage message)
        {
            await _lock.WaitAsync();
            try
            {
                Directory.CreateDirectory(Path.Combine(folder, sessionId));
                await File.AppendAllTextAsync(PathFor(sessionId), JsonSerializer.Serialize(message) + "\n");
            }
            finally
            {
                _lock.Release();
            }
        }

        public async Task<List<ChatMessage>> LoadAsync(string sessionId)
        {
            if (!File.Exists(PathFor(sessionId))) return [];
            var lines = await File.ReadAllLinesAsync(PathFor(sessionId));
            return lines.Where(l => l.Length > 0)
                .Select(l =>JsonSerializer.Deserialize<ChatMessage>(l)!)
                .ToList();
        }
    }
}
