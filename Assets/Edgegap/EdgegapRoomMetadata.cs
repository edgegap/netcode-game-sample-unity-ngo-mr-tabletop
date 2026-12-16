// What each table server publishes about itself in the Edgegap Server Browser.
// Indexed keys (filterable) are declared in the server browser configuration: edgegap/server-browser.json.
using Edgegap.ServerBrowser;
using Newtonsoft.Json;

namespace Edgegap.MRTabletop
{
    public class RoomMetadataDTO : MetadataDTO
    {
        /// <summary>Room name shown in the room list. Indexed.</summary>
        [JsonProperty("name")]
        public string Name;

        /// <summary>Five-letter code players type to join, also for private rooms. Indexed.</summary>
        [JsonProperty("room_code")]
        public string RoomCode;

        /// <summary>Private rooms are hidden from the list and Quick Join, but joinable by code. Indexed.</summary>
        [JsonProperty("is_private")]
        public bool? IsPrivate;

        /// <summary>Game build version (Application.version): clients only join matching servers. Indexed.</summary>
        [JsonProperty("version")]
        public string Version;

        /// <summary>Player limit chosen by the room creator.</summary>
        [JsonProperty("max_players")]
        public int? MaxPlayers;

        /// <summary>Players currently at the table.</summary>
        [JsonProperty("players")]
        public int? Players;

        /// <summary>City of the server, for the room list.</summary>
        [JsonProperty("city")]
        public string City;
    }

    public class TableSlotMetadataDTO : MetadataDTO { }
}
