using System.Reflection;

namespace Meldii.Views
{
    public class HelpView
    {
        public string AssemblyVersion
        {
            get
            {
                var version = Assembly.GetExecutingAssembly().GetName().Version;
                return "Version: " + (version == null ? "" : version.ToString());
            }
        }
    }
}
