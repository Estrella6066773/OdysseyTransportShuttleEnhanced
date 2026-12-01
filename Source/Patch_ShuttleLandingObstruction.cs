using System.Collections.Generic;
using HarmonyLib;
using RimWorld;
using Verse;

namespace OdysseyTransportShuttleEnhanced
{
    /// <summary>
    /// 一切穿梭机选落点时，地下电缆、VE 管道、挂壁建筑和地板造物不再算挡住。
    ///
    /// 维护说明 · 联动
    ///   原版 RoyalTitlePermitWorker_CallShuttle.ShuttleCanLandHere 逐格调用私有的 GetReportFromCell。
    ///   玩家选点、任务落点和本模组 TransportersArrivalAction_DronePod 都走这条。
    ///   本类用 Prefix 整段替换 GetReportFromCell，建筑阻挡改问 ShuttleLandingObstruction。
    ///   起飞是先 Despawn 再生成离开下落体，不查地面占地，这里不处理起飞。
    ///
    /// 维护说明 · 易错
    ///   原版方法是 private static。签名或阻挡规则改了，这里要跟着改，否则选点会和游戏本体分叉。
    ///   interactionSpot 原版没有使用，参数留着只为对上方法签名。
    ///   树、下落体、运输舱、厚屋顶和天然屋顶仍然阻挡。
    /// </summary>
    [HarmonyPatch(typeof(RoyalTitlePermitWorker_CallShuttle), "GetReportFromCell")]
    public static class Patch_ShuttleLandingCell
    {
        public static bool Prefix(IntVec3 cell, Map map, bool interactionSpot, ThingDef shuttleDef, ref string __result)
        {
            _ = interactionSpot;
            __result = Report(cell, map, shuttleDef);
            return false;
        }

        private static string Report(IntVec3 cell, Map map, ThingDef shuttleDef)
        {
            if (!cell.InBounds(map))
            {
                return "OutOfBounds".Translate().CapitalizeFirst();
            }

            if (cell.Fogged(map))
            {
                return "ShuttleCannotLand_Fogged".Translate().CapitalizeFirst();
            }

            if (!cell.Walkable(map))
            {
                return "ShuttleCannotLand_Unwalkable".Translate().CapitalizeFirst();
            }

            if (!cell.GetAffordances(map).Contains(ThingDefOf.Shuttle.terrainAffordanceNeeded))
            {
                return "ShuttleCannotLand_Unaffordable".Translate(shuttleDef.label).CapitalizeFirst();
            }

            RoofDef roof = cell.GetRoof(map);
            if (roof != null && (roof.isNatural || roof.isThickRoof))
            {
                return "MessageTransportPodsDestinationIsInvalid".Translate().CapitalizeFirst();
            }

            List<Thing> thingList = cell.GetThingList(map);
            for (int i = 0; i < thingList.Count; i++)
            {
                Thing thing = thingList[i];
                if (thing is IActiveTransporter || thing is Skyfaller)
                {
                    return "BlockedBy".Translate(thing).CapitalizeFirst();
                }

                if (thing.def.category == ThingCategory.Building && !ShuttleLandingObstruction.IsIgnoredUtility(thing))
                {
                    return "BlockedBy".Translate(thing).CapitalizeFirst();
                }

                PlantProperties plant = thing.def.plant;
                if (plant != null && plant.IsTree)
                {
                    return "BlockedBy".Translate(thing).CapitalizeFirst();
                }
            }

            return null;
        }
    }

    /// <summary>
    /// 穿梭机生成到格子上时，不拆掉同一格的电缆、管道、挂壁和地板造物。
    ///
    /// 维护说明 · 联动
    ///   落地时 Skyfaller.SpawnThings 经 GenPlace 调用 GenSpawn.SpawningWipes。
    ///   选点已经放过的工具物，这里把擦除结果改回 false，让它们和船体叠在同一格。
    ///   判定与 Patch_ShuttleLandingCell 共用 ShuttleLandingObstruction。
    ///
    /// 维护说明 · 易错
    ///   ShuttleIncoming 在调用基类生成之前，会拆掉占地里所有蓝图。已建成的管道、挂壁和地板造物不受那一步影响。
    ///   只拦截「新物体是穿梭机、旧物体是工具物」这一种擦除，其他建筑照旧互相替换。
    /// </summary>
    [HarmonyPatch(typeof(GenSpawn), nameof(GenSpawn.SpawningWipes))]
    public static class Patch_ShuttleSpawnKeepsUtilities
    {
        public static void Postfix(BuildableDef newEntDef, BuildableDef oldEntDef, ref bool __result)
        {
            if (!__result)
            {
                return;
            }

            if (newEntDef is not ThingDef newDef || oldEntDef is not ThingDef oldDef)
            {
                return;
            }

            if (!ShuttleLandingObstruction.IsShuttle(newDef))
            {
                return;
            }

            if (ShuttleLandingObstruction.IsIgnoredUtilityDef(oldDef))
            {
                __result = false;
            }
        }
    }
}
