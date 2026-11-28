using SQLitePCL;
using System.Windows;
namespace ChatSimproAI;

public partial class App : Application
{
    protected override void OnStartup(StartupEventArgs e)
    {
        Batteries.Init();

        base.OnStartup(e);
    }
}
