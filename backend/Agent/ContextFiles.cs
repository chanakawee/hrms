namespace HrApp.Api.Agent
{
    public class PromptFiles(string folder)
    {
        public string SystemPrompt => File.ReadAllText(Path.Combine(folder, "system.md"));
        public string AgentsMd => File.ReadAllText(Path.Combine(folder, "AGENTS.md"));
    }

    public class SkillCatalog(string folder)
    {
        public string DescriptionsOnly() => !Directory.Exists(folder) ? "" :
            "Available skiils:\n" + string.Join("\n", Directory.GetFiles(folder, "*.md")
                .Select(f => $"- {Path.GetFileNameWithoutExtension(f)}: {File.ReadLines(f).First()}"));
    }

    public class MemoryFiles(string folder)
    {
        public string LoadAll() => !Directory.Exists(folder) ? "" :
            string.Join("\n\n", Directory.GetFiles(folder, "*.md").Select(File.ReadAllText));
    }


}
