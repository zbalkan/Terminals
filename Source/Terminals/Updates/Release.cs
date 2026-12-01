using System;
using Newtonsoft.Json;

namespace Terminals.Updates
{
    public class Release
    {
        [JsonProperty("tag_name")]
        public string TagName { get; set; }

        [JsonIgnore]
        public Version Version
        {
            get
            {
                string tag = TagName ?? string.Empty;
                if (tag.StartsWith("v", StringComparison.OrdinalIgnoreCase))
                    tag = tag.Substring(1);
                Version version;
                return System.Version.TryParse(tag, out version) ? version : null;
            }
            set { TagName = value == null ? null : value.ToString(); }
        }

        [JsonProperty("draft")]
        public bool Draft { get; set; }

        [JsonProperty("prerelease")]
        public bool Prerelease { get; set; }

        [JsonProperty("name")]

        public string Name { get; set; }

        [JsonProperty("published_at")]

        public DateTime Published { get; set; }
    }
}