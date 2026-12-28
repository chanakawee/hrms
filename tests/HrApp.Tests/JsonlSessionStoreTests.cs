using HrApp.Api.Agent;
using System;
using System.Collections.Generic;
using System.Text;

namespace HrApp.Tests
{
    public class JsonlSessionStoreTests : IDisposable
    {
        private readonly string _folder = Path.Combine(Path.GetTempPath(), "hrms-sessions-" + Guid.NewGuid().ToString("N"));

        public void Dispose() { if (Directory.Exists(_folder)) Directory.Delete(_folder, true); }

        [Fact]
        public async Task Messages_round_trip_in_order_with_their_tool_calls()
        {
            var store = new JsonlSessionStore(_folder);
            await store.AppendAsync("1-a", new ChatMessage(ChatRole.User, "hi"));
            await store.AppendAsync("1-a", new ChatMessage(ChatRole.Assistant, "", ToolCalls: [new ToolCall("c1", "get_leave_balance", "{}")]));
            await store.AppendAsync("1-a", new ChatMessage(ChatRole.Tool, "ok", ToolCallId: "c1"));

            var loaded = await store.LoadAsync("1-a");

            Assert.Equal(new[] { ChatRole.User, ChatRole.Assistant, ChatRole.Tool }, loaded.Select(m => m.Role));
            Assert.Equal("get_leave_balance", loaded[1].ToolCalls![0].Name);
            Assert.Equal("c1", loaded[2].ToolCallId);
        }

        [Fact]
        public async Task An_unknown_session_is_empty() =>
            Assert.Empty(await new JsonlSessionStore(_folder).LoadAsync("1-nothing"));

        [Fact]
        public async Task Sessions_are_kept_apart()
        {
            var store = new JsonlSessionStore(_folder);
            await store.AppendAsync("1-a", new ChatMessage(ChatRole.User, "mine"));
            await store.AppendAsync("2-a", new ChatMessage(ChatRole.User, "someone else's"));

            Assert.Equal("mine", Assert.Single(await store.LoadAsync("1-a")).Content);
        }
    }
}
