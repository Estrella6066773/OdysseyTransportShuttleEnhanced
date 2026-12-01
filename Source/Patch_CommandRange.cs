using System.Collections.Generic;
using HarmonyLib;
using RimWorld;
using Verse;

namespace OdysseyTransportShuttleEnhanced
{
    /// <summary>
    /// 在机械师自己的控制范围之外，补上绑定飞船周围的一圈。这圈以飞船为圆心。
    ///
    /// 联动关系：原版 Pawn_MechanitorTracker.CanCommandTo 只认机械师脚下、半径 24.9（距离平方小于 620.01）的格子，
    /// 而且格子必须在机械师当前所在的地图上。机械师与飞船在同一张地图时，本后缀在原判定失败后再问 Hediff_MechanitorShuttleLink.Covers。
    /// 机械师在另一张地图时，原版 MechanitorUtility.InMechanitorCommandRange 会直接返回失败，根本不会调用 CanCommandTo。
    /// Patch_InMechanitorCommandRange 补上这一路：目标落在该地图上某艘已生成的绑定飞船圈内，命令仍然成立。
    /// 飞行途中飞船处于取消生成状态，这圈范围暂停，带宽不受影响。
    ///
    /// 注意：24.9 和 620.01 是原版私有常量，这里抄同一对数字，避免和机械师自己的圈差出一格。
    /// 范围圈由 DrawCommandRadius 与 SelectionDrawer 两处画出，谓词只判断格子是否在当前地图内。
    /// </summary>
    [HarmonyPatch(typeof(Pawn_MechanitorTracker), nameof(Pawn_MechanitorTracker.CanCommandTo))]
    public static class Patch_CanCommandTo
    {
        public static void Postfix(Pawn_MechanitorTracker __instance, LocalTargetInfo target, ref bool __result)
        {
            if (__result)
            {
                return;
            }

            Pawn pawn = __instance.Pawn;
            Map map = pawn.MapHeld;
            if (map == null || !target.Cell.InBounds(map))
            {
                return;
            }

            Hediff_MechanitorShuttleLink link = Hediff_MechanitorShuttleLink.Of(pawn);
            if (link != null && link.Covers(map, target.Cell))
            {
                __result = true;
            }
        }
    }

    /// <summary>
    /// 机械师与机械族不在同一张地图时，仍允许对飞船圈内的目标下令。
    ///
    /// 联动关系：原方法先比较 mech.MapHeld 与监督者的 MapHeld，不同就返回失败。
    /// 本后缀在失败之后，用机械族所在地图（目标是物体时用目标所在地图）询问 Covers。
    /// 同一张地图上的飞船圈仍由 Patch_CanCommandTo 放行，这里不会重复改写已经成功的结果。
    /// </summary>
    [HarmonyPatch(typeof(MechanitorUtility), nameof(MechanitorUtility.InMechanitorCommandRange))]
    public static class Patch_InMechanitorCommandRange
    {
        public static void Postfix(Pawn mech, LocalTargetInfo target, ref bool __result)
        {
            if (__result || mech == null)
            {
                return;
            }

            Pawn overseer = mech.GetOverseer();
            if (overseer == null)
            {
                return;
            }

            Hediff_MechanitorShuttleLink link = Hediff_MechanitorShuttleLink.Of(overseer);
            if (link == null)
            {
                return;
            }

            Map map = target.HasThing ? target.Thing.MapHeld : null;
            if (map == null)
            {
                map = mech.MapHeld;
            }

            if (link.Covers(map, target.Cell))
            {
                __result = true;
            }
        }
    }

    [HarmonyPatch(typeof(Pawn_MechanitorTracker), nameof(Pawn_MechanitorTracker.DrawCommandRadius))]
    public static class Patch_DrawCommandRadius
    {
        public static void Postfix(Pawn_MechanitorTracker __instance)
        {
            if (!__instance.Pawn.Spawned || !__instance.AnySelectedDraftedMechs)
            {
                return;
            }

            Hediff_MechanitorShuttleLink link = Hediff_MechanitorShuttleLink.Of(__instance.Pawn);
            link?.DrawRadiiOn(__instance.Pawn.Map);
        }
    }

    /// <summary>
    /// 玩家正在看飞船所在的地图，而绑定的机械师不在这张地图上时，画出飞船周围的控制圈。
    ///
    /// 联动关系：机械师本人的 DrawAt 只会在他所在的地图上调用 DrawCommandRadius。
    /// 本后缀挂在 SelectionDrawer.DrawSelectionOverlays，只在已征召机械族被选中、且监督者不在当前地图时补画。
    /// 监督者就在当前地图时不画，避免和 DrawCommandRadius 叠成两圈。
    /// </summary>
    [HarmonyPatch(typeof(SelectionDrawer), nameof(SelectionDrawer.DrawSelectionOverlays))]
    public static class Patch_DrawRemoteShuttleRange
    {
        private static readonly HashSet<Pawn> DrawnOverseers = new HashSet<Pawn>();

        public static void Postfix()
        {
            Map map = Find.CurrentMap;
            DrawnOverseers.Clear();
            if (map == null)
            {
                return;
            }

            List<Pawn> selected = Find.Selector.SelectedPawns;
            for (int i = 0; i < selected.Count; i++)
            {
                Pawn pawn = selected[i];
                if (pawn == null || !pawn.Drafted || !pawn.IsColonyMech)
                {
                    continue;
                }

                Pawn overseer = pawn.GetOverseer();
                if (overseer?.mechanitor == null || overseer.MapHeld == map || !DrawnOverseers.Add(overseer))
                {
                    continue;
                }

                Hediff_MechanitorShuttleLink.Of(overseer)?.DrawRadiiOn(map);
            }
        }
    }
}
