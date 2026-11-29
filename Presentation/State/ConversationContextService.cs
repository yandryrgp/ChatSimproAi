
using ChatSimproAI.Models;
using System.Collections.ObjectModel;

namespace ChatSimproAI.Presentation.State;

public class ConversationContextService
{
    public ObservableCollection<Message> Messages { get; } = new();

    public void AddMessage(
        string role,
        string content,
        IReadOnlyList<string>? usedSkills = null)
    {
        foreach (var previousMessage in Messages.Where(message => message.IsLatestAssistant))
            previousMessage.IsLatestAssistant = false;

        var newMessage = new Message
        {
            Role = role,
            Content = content,
            UsedSkills = usedSkills?.ToList() ?? new List<string>(),
            Timestamp = DateTime.Now,
            IsLatestAssistant = string.Equals(role, "assistant", StringComparison.OrdinalIgnoreCase)
        };

        Messages.Add(newMessage);
    }

    public IReadOnlyList<Message> GetHistory(int count = 10)
    {
        return Messages
            .TakeLast(count)
            .ToList();
    }

    public void Clear()
    {
        foreach (var message in Messages)
            message.IsLatestAssistant = false;

        Messages.Clear();
    }
}
