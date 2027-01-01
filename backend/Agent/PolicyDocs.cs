using HrApp.Api.Auth;

namespace HrApp.Api.Agent
{
    public class PolicyDocs(string file)
    {
        // A line starting with "## " begins a section. The first line of the file is its description.
        private Dictionary<string, string> Sections()
        {
            var result = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            string? current = null;
            var body = new StringBuilder();

            foreach(var line in File.ReadLines(file))
            {
                if (line.StartsWith("## "))
                {
                    if (current is not null) result[current] = body.ToString().Trim();
                    current = line[3..].Trim();
                    body.Clear();
                }
                else if (current is not null) body.Append(line);
            }
            if (current is not null) result[current] = body.ToString().Trim();
            return result;
        }

        public IReadOnlyList<string> Names => Sections().Keys.ToList();
        public string? Read(string name) => Sections().GetValueOrDefault(name);
    }

    public class ListPolicySectionsTool(PolicyDocs docs) : ITool
    {
        public ToolDefinition Definition => new("list_policy_sections",
        "List the section names of the leave policy.", ToolArgs.EmptySchema);

        public Task<string> ExecuteAsync(string argsJson, TokenService.CurrentUser user, CancellationToken ct) =>
            Task.FromResult(string.Join("\n", docs.Names));
    }

    public class ReadPolicySectionTool(PolicyDocs docs) : ITool
    {
        private record Args(string Section);
        public ToolDefinition Definition => new("read_policy_section",
        "Read one section of the leave policy by its name.",
        """{"type":"object","properties":{"section":{"type":"string"}},"required":["section"]}""");

        public Task<string> ExecuteAsync(string argsJson, TokenService.CurrentUser user, CancellationToken ct) =>
            Task.FromResult(docs.Read(ToolArgs.Parse<Args>(argsJson).Section)
            ?? "No such section. Use list_policy_sections to see the names.");
    }
}
