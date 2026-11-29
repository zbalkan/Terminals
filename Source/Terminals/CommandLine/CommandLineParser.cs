using System;
using System.Collections.Generic;
using System.IO;
using System.Text;

namespace Terminals.CommandLine
{
    // The application needs only its ten fixed options, not a reflection-based
    // general-purpose argument framework. Keep the historical slash/dash syntax.
    internal static class CommandLineParser
    {
        internal static bool ParseArguments(IEnumerable<string> arguments, CommandLineArgs destination, Action<string> report)
        {
            return Parse(arguments, destination, report, new HashSet<string>(StringComparer.Ordinal), 0);
        }

        private static bool Parse(IEnumerable<string> arguments, CommandLineArgs destination, Action<string> report,
            HashSet<string> seen, int depth)
        {
            bool valid = true;
            foreach (string argument in arguments)
            {
                if (string.IsNullOrEmpty(argument)) continue;
                if (argument[0] == '@')
                {
                    if (depth >= 32)
                    {
                        report("Response file nesting limit exceeded.");
                        valid = false;
                        continue;
                    }
                    string[] nested;
                    try { nested = Tokenize(File.ReadAllText(argument.Substring(1))); }
                    catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException ||
                        ex is ArgumentException || ex is NotSupportedException || ex is FormatException ||
                        ex is System.Security.SecurityException)
                    {
                        report("Cannot read response file: " + ex.Message);
                        valid = false;
                        continue;
                    }
                    valid &= Parse(nested, destination, report, seen, depth + 1);
                    continue;
                }
                if (argument[0] != '/' && argument[0] != '-')
                {
                    report("Unrecognized command line argument '" + argument + "'");
                    valid = false;
                    continue;
                }

                int end = argument.IndexOfAny(new[] { ':', '+', '-' }, 1);
                string name = end < 0 ? argument.Substring(1) : argument.Substring(1, end - 1);
                string value = end < 0 ? null : argument.Substring(end + (argument[end] == ':' ? 1 : 0));
                switch (name)
                {
                    case "u": name = "url"; break;
                    case "ff": name = "favsfile"; break;
                    case "au": name = "AutomaticallyUpdate"; break;
                    case "c": name = "console"; break;
                    case "v": name = "machine"; break;
                    case "f": name = "fullscreen"; break;
                    case "r": name = "reuse"; break;
                }

                bool isFlag = name == "AutomaticallyUpdate" || name == "console" ||
                    name == "fullscreen" || name == "reuse";
                if (!isFlag && name != "url" && name != "favs" && name != "config" &&
                    name != "cred" && name != "favsfile" && name != "machine")
                {
                    report("Unrecognized command line argument '" + argument + "'");
                    valid = false;
                    continue;
                }
                if (!seen.Add(name))
                {
                    report("Duplicate '" + name + "' argument");
                    valid = false;
                    continue;
                }
                if (isFlag ? value != null && value != "+" && value != "-" : string.IsNullOrEmpty(value))
                {
                    report("'" + value + "' is not a valid value for the '" + name + "' command line option");
                    valid = false;
                    continue;
                }

                switch (name)
                {
                    case "url": destination.url = value; break;
                    case "favs": destination.favs = value; break;
                    case "config": destination.configFile = value; break;
                    case "cred": destination.credentialsFile = value; break;
                    case "favsfile": destination.favoritesFile = value; break;
                    case "machine": destination.machine = value; break;
                    case "AutomaticallyUpdate": destination.AutomaticallyUpdate = value != "-"; break;
                    case "console": destination.console = value != "-"; break;
                    case "fullscreen": destination.fullscreen = value != "-"; break;
                    case "reuse": destination.reuse = value != "-"; break;
                }
            }
            return valid;
        }

        // Response files allow whitespace-separated arguments, quoted values and
        // comments beginning with # at a token boundary. Backslashes are literal
        // except directly before a quote, using Windows command-line conventions.
        internal static string[] Tokenize(string contents)
        {
            var arguments = new List<string>();
            int index = 0;
            while (index < contents.Length)
            {
                if (char.IsWhiteSpace(contents[index])) { index++; continue; }
                if (contents[index] == '#')
                {
                    while (index < contents.Length && contents[index] != '\n') index++;
                    continue;
                }
                var token = new StringBuilder();
                bool quoted = false;
                while (index < contents.Length && (quoted || !char.IsWhiteSpace(contents[index])))
                {
                    if (contents[index] == '\\')
                    {
                        int start = index;
                        while (index < contents.Length && contents[index] == '\\') index++;
                        int count = index - start;
                        if (index < contents.Length && contents[index] == '"')
                        {
                            token.Append('\\', count / 2);
                            if (count % 2 == 0) quoted = !quoted;
                            else token.Append('"');
                            index++;
                        }
                        else token.Append('\\', count);
                    }
                    else if (contents[index] == '"') { quoted = !quoted; index++; }
                    else token.Append(contents[index++]);
                }
                if (quoted) throw new FormatException("Unbalanced quote in response file.");
                arguments.Add(token.ToString());
            }
            return arguments.ToArray();
        }
    }
}
