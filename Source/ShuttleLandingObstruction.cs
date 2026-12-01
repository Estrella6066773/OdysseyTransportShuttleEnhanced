using System;
using RimWorld;
using Verse;

namespace OdysseyTransportShuttleEnhanced
{
    /// <summary>
    /// 判断一格上的建筑是不是穿梭机落地时可以压过去、并且不能拆掉的工具物或地板造物。
    ///
    /// 维护说明 · 联动
    ///   Patch_ShuttleLandingCell 和 Patch_ShuttleSpawnKeepsUtilities 都调用本类。
    ///   选点放过这些建筑，生成时再禁止穿梭机把它们抹掉，两处用同一套名单。
    ///
    /// 维护说明 · 易错
    ///   挂壁只认 building.isAttachment。冷却器嵌在墙里，但不是挂壁，仍然挡住落点。
    ///   地板造物要同时满足：不是实体建筑、通行性是 Standable、海拔在电缆层、地板覆盖层或地板安置层。
    ///   原版地毯是地形，本来就不进这套建筑检查。落地灯是 PassThroughOnly 的实体建筑，仍然阻挡。
    ///   蒸汽间歇泉海拔是 Floor，而且 neverOverlapFloors，不在地板造物里。
    ///   VE 管道没有 isPowerConduit，靠类型全名里的 PipeSystem、Building_Pipe、PlaceWorker_Pipe 识别，不引用对方程序集。
    ///   不要用「CompResource」这个名字单独判断，重力舰的资源组件也会撞上。
    ///   蓝图和框架要先解开 entityDefToBuild，再套同一套规则。
    /// </summary>
    public static class ShuttleLandingObstruction
    {
        public static bool IsIgnoredUtility(Thing thing)
        {
            return thing != null && IsIgnoredUtilityDef(thing.def);
        }

        public static bool IsIgnoredUtilityDef(ThingDef def)
        {
            if (def == null)
            {
                return false;
            }

            if (def.entityDefToBuild is ThingDef built && built != def)
            {
                def = built;
            }

            BuildingProperties building = def.building;
            if (building == null)
            {
                return false;
            }

            if (building.isPowerConduit || building.isAttachment || IsFloorCovering(def))
            {
                return true;
            }

            return LooksLikePipeSystem(def);
        }

        /// <summary>
        /// 客运穿梭机，以及任何带 CompProperties_Shuttle 的船体（任务机、帝国装甲机等）。
        /// </summary>
        public static bool IsShuttle(ThingDef def)
        {
            if (def == null)
            {
                return false;
            }

            if (def.thingClass != null && typeof(Building_PassengerShuttle).IsAssignableFrom(def.thingClass))
            {
                return true;
            }

            return def.GetCompProperties<CompProperties_Shuttle>() != null;
        }

        /// <summary>
        /// 嵌地灯、建筑地毯这类铺在地上、人能站上去的造物。
        /// 实体建筑和只能挤过去的落地灯不在这里。
        /// </summary>
        private static bool IsFloorCovering(ThingDef def)
        {
            BuildingProperties building = def.building;
            if (building == null || building.isEdifice || def.passability != Traversability.Standable || def.neverOverlapFloors)
            {
                return false;
            }

            AltitudeLayer layer = def.altitudeLayer;
            return layer == AltitudeLayer.Conduits
                || layer == AltitudeLayer.FloorCoverings
                || layer == AltitudeLayer.FloorEmplacement;
        }

        private static bool LooksLikePipeSystem(ThingDef def)
        {
            if (TypeLooksLikePipe(def.thingClass))
            {
                return true;
            }

            if (def.placeWorkers != null)
            {
                for (int i = 0; i < def.placeWorkers.Count; i++)
                {
                    if (TypeLooksLikePipe(def.placeWorkers[i]))
                    {
                        return true;
                    }
                }
            }

            if (def.comps != null)
            {
                for (int i = 0; i < def.comps.Count; i++)
                {
                    CompProperties comp = def.comps[i];
                    if (comp != null && TypeLooksLikePipe(comp.GetType()))
                    {
                        return true;
                    }
                }
            }

            return false;
        }

        private static bool TypeLooksLikePipe(Type type)
        {
            if (type == null)
            {
                return false;
            }

            string fullName = type.FullName;
            if (!string.IsNullOrEmpty(fullName) && fullName.IndexOf("PipeSystem", StringComparison.Ordinal) >= 0)
            {
                return true;
            }

            string name = type.Name;
            if (string.IsNullOrEmpty(name))
            {
                return false;
            }

            return name.IndexOf("Building_Pipe", StringComparison.Ordinal) >= 0
                || name.IndexOf("PlaceWorker_Pipe", StringComparison.Ordinal) >= 0;
        }
    }
}
