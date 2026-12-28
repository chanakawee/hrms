using HrApp.Api.Agent;
using HrApp.Api.Data;
using System;
using System.Collections.Generic;
using System.Text;
using static HrApp.Api.Auth.TokenService;

namespace HrApp.Tests
{
    public class ContextBuilderTests : IDisposable
    {
        private readonly string _root = Path.Combine(Path.GetTempPath(), "hrms-ctx-" + Guid.NewGuid().ToString("N"));
        private static readonly CurrentUser chanakEmp = new(1, "Chanaka", UserRole.Employee);
        public void Dispose()
        {
            if(Directory.Exists(_root)) Directory.Delete(_root, true);
        }

        private ContextBuilder Builder()
        {
            var prompts = Path.Combine(_root, "prompts");
            var memory = Path.Combine(_root, "memory");
            Directory.CreateDirectory(prompts);
            Directory.CreateDirectory(memory);
            File.WriteAllText(Path.Combine(prompts, "system.md"), "SYSTEM RULES");
            File.WriteAllText(Path.Combine(prompts, "AGENTS.md"), "PROJECT RULES");
            File.WriteAllText(Path.Combine(memory, "notes.md"), "A MEMORY NOTE");

            return new ContextBuilder(new PromptFiles(prompts), new SkillCatalog(Path.Combine(_root, "skills")), new MemoryFiles(memory));            
        }

        [Fact]
        public void The_system_message_holds_the_rules_the_memory_and_the_live_facts()
        {
            var messages = Builder().Build([], chanakEmp, "hello");

            Assert.Equal(ChatRole.System, messages[0].Role);
            Assert.Contains("SYSTEM RULES", messages[0].Content);
            Assert.Contains("PROJECT RULES", messages[0].Content);
            Assert.Contains("A MEMORY NOTE", messages[0].Content);
            Assert.EndsWith("Signed-in user: Chanaka (Employee)", messages[0].Content);
        }

        [Fact]
        public void The_question_comes_last()
        {
            var messages = Builder().Build([new ChatMessage(ChatRole.User, "ealier")], chanakEmp, "now");
            Assert.Equal(ChatRole.User, messages[^1].Role);
            Assert.Equal("now", messages[^1].Content);
        }

        [Fact]
        public void Triming_moves_forward_to_the_next_user_message()
        {
            // 61 messages: user at even positions, assistant at odd positions.
            var history = Enumerable.Range(0, 61)
                .Select(i => new ChatMessage(i % 2 == 0 ? ChatRole.User : ChatRole.Assistant, "m" + i)).ToList();
            var messages = Builder().Build(history, chanakEmp, "now");

            // The cut would land on message 21 (an assistant message), so it moves on to message 22.
            Assert.Equal("m22", messages[1].Content);
            Assert.Equal(ChatRole.User, messages[1].Role);
            Assert.Equal(1 + 39 + 1, messages.Count); // system + kept history + question
        }
    }

    
}
