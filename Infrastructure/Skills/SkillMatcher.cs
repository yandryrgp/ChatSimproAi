
using ChatSimproAI.Models;
using System.Text.RegularExpressions;

namespace ChatSimproAI.Services
{
    public class SkillMatcher
    {
        private static readonly HashSet<string> StopWords =
            new(StringComparer.OrdinalIgnoreCase)
            {
                "que", "como", "para", "por", "con", "una",
                "uno", "las", "los", "del", "de", "el", "la",
                "un", "en", "y", "o", "es", "me", "mi",
                "quiero", "puedes", "necesito", "sobre",
                "este", "esta", "eso", "hacer", "dame"
            };

        public List<Skill> FindRelevantSkills(
            string question,
            IEnumerable<Skill> skills,
            int maxResults = 5)
        {
            if (string.IsNullOrWhiteSpace(question))
                return new List<Skill>();

            var questionWords = GetWords(question);

            return skills
                .Where(s => s.IsEnabled)
                .Select(skill => new
                {
                    Skill = skill,
                    Score = CalculateScore(skill, question, questionWords)
                })
                .Where(x => x.Score > 0)
                .OrderByDescending(x => x.Score)
                .Take(maxResults)
                .Select(x => x.Skill)
                .ToList();
        }

        private static int CalculateScore(
            Skill skill,
            string question,
            HashSet<string> questionWords)
        {
            int score = 0;

            string name = skill.Name.Replace("-", " ").Replace("_", " ");
            string description = skill.Description ?? string.Empty;

            if (!string.IsNullOrWhiteSpace(name) &&
                question.Contains(name, StringComparison.OrdinalIgnoreCase))
            {
                score += 5;
            }

            var skillWords = GetWords(name + " " + description);

            score += questionWords.Intersect(
                skillWords,
                StringComparer.OrdinalIgnoreCase).Count() * 2;

            return score;
        }

        private static HashSet<string> GetWords(string text)
        {
            return Regex.Matches(text.ToLowerInvariant(), @"[\p{L}\p{N}]+")
                .Select(m => m.Value)
                .Where(w => w.Length > 2 && !StopWords.Contains(w))
                .ToHashSet(StringComparer.OrdinalIgnoreCase);
        }
    }
}
