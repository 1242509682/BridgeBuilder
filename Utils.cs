using Terraria;
using TShockAPI;
using static BridgeBuilder.BridgeBuilder;

namespace BridgeBuilder;

internal class Utils
{
    #region 检查方块放置可用性(允许相同图格覆盖)
    /// <summary>
    /// 检查指定瓦片位置是否可以放置玩家当前手持的物品。
    /// </summary>
    /// <param name="x">目标瓦片 X 坐标</param>
    /// <param name="y">目标瓦片 Y 坐标</param>
    /// <param name="plr">玩家对象</param>
    /// <returns>若可放置返回 true，否则 false</returns>
    public static bool CheckTileUsed(int x, int y, TSPlayer plr)
    {
        // 1. 快速拒绝：坐标越界
        if ((uint)x >= (uint)Main.maxTilesX || (uint)y >= (uint)Main.maxTilesY)
            return false;

        var item = plr.SelectedItem;
        var tile = Main.tile[x, y];

        // 2. 快速拒绝：无效物品
        if (item == null || item.IsAir || item.stack <= 0)
            return false;

        // 3. 快速拒绝：超出放置范围（使用切比雪夫距离）
        int dx = Math.Abs(plr.TileX - x);
        int dy = Math.Abs(plr.TileY - y);
        if (dx > Config.MaxPlaceLength || dy > Config.MaxPlaceLength)
            return false;

        // 4. 区域保护检查
        if (TShock.Regions.InArea(x, y))
            return false;

        // 5. 根据物品类型检查放置条件
        if (item.createTile >= 0)
        {
            // 如果目标位置没有方块，可以放置
            if (!tile.active())
                return true;

            // 如果目标位置已有相同类型的方块，也允许放置（覆盖）
            if (tile.type == item.createTile)
                return true;

            // 其他情况不允许放置
            return false;
        }

        if (item.createWall >= 0)
        {
            // 如果目标位置没有墙，可以放置
            if (tile.wall == 0)
                return true;

            // 如果目标位置已有相同类型的墙，也允许放置（覆盖）
            if (tile.wall == item.createWall)
                return true;

            // 其他情况不允许放置
            return false;
        }

        // 物品无法放置方块或墙
        return false;
    }
    #endregion

    #region 任务队列成员
    public static bool NeedWaitTask(TSPlayer plr)
    {
        if (isTaskRunning)
        {
            plr?.SendErrorMessage("另一个创建任务正在执行，请稍后再操作");
        }
        return isTaskRunning;
    }

    public static bool NeedInGame(TSPlayer plr)
    {
        if (!plr.RealPlayer)
        {
            plr.SendErrorMessage("请进入游戏后再操作！");
        }
        return !plr.RealPlayer;
    }

    public static void StartGen()
    {
        isTaskRunning = true;
    }

    public static void StopGen()
    {
        isTaskRunning = false;
        TShock.Utils.SaveWorld();
    }

    public static void GenAfter()
    {
        InformPlayers();
        StopGen();
    }

    public static void InformPlayers()
    {
        TSPlayer[] plrs = TShock.Players;

        foreach (TSPlayer plr in plrs)
        {
            if (plr == null || !plr.Active)
            {
                continue;
            }

            for (int j = 0; j < 255; j++)
            {
                for (int k = 0; k < Main.maxSectionsX; k++)
                {
                    for (int l = 0; l < Main.maxSectionsY; l++)
                    {
                        Netplay.Clients[j].TileSections[k, l] = false;
                    }
                }
            }
        }
    }
    #endregion
}
