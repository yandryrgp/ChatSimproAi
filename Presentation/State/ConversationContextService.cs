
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
        Messages.Add(new Message
        {
            Role = role,
            Content = content,
            UsedSkills = usedSkills?.ToList() ?? new List<string>(),
            Timestamp = DateTime.Now
        });
    }

    public IReadOnlyList<Message> GetHistory(int count = 10)
    {
        return Messages
            .TakeLast(count)
            .ToList();
    }

    public void Clear()
    {
        Messages.Clear();
    }
}
