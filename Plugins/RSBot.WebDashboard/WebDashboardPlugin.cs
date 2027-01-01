using RSBot.Core;
using RSBot.Core.Plugins;

namespace RSBot.WebDashboard;

public class WebDashboardPlugin : IPlugin
{
    public string InternalName => "RSBot.WebDashboard";

    public void Initialize()
    {
        Log.Notify("[Web Dashboard] Plugin initialized!");
    }

    public void OnLoadCharacter() { }
}
