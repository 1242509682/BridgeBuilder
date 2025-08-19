using Terraria;
using Terraria.Localization;
using TerrariaApi.Server;
using Microsoft.Xna.Framework;
using TShockAPI;
using TShockAPI.Hooks;

namespace BridgeBuilder;

[ApiVersion(2, 1)]
public class BridgeBuilder : TerrariaPlugin
{
    #region 插件信息
    public override string Name => System.Reflection.Assembly.GetExecutingAssembly().GetName().Name!;
    public override Version Version => new Version(1, 1, 3);
    public override string Author => "Soofa，熙恩，羽学";
    public override string Description => "铺桥!";
    #endregion

    #region 全局变量
    internal static Configuration Config = new();
    public static int GetUnixTimestamp => (int)DateTime.UtcNow.Subtract(new DateTime(1970, 1, 1)).TotalSeconds;
    public static bool isTaskRunning { get; set; }
    #endregion

    #region 注册与卸载
    public BridgeBuilder(Main game) : base(game) { }
    public override void Initialize()
    {
        LoadConfig();
        GeneralHooks.ReloadEvent += ReloadConfig;
        Commands.ChatCommands.Add(new("bridgebuilder.bridge", this.BridgeCmd, "bridge", "桥来", "bg")
        {
            AllowServer = false,
            HelpText = "朝着你看的方向建造桥梁。（你需要持有一定数量的平台或团队块或种植盆。）"
        });
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing)
        {
            GeneralHooks.ReloadEvent -= ReloadConfig;
            Commands.ChatCommands.RemoveAll(x => x.CommandDelegate == this.BridgeCmd);
        }
        base.Dispose(disposing);
    }
    #endregion

    #region 配置重载读取与写入方法
    private static void ReloadConfig(ReloadEventArgs args = null!)
    {
        LoadConfig();
        args.Player.SendInfoMessage("[一键铺平台]重新加载配置完毕。");
    }

    private static void LoadConfig()
    {
        Config = Configuration.Read();
        Config.Write();
    }
    #endregion

    #region 主体指令方法
    private async void BridgeCmd(CommandArgs args)
    {
        var plr = args.Player;

        if (plr == null) return;

        if (!Config.Enabled)
        {
            plr.SendErrorMessage("一键铺平台功能未开启,请联系管理员。");
            return;
        }

        if (Utils.NeedWaitTask(plr) || Utils.NeedInGame(plr)) return;

        await BuildBridgeAsync(args, plr);
    }
    #endregion

    #region 异步执行指令方法
    private static Task BuildBridgeAsync(CommandArgs args, TSPlayer plr)
    {
        Utils.StartGen();
        int secondLast = GetUnixTimestamp;

        var flag = false;

        return Task.Run(() =>
        {
            var dx = plr.TPlayer.direction;
            var dy = 0;

            // 解析参数：方向 + 可选的数量
            int Custom = -1;
            int sType = -1;  // 新增：斜坡类型参数 (-1表示未指定)
            bool isFillMode = false; // 新增：填充模式标志
            bool isUndoMode = false; // 新增：撤销模式标志

            // 第一步：尝试解析斜坡参数（支持简写格式）
            for (int idx = 0; idx < args.Parameters.Count; idx++)
            {
                // 支持 s1 格式（无冒号）
                if (args.Parameters[idx].StartsWith("s", StringComparison.OrdinalIgnoreCase))
                {
                    string val = args.Parameters[idx].ToLower();
                    string num = new string(val.Where(char.IsDigit).ToArray());
                    if (!string.IsNullOrEmpty(num) && int.TryParse(num, out int st) && st >= 0 && st <= 4)
                    {
                        sType = st;
                        args.Parameters.RemoveAt(idx); // 移除已解析的参数
                        break;
                    }
                    else
                    {
                        flag = true;
                        plr.SendErrorMessage("斜坡参数无效！必须为s0到s4（示例：/bg s1）");
                        return;
                    }
                }
                // 检查填充命令
                else if (args.Parameters[idx].Equals("f", StringComparison.OrdinalIgnoreCase))
                {
                    isFillMode = true;
                    args.Parameters.RemoveAt(idx);
                    break;
                }
                // 检查撤销命令
                else if (args.Parameters[idx].Equals("b", StringComparison.OrdinalIgnoreCase))
                {
                    isUndoMode = true;
                    args.Parameters.RemoveAt(idx);
                    break;
                }
            }

            // 撤销模式
            if (isUndoMode)
            {
                UndoFill(plr);
                return;
            }

            // 填充模式
            if (isFillMode)
            {
                Fill(plr, ref flag, Custom);
            }

            // 第二步：解析方向参数
            if (args.Parameters.Count > 0)
            {
                // 尝试解析第一个参数为方向
                var Param = args.Parameters[0].ToLower();
                if (Param == "上" || Param == "下" || Param == "up" || Param == "down")
                {
                    if (Param == "上" || Param == "up")
                    {
                        dy = -1;
                        dx = 0;
                    }
                    else if (Param == "下" || Param == "down")
                    {
                        dy = 1;
                        dx = 0;
                    }

                    // 如果有第二个参数，尝试解析为数量
                    if (args.Parameters.Count > 1 && int.TryParse(args.Parameters[1], out int count))
                    {
                        Custom = Math.Min(count, Config.MaxPlaceLength);
                    }
                }
                // 尝试解析第一个参数为数量（水平方向）
                else if (int.TryParse(Param, out int count))
                {
                    Custom = Math.Min(count, Config.MaxPlaceLength);
                }
                else if (sType == -1 || Param == "help" || Param == "h") // 如果不是斜坡参数且不是方向/数量
                {
                    plr.SendErrorMessage("          [i:3455][c/AD89D5:一][c/D68ACA:键][c/DF909A:铺][c/E5A894:桥][i:3454]");
                    plr.SendMessage("/bg h ——指令菜单", 240, 250, 150);
                    plr.SendMessage("/bg f ——填满周围方块/墙(支持封闭空间)", 240, 250, 150);
                    plr.SendMessage("/bg b ——撤销上次填充", 240, 250, 150);
                    plr.SendMessage("/bg ——手持方块或墙在[c/F8B057:从脚下]放置", 240, 250, 150);
                    plr.SendMessage("/bg 半砖 ——放置平台同时[c/64DC4D:变成半砖]", 240, 250, 150);
                    plr.SendMessage("/bg 数量 ——放置[c/4B90D8:指定数量]方块或墙", 240, 250, 150);
                    plr.SendMessage("/bg 数量 半砖 ——放置指定数量方块/墙,并[c/4BD8D2:变成半砖]", 240, 250, 150);
                    plr.SendMessage("/bg 方向 ——朝[c/F88956:指定方向]放置方块/墙", 240, 250, 150);
                    plr.SendMessage("/bg 方向 数量 ——朝[c/F1545F:指定方向]放置[c/4BD8D3:指定数量]方块/墙", 240, 250, 150);
                    plr.SendMessage("/bg 方向 数量 半砖 ——朝[c/4B90D8:指定方向]放置[c/4BD8D3:数量]方块/墙,并变成[c/64DC4D:半砖]", 240, 250, 150);
                    plr.SendMessage($"[c/F88857:数量：] 1 到 [c/E84F5D:{Config.MaxPlaceLength}] 格", 236, 210, 140);
                    plr.SendMessage("[c/F88857:方向：]上[c/47D0C4:(从头顶开始放置)] 下[c/E84F5D:(从站立方块往下一格放置)]", 130, 155, 220);
                    plr.SendMessage("[c/F88857:半砖：] s0全砖 [c/4CD8CF:s1右斜坡] [c/4B90D8:s2左斜坡] [c/F1E852:s3右半砖] [c/E84F5D:s4左半砖]", 240, 145, 140);

                    flag = true;
                    return;
                }
            }

            if (!isFillMode)
            {
                // 如果指定了数量，使用它；否则使用最大配置长度
                int Limit = (Custom != -1) ? Custom : Config.MaxPlaceLength;

                int x = (int)(plr.TPlayer.Center.X / 16);
                int y = (int)(plr.TPlayer.Center.Y / 16);

                // 计算起始坐标
                var startX = x;
                if (dx == -1) // 向左
                    startX -= 1; // 从玩家左侧一格开始
                else // 向右或垂直
                    startX += 1; // 从玩家右侧一格开始

                var j = 0;
                if (dy == 0) // 水平建造：在脚下位置建平台
                {
                    j = y + 2;
                }
                else if (dy == -1) // 向上：从头顶上方一格开始
                {
                    j = y - 2;
                }
                else // 向下：从站立方块下方一格开始
                {
                    j = y + 2;
                }

                // 检查物品是否可放置
                var item = plr.SelectedItem;
                if (item.createTile < 0 && item.createWall < 0)
                {
                    plr.SendErrorMessage("你手持的物品无法放置。");
                    flag = true;
                    return;
                }

                // 验证 Y 坐标是否在世界范围内
                if (j < 0 || j >= Main.maxTilesY)
                {
                    plr.SendErrorMessage("无法在这里建造桥梁。Y坐标超出范围。");
                    flag = true;
                    return;
                }

                var Count = 0;
                var i = 0;

                // 主建造循环 - 添加 Limit 限制
                while (item.stack > 0 && Count < Limit && Utils.CheckTileUsed(startX + (i * dx), j, plr))
                {
                    var cX = startX + (i * dx);
                    var cY = j;
                    var tile = Main.tile[cX, cY];

                    // 放置方块或墙
                    if (item.createTile >= 0)
                    {
                        WorldGen.PlaceTile(cX, cY, item.createTile, false, true, -1, item.placeStyle);

                        // 新增：斜坡处理逻辑
                        if (sType >= 0)
                        {
                            if (sType != 0)
                            {
                                // 设置半砖斜坡 (1-4)
                                WorldGen.SlopeTile(cX, cY, sType);
                            }
                            else
                            {
                                // 清除半砖斜坡
                                Main.tile[cX, cY].Clear(Terraria.DataStructures.TileDataType.Slope);
                            }
                        }

                    }
                    else if (item.createWall >= 0)
                    {
                        Main.tile[cX, cY].wall = (ushort)item.createWall;
                    }

                    // 更新客户端显示
                    TSPlayer.All.SendTileRect((short)cX, (short)cY, 1, 1);

                    plr.SelectedItem.stack--; // 消耗物品

                    i++;
                    Count++;

                    // 垂直方向移动 Y 坐标
                    if (dy != 0)
                    {
                        j += dy;
                        // 检查 Y 是否越界
                        if (j < 0 || j >= Main.maxTilesY)
                            break;
                    }
                }

                // 输出结果
                if (Count > 0)
                {
                    string info = dy switch
                    {
                        -1 => "向上",
                        1 => "向下",
                        _ => dx == -1 ? "向左" : "向右"
                    };

                    // 新增斜坡信息显示
                    string slopeInfo = sType switch
                    {
                        -1 => "",
                        0 => " [全砖]",
                        1 => " [左斜坡]",
                        2 => " [右斜坡]",
                        3 => " [左半砖]",
                        4 => " [右半坡]",
                        _ => ""
                    };

                    plr.SendMessage($"[c/4C92D8:{Count}]格平台 [c/4CD8CC:{info}] {slopeInfo} 建造完成！" +
                                    $"{(Custom != -1 ? $"(指定:{Custom})" : "")}", 240, 250, 150);
                }
                else
                {
                    flag = true;
                    plr.SendErrorMessage("没有足够的空间或物品来建造桥梁。");
                }

                // 同步物品数据到客户端
                NetMessage.SendData((int)PacketTypes.PlayerSlot, -1, -1, NetworkText.FromLiteral(plr.SelectedItem.Name), plr.Index, plr.TPlayer.selectedItem);
                NetMessage.SendData((int)PacketTypes.PlayerSlot, plr.Index, -1, NetworkText.FromLiteral(plr.SelectedItem.Name), plr.Index, plr.TPlayer.selectedItem);
            }

        }).ContinueWith(_ =>
        {
            if (flag)
            {
                isTaskRunning = false;
            }
            else
            {
                // 结束任务
                Utils.GenAfter();

                int value = GetUnixTimestamp - secondLast;

                if (!TShock.ServerSideCharacterConfig.Settings.Enabled)
                {
                    plr.SendMessage($"本次用时 [c/4C92D8:{value}] 秒, [c/F05461:注：]本插件只在[c/66DC4D:强制开荒]下消耗物品", 240, 250, 150);
                }
                else
                {
                    plr.SendMessage($"本次用时 [c/4C92D8:{value}] 秒, [i:3456][C/F2F2C7:插件开发] [C/BFDFEA:by] [c/00FFFF:羽学] | [c/7CAEDD:熙恩][i:3459]", 240, 250, 150);
                }
            }
        });
    }
    #endregion

    #region 填充模式
    // 添加一个静态字典来存储玩家的填充历史记录（只记录坐标）
    private static Dictionary<string, Stack<List<Point>>> FillHistory = new Dictionary<string, Stack<List<Point>>>();
    private static void Fill(TSPlayer plr, ref bool flag, int Custom)
    {
        // 填充模式逻辑
        var item = plr.SelectedItem;
        if (item.createTile < 0 && item.createWall < 0)
        {
            plr.SendErrorMessage("你手持的物品无法放置。");
            flag = true;
            return;
        }

        int x = (int)(plr.TPlayer.Center.X / 16);
        int y = (int)(plr.TPlayer.Center.Y / 16);

        // 获取玩家周围8个方向的坐标
        var directions = new[] { (1, 0), (-1, 0), (0, 1), (0, -1), (1, 1), (1, -1), (-1, 1), (-1, -1) };
        var Queue = new Queue<(int, int)>();
        var filled = new HashSet<(int, int)>();

        // 初始化历史记录
        if (!FillHistory.ContainsKey(plr.Name))
        {
            FillHistory[plr.Name] = new Stack<List<Point>>();
        }

        List<Point> History = new List<Point>(); //用于记录当前填充位置

        // 初始化队列，添加周围8个方向
        foreach (var (dx, dy) in directions)
        {
            int newX = x + dx;
            int newY = y + dy;
            if (Utils.CheckTileUsed(newX, newY, plr))
            {
                Queue.Enqueue((newX, newY));
            }
        }

        int Count = 0;
        int max = (Custom != -1) ? Math.Min(Custom, Config.MaxPlaceLength) : Config.MaxPlaceLength;

        // BFS填充
        while (Queue.Count > 0 && Count < max && item.stack > 0)
        {
            var (curX, curY) = Queue.Dequeue();

            if (filled.Contains((curX, curY))) continue;

            // 检查是否已有方块（无论是放置方块还是墙壁，遇到方块都停止）
            if (Main.tile[curX, curY].active())
            {
                filled.Add((curX, curY)); // 标记为已处理但不放置
                continue;
            }

            // 记录填充位置
            History.Add(new Point(curX, curY));

            // 放置方块或墙
            if (item.createTile >= 0)
            {
                WorldGen.PlaceTile(curX, curY, item.createTile, false, true, -1, item.placeStyle);
            }
            else if (item.createWall >= 0)
            {
                Main.tile[curX, curY].wall = (ushort)item.createWall;
            }

            // 更新客户端显示
            TSPlayer.All.SendTileRect((short)curX, (short)curY, 1, 1);
            plr.SelectedItem.stack--; // 消耗物品
            filled.Add((curX, curY));
            Count++;

            // 将相邻的8个方向加入队列（如果是墙壁填充，遇到方块则不扩展）
            foreach (var (dx, dy) in directions)
            {
                int newX = curX + dx;
                int newY = curY + dy;

                if (!filled.Contains((newX, newY)) &&
                    newX >= 0 && newX < Main.maxTilesX &&
                    newY >= 0 && newY < Main.maxTilesY)
                {
                    // 检查相邻位置是否有方块，有则不加入队列
                    if (Main.tile[newX, newY].active())
                    {
                        continue; // 遇到方块，不加入队列
                    }

                    if (Utils.CheckTileUsed(newX, newY, plr))
                    {
                        Queue.Enqueue((newX, newY));
                    }
                }
            }
        }

        // 保存历史记录
        if (History.Count > 0)
        {
            FillHistory[plr.Name].Push(History);
        }

        // 输出填充结果
        if (Count > 0)
        {
            plr.SendMessage($"[c/4C92D8:{Count}]格填充完成！" +
                            $"{(Custom != -1 ? $"(指定:{Custom})" : "")}", 240, 250, 150);
        }
        else
        {
            flag = true;
            plr.SendErrorMessage("没有足够的空间或物品来进行填充");
        }

        // 同步物品数据到客户端
        NetMessage.SendData((int)PacketTypes.PlayerSlot, -1, -1, NetworkText.FromLiteral(plr.SelectedItem.Name), plr.Index, plr.TPlayer.selectedItem);
        NetMessage.SendData((int)PacketTypes.PlayerSlot, plr.Index, -1, NetworkText.FromLiteral(plr.SelectedItem.Name), plr.Index, plr.TPlayer.selectedItem);

        return;
    }
    #endregion

    #region 撤销填充的方法
    private static void UndoFill(TSPlayer plr)
    {
        if (!FillHistory.ContainsKey(plr.Name) || FillHistory[plr.Name].Count == 0)
        {
            plr.SendErrorMessage("没有可撤销的填充操作。");
            return;
        }

        List<Point> LastFill = FillHistory[plr.Name].Pop();
        int count = 0;

        foreach (var point in LastFill)
        {
            // 清除方块和墙壁
            Main.tile[point.X, point.Y].ClearEverything();

            // 发送更新到客户端
            TSPlayer.All.SendTileRect((short)point.X, (short)point.Y, 1, 1);
            count++;
        }

        plr.SendMessage($"已撤销上次填充操作，清除了 [c/4C92D8:{count}] 个图格。", 240, 250, 150);
    } 
    #endregion
}