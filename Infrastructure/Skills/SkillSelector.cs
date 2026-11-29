using ChatSimproAI.Models;
using System.Globalization;
using System.IO;
using System.Text;
using System.Text.RegularExpressions;

namespace ChatSimproAI.Services;

/// <summary>
/// Selector híbrido de Skills: combina activadores declarados en SKILL.md,
/// coincidencia de intención y relevancia léxica sin realizar llamadas adicionales al LLM.
/// </summary>
public sealed class SkillSelector
{
    private static readonly HashSet<string> StopWords = new(StringComparer.OrdinalIgnoreCase)
    {
        "que", "como", "para", "por", "con", "una", "uno", "las", "los", "del",
        "de", "el", "la", "un", "en", "y", "o", "es", "me", "mi", "quiero",
        "puedes", "necesito", "sobre", "este", "esta", "eso", "hacer", "dame",
        "porfavor", "favor", "hay", "son", "sea", "ser", "esta"
    };

    public List<Skill> Select(
        string request,
        IEnumerable<Skill> availableSkills,
        int maxSkills = 3)
    {
        if (string.IsNullOrWhiteSpace(request) || maxSkills <= 0)
            return new List<Skill>();

        string normalizedRequest = Normalize(request);
        HashSet<string> requestWords = GetWords(normalizedRequest);

        return availableSkills
            .Where(skill => skill.IsEnabled)
            .Select(skill => new
            {
                Skill = skill,
                Score = CalculateScore(skill, normalizedRequest, requestWords)
            })
            .Where(item => item.Score >= 4)
            .OrderByDescending(item => item.Score)
            .ThenBy(item => item.Skill.Name, StringComparer.OrdinalIgnoreCase)
            .Take(maxSkills)
            .Select(item => item.Skill)
            .ToList();
    }

    private static int CalculateScore(
        Skill skill,
        string normalizedRequest,
        HashSet<string> requestWords)
    {
        int score = 0;
        string normalizedName = Normalize(skill.Name.Replace('-', ' ').Replace('_', ' '));

        if (!string.IsNullOrWhiteSpace(normalizedName) &&
            normalizedRequest.Contains(normalizedName, StringComparison.Ordinal))
        {
            score += 10;
        }

        foreach (string trigger in ReadTriggers(skill.Instructions))
        {
            string normalizedTrigger = Normalize(trigger);
            if (normalizedTrigger.Length == 0)
                continue;

            if (normalizedRequest.Contains(normalizedTrigger, StringComparison.Ordinal))
            {
                score += normalizedTrigger.Contains(' ') ? 10 : 7;
                continue;
            }

            HashSet<string> triggerWords = GetWords(normalizedTrigger);
            if (triggerWords.Count == 0)
                continue;

            int overlap = requestWords.Intersect(triggerWords).Count();
            double coverage = (double)overlap / triggerWords.Count;

            if (coverage >= 0.75)
                score += 6;
            else if (coverage >= 0.5)
                score += 3;
        }

        HashSet<string> descriptionWords = GetWords(Normalize(skill.Description));
        int descriptionOverlap = requestWords.Intersect(descriptionWords).Count();
        score += Math.Min(descriptionOverlap * 2, 6);

        return score;
    }

    private static IEnumerable<string> ReadTriggers(string instructions)
    {
        if (string.IsNullOrWhiteSpace(instructions))
            yield break;

        using var reader = new StringReader(instructions);
        if (reader.ReadLine()?.Trim().TrimStart('\uFEFF') != "---")
            yield break;

        string? line;
        while ((line = reader.ReadLine()) != null)
        {
            if (line.Trim() == "---")
                yield break;

            if (!line.TrimStart().StartsWith("triggers:", StringComparison.OrdinalIgnoreCase))
                continue;

            string value = line[(line.IndexOf(':') + 1)..].Trim().Trim('[', ']');
            foreach (string trigger in value.Split(',', StringSplitOptions.RemoveEmptyEntries))
            {
                string cleaned = trigger.Trim().Trim('"', '\'');
                if (!string.IsNullOrWhiteSpace(cleaned))
                    yield return cleaned;
            }

            yield break;
        }
    }

    private static HashSet<string> GetWords(string text) =>
        Regex.Matches(text, @"[\p{L}\p{N}]+")
            .Select(match => match.Value)
            .Where(word => word.Length > 2 && !StopWords.Contains(word))
            .ToHashSet(StringComparer.OrdinalIgnoreCase);

    private static string Normalize(string value)
    {
        string decomposed = (value ?? string.Empty)
            .ToLowerInvariant()
            .Normalize(NormalizationForm.FormD);

        var result = new StringBuilder(decomposed.Length);
        foreach (char character in decomposed)
        {
            if (CharUnicodeInfo.GetUnicodeCategory(character) != UnicodeCategory.NonSpacingMark)
                result.Append(character);
        }

        return Regex.Replace(result.ToString().Normalize(NormalizationForm.FormC), @"\s+", " ").Trim();
    }
}
