using System.Windows.Forms;
using RSBot.Core;
using RSBot.Core.Components;
using RSBot.Core.Plugins;
using RSBot.WebDashboard.Views;

namespace RSBot.WebDashboard
{
    public class WebDashboardView : IPluginView
    {
        public string InternalName => "RSBot.WebDashboard";
        public string DisplayName => "Web Dashboard";
        public bool DisplayAsTab => true;
        public int Index => 200;
        public bool RequireIngame => false;
        public Control View => Views.View.Main;

        public void Translate()
        {
            LanguageManager.Translate(View, Kernel.Language);
        }
    }
}
