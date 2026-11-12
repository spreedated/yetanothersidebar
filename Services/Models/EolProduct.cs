using System;
using System.Text.Json.Serialization;

namespace Services.Models
{
    public sealed record EolProduct
    {
        [JsonIgnore]
        public string Name { get; init; }

        [JsonPropertyName("date")]
        public DateTime DateVersion { get; init; }

        [JsonPropertyName("link")]
        public string Link { get; init; }

        [JsonPropertyName("name")]
        public string VersionString { get; init; }

        public Version Version
        {
            get
            {
                return Version.TryParse(this.VersionString, out Version version) ? version : null;
            }
        }
    }
}
