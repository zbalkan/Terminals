using System.Linq;
using Microsoft.Win32;

namespace Terminals.Plugins.Putty
{
    internal class PuttyRegistry
    {
        private const string HIVE = @"Software\SimonTatham\PuTTY\Sessions";

        public string[] GetSessions()
        {
            return GetSessions(Registry.CurrentUser, HIVE);
        }

        internal static string[] GetSessions(RegistryKey root, string path)
        {
            using (var sessionsHive = root.OpenSubKey(path))
            {
                if (null != sessionsHive)
                {
                    return sessionsHive.GetSubKeyNames().OrderBy(s => s)
                        .ToArray();
                }
            }

            return new string[0];
        }


    }
}
