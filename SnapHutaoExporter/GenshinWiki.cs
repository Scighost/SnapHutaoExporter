using System.Text.Json.Serialization;

namespace SnapHutaoExporter;

public class GenshinWikiWrapper
{

    [JsonPropertyName("retcode")]
    public int RetCode { get; set; }

    [JsonPropertyName("message")]
    public string Message { get; set; }

    [JsonPropertyName("data")]
    public GenshinWiki Data { get; set; }
}


public class GenshinWiki
{

    [JsonPropertyName("all_avatar")]
    public List<GenshinWikiItem> Avatars { get; set; }


    [JsonPropertyName("all_weapon")]
    public List<GenshinWikiItem> Weapons { get; set; }

}


public class GenshinWikiItem
{

    [JsonPropertyName("id")]
    public int Id { get; set; }

    [JsonPropertyName("name")]
    public string Name { get; set; }

    [JsonPropertyName("level")]
    public int Level { get; set; }
}