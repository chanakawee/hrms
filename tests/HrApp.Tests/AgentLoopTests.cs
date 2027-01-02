using HrApp.Api.Agent;
using HrApp.Api.Data;
using HrApp.Api.Services;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;
using System;
using System.Collections.Generic;
using System.Text;
using System.Text.Json;
using static HrApp.Api.Auth.TokenService;

namespace HrApp.Tests
{
    public class AgentLoopTests
    {
        private static readonly CurrentUser Chanaka = new(1, "Chanaka", UserRole.Employee);

        private static AgentLoop Loop(ILlmClient llm, IApprovalService approval, params ITool[] tools) =>
    new(llm, new ToolRegistry(tools), new HrPermissionPolicy(), approval, new InMemorySessionStore(), NullLogger<AgentLoop>.Instance);

        private static AgentLoop Loop(ILlmClient llm, params ITool[] tools) =>
            Loop(llm, new AlwaysAnswerApproval(), tools);

        private static LlmResponse Ask(string tool) => new(null, [new ToolCall("c1", tool, "{}")]);

        [Fact]
        public async Task Run_a_tool_then_returns_the_final_text()
        {
            var tool = new FixedTool("get_leave_balance", "Annual 14");
            var llm = new FakeLlmClient(Ask("get_leave_balance"), new LlmResponse("You have 14 days.", []));
            var result = await Loop(llm, tool).RunAsync([new ChatMessage(ChatRole.User, "balance?")], Chanaka, "s1", default);

            Assert.Equal("You have 14 days.", result.Answer);
            Assert.Equal("get_leave_balance", Assert.Single(result.ToolsUsed));
            Assert.Equal(1, tool.Calls);
        }

        [Fact]
        public async Task The_tool_result_follows_the_assistants_request()
        {
            var llm = new FakeLlmClient(Ask("t"), new LlmResponse("Done.", []));
            var messages = new List<ChatMessage> { new(ChatRole.User, "hi") };
            await Loop(llm, new FixedTool("t", "ok")).RunAsync(messages, Chanaka, "s1", default);

            Assert.Equal(
                new[] { ChatRole.User, ChatRole.Assistant, ChatRole.Tool, ChatRole.Assistant }, messages.Select(m => m.Role));
        }

        [Fact]
        public async Task Stop_after_the_maximum_number_of_rounds()
        {
            var llm = new AlwaysAsksForToolLlm();
            var result = await Loop(llm, new FixedTool("t", "ok")).RunAsync([new ChatMessage(ChatRole.User,"hi")],Chanaka, "s1", default);
            Assert.StartsWith("Sorry", result.Answer);
            Assert.Equal(10,llm.Calls);
        }

        [Fact]
        public async Task An_unknown_tool_becomes_text()
        {
            var llm = new FakeLlmClient(Ask("nope"), new LlmResponse("Sorry.", []));
            var messages = new List<ChatMessage> { new(ChatRole.User, "s1", "hi") };
            await Loop(llm).RunAsync(messages, Chanaka, "s1", default);
            Assert.Equal("Unknown tool: nope", messages.First(m=>m.Role == ChatRole.Tool).Content);
        }

        [Fact]
        public async Task A_crashing_tool_becomes_text()
        {
            var llm = new FakeLlmClient(Ask("boom"), new LlmResponse("It failed.", []));
            var messages = new List<ChatMessage> { new(ChatRole.User, "hi") };
            await Loop(llm, new FixedTool("boom", "", throws: true)).RunAsync(messages, Chanaka, "s1", default);
            Assert.StartsWith("Tool failed", messages.First(m => m.Role == ChatRole.Tool).Content);

        }

        //[Fact]
        //public async Task Every_message_is_saved_as_it_happens()
        //{
        //    var store = new InMemorySessionStore();
        //    var llm = new FakeLlmClient(Ask("t"), new LlmResponse("Done.", []));
        //    var loop = new AgentLoop(llm, new ToolRegistry([new FixedTool("t", "ok")]), store, NullLogger<AgentLoop>.Instance);

        //    await loop.RunAsync([new ChatMessage(ChatRole.User, "hi")], Chanaka, "s1", default);

        //    // The endpoint saves the question. The loop saves its own three: tool request, tool result, final answer.
        //    var saved = await store.LoadAsync("s1");
        //    Assert.Equal(new[] { ChatRole.Assistant, ChatRole.Tool, ChatRole.Assistant }, saved.Select(m => m.Role));
        //}

        [Fact]
        public async Task An_employee_cannot_run_a_manager_tool()
        {
            var tool = new FixedTool("approve_leave_request", "Approved.");
            var llm = new FakeLlmClient(Ask("approve_leave_request"), new LlmResponse("Only a manager can do that.", []));
            var messages = new List<ChatMessage> { new(ChatRole.User, "approve request 2") };

            await Loop(llm, tool).RunAsync(messages, Chanaka, "s1", default);

            Assert.Equal(0, tool.Calls);                                       // the tool never ran
            Assert.Equal("Not allowed: this user cannot use this action.", messages.First(m => m.Role == ChatRole.Tool).Content);
        }

        [Fact]
        public async Task A_declined_approval_does_not_run_the_tool()
        {
            var tool = new FixedTool("submit_leave_request", "Submitted.");
            var llm = new FakeLlmClient(Ask("submit_leave_request"), new LlmResponse("Okay, cancelled.", []));
            var messages = new List<ChatMessage> { new(ChatRole.User, "submit it") };

            await Loop(llm, new AlwaysAnswerApproval(false), tool).RunAsync(messages, Chanaka, "s1", default);

            Assert.Equal(0, tool.Calls);
            Assert.Equal("The user declined this action.", messages.First(m => m.Role == ChatRole.Tool).Content);
        }

        [Fact]
        public async Task An_approved_request_runs_the_tool()
        {
            var tool = new FixedTool("submit_leave_request", "Submitted.");
            var llm = new FakeLlmClient(Ask("submit_leave_request"), new LlmResponse("Done.", []));

            await Loop(llm, new AlwaysAnswerApproval(true), tool).RunAsync([new ChatMessage(ChatRole.User, "submit it")], Chanaka, "s1", default);

            Assert.Equal(1, tool.Calls);
        }

        [Fact]
        public async Task An_allowed_tool_never_asks()
        {
            var tool = new FixedTool("get_leave_balance", "Annual 14");
            var llm = new FakeLlmClient(Ask("get_leave_balance"), new LlmResponse("You have 14.", []));

            // This approval service would say no. An Allow tool must not consult it.
            await Loop(llm, new AlwaysAnswerApproval(false), tool).RunAsync([new ChatMessage(ChatRole.User, "balance")], Chanaka, "s1", default);

            Assert.Equal(1, tool.Calls);
        }
    }

    
}
