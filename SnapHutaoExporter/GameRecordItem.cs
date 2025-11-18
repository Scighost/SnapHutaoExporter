using System.Text.Json.Serialization;

namespace SnapHutaoExporter;

public class GameRecordItem
{

    [JsonPropertyName("uid")]
    public long Uid { get; set; }


    [JsonPropertyName("schedule_id")]
    public long ScheduleId { get; set; }


    [JsonPropertyName("data")]
    public object Data { get; set; }


    [JsonIgnore]
    internal string InterData { get; set; }

}