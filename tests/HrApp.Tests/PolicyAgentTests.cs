using HrApp.Api.Agent;
using HrApp.Api.Data;
using Microsoft.Extensions.Logging.Abstractions;
using System;
using System.Collections.Generic;
using System.Text;
using static HrApp.Api.Auth.TokenService;

namespace HrApp.Tests
{
    public class PolicyAgentTests : IDisposable
    {
        private readonly string _folder = Path.Combine(Path.GetTempPath(), "hrms-policy-" + Guid.NewGuid().ToString("N"));
        private static readonly CurrentUser chanaka = new(1, "Chanaka", UserRole.Employee);
        public void Dispose()
        {
            if (Directory.Exists(_folder)) { Directory.Delete(_folder, true); }
        }

        private string WritePolicy()
        {
            Directory.CreateDirectory(_folder);
            var file = Path.Combine(_folder, "leave-policy.md");
            File.WriteAllText(file,
            "Leave rules: sample.\n\n## Annual leave\nEach employee gets 14 days a year.\n\n" +
            "## Sick leave\nEach employee gets 7 days a year. A medical certificate is needed for 2 or more days in a row.\n");
            return file;
        }

        [Fact]
        public void Sections_are_found_by_name_ignoring_case()
        {
            var docs = new PolicyDocs(WritePolicy());
            Assert.Contains("Sick leave", docs.Names);
            Assert.StartsWith("Each employee gets 7", docs.Read("Sick leave"));
            Assert.Null(docs.Read("Nope"));
        }

        [Fact]
        public async Task The_subagent_sees_only_its_own_prompt_and_the_question()
        {
            var llm = new RecordingLlm(new LlmResponse(null, [new ToolCall("c1", "read_policy_section", """{"section":"Sick leave"}""")]),
                new LlmResponse("A certificate is needed for 2 or more days in a row.", []));
            var tool = new LeavePolicyAgentTool(llm, new PolicyDocs(WritePolicy()),NullLoggerFactory.Instance);
            var answer = await tool.ExecuteAsync("""{"question":"Do I need a certificate?"}""", chanaka, default);
            Assert.Contains("certificate", answer);
            Assert.Equal(2, llm.Calls[0].Count);
            Assert.Equal(ChatRole.System, llm.Calls[0][0].Role);
            Assert.Equal(new[] { "list_policy_sections", "read_policy_section" },
                llm.ToolNames[0].OrderBy(n => n)); // only its own two tools, none of the HR tools
        }

        [Fact]
        public async Task The_subagent_has_a_small_budget()
        {
            var llm = new AlwaysAsksForToolLlm();
            var tool = new LeavePolicyAgentTool(llm, new PolicyDocs(WritePolicy()), NullLoggerFactory.Instance);
            var answer = await tool.ExecuteAsync("""{"question":"anything"}""", chanaka, default);
            Assert.Equal(4, llm.Calls);
            Assert.StartsWith("Sorry", answer);
        }
    }
}
