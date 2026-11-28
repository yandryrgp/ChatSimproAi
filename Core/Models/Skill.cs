
namespace ChatSimproAI.Models
{
    public class Skill
    {
        public string Name { get; set; } = string.Empty;

        public string Description { get; set; } = string.Empty;

        public string DirectoryPath { get; set; } = string.Empty;

        public string SkillFilePath { get; set; } = string.Empty;

        public string Instructions { get; set; } = string.Empty;

        public bool IsEnabled { get; set; } = true;
    }
}
