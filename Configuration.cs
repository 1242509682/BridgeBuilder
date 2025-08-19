using System.Globalization;
using Newtonsoft.Json;
using TShockAPI;

namespace BridgeBuilder;

internal class Configuration
{
    #region 实例变量
    [JsonProperty("插件开关", Order = -1)]
    public bool Enabled { get; set; } = true;

    [JsonProperty("允许快速铺路方块id", Order = 0)]
    public int[] AllowedTileIDs { get; set; } =
    {
        19, 25, 40, 53, 57, 59, 112, 116, 
        123, 117, 130, 145, 146, 147, 160, 161, 170, 171,
        193, 194, 195, 196, 197, 198, 203, 225, 226, 229, 234, 255, 256,
        257, 258, 259, 260, 261, 262, 263, 264, 265,
        266, 267, 268, 311, 312, 313, 314, 315, 321,
        322, 635, 380, 384, 427, 435, 436, 437, 438, 439 
    };

    [JsonProperty("允许快速铺路墙壁id", Order = 1)]
    public int[] AllowedwallIDs { get; set; } = Array.Empty<int>();

    [JsonProperty("一次性最长铺多少格", Order = 2)]
    public int MaxPlaceLength { get; set; } = 2560;
    #endregion

    #region 预设参数方法
    public void SetDefault()
    {
    }
    #endregion

    #region 读取与创建配置文件方法
    public static readonly string FilePath = Path.Combine(TShock.SavePath, "一键铺平台.json");
    public void Write()
    {
        var json = JsonConvert.SerializeObject(this, Formatting.Indented); 
        File.WriteAllText(FilePath, json);
    }

    public static Configuration Read()
    {
        if (!File.Exists(FilePath))
        {
            var NewConfig = new Configuration();
            NewConfig.SetDefault();
            new Configuration().Write();
            return NewConfig;
        }
        else
        {
            var jsonContent = File.ReadAllText(FilePath);
            return JsonConvert.DeserializeObject<Configuration>(jsonContent)!;
        }
    }
    #endregion
}