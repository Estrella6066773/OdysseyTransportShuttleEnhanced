using System.Collections.Generic;
using RimWorld;
using Verse;
using Verse.AI;

namespace OdysseyTransportShuttleEnhanced
{
    /// <summary>
    /// 找出玩家自己的穿梭机，并判断货舱还能不能再装下一名俘虏。
    ///
    /// 维护说明 · 联动
    ///   FloatMenuOptionProvider_ShuttlePrisoner 用本类列出目标和菜单文案。
    ///   JobDriver_TakeToShuttlePrisoner 用 TryLoadPrisoner 把人从搬运者手里转入穿梭机货舱。
    ///   只认 CompShuttle.IsPlayerShuttle。任务穿梭机和许可穿梭机不在名单里。
    ///
    /// 维护说明 · 易错
    ///   载重用货舱已用质量加上这名小人的质量，超过 MassCapacity 就拒绝。
    ///   质量只挡住菜单和装载，货舱本身的 CanAcceptAnyOf 不看载重。
    ///   倒地俘虏看 CanBeCaptured，并且人还在地上时还要能按原版救援规则抱起来。已经抱在手里时只要求倒地。
    ///   逮捕沿用原版 CanBeArrestedBy。倒地且有罪的人走俘虏，不走逮捕。
    /// </summary>
    public static class ShuttlePrisonerUtility
    {
        public static List<Thing> PlayerShuttles(Map map, Pawn near)
        {
            List<Thing> list = new List<Thing>();
            if (map == null)
            {
                return list;
            }

            List<Building> buildings = map.listerBuildings.allBuildingsColonist;
            for (int i = 0; i < buildings.Count; i++)
            {
                Building building = buildings[i];
                CompShuttle shuttle = building.TryGetComp<CompShuttle>();
                if (shuttle != null && shuttle.IsPlayerShuttle && building.Spawned)
                {
                    list.Add(building);
                }
            }

            if (near != null)
            {
                list.Sort((a, b) => a.Position.DistanceToSquared(near.Position).CompareTo(b.Position.DistanceToSquared(near.Position)));
            }

            return list;
        }

        public static bool IsPlayerShuttle(Thing thing)
        {
            CompShuttle shuttle = thing?.TryGetComp<CompShuttle>();
            return shuttle != null && shuttle.IsPlayerShuttle && thing.Spawned;
        }

        public static bool CanOfferCapture(Pawn actor, Pawn victim)
        {
            if (actor == null || victim == null || !victim.CanBeCaptured())
            {
                return false;
            }

            if (actor.carryTracker?.CarriedThing == victim)
            {
                return victim.Downed;
            }

            return HealthAIUtility.CanRescueNow(actor, victim, forced: true);
        }

        public static bool CanOfferArrest(Pawn actor, Pawn victim)
        {
            if (actor == null || victim == null || !victim.CanBeArrestedBy(actor))
            {
                return false;
            }

            if (victim.Downed && victim.guilt.IsGuilty)
            {
                return false;
            }

            if (!actor.Drafted && (!victim.IsWildMan() || victim.IsPrisonerOfColony))
            {
                return false;
            }

            if (actor.InSameExtraFaction(victim, ExtraFactionType.HomeFaction) || actor.InSameExtraFaction(victim, ExtraFactionType.MiniFaction))
            {
                return false;
            }

            if (actor.carryTracker?.CarriedThing == victim)
            {
                return true;
            }

            return actor.CanReach(victim, PathEndMode.OnCell, Danger.Deadly);
        }

        public static bool HasRoomFor(Thing shuttle, Pawn victim)
        {
            CompTransporter transporter = shuttle?.TryGetComp<CompTransporter>();
            if (transporter?.innerContainer == null || victim == null)
            {
                return false;
            }

            if (!transporter.innerContainer.CanAcceptAnyOf(victim))
            {
                return false;
            }

            float added = victim.GetStatValue(StatDefOf.Mass);
            return transporter.MassUsage + added <= transporter.MassCapacity;
        }

        public static bool TryLoadPrisoner(Pawn carrier, Pawn victim, Thing shuttle)
        {
            CompTransporter transporter = shuttle?.TryGetComp<CompTransporter>();
            if (carrier == null || victim == null || transporter?.innerContainer == null)
            {
                return false;
            }

            if (!HasRoomFor(shuttle, victim))
            {
                return false;
            }

            if (carrier.carryTracker?.CarriedThing == victim)
            {
                return carrier.carryTracker.innerContainer.TryTransferToContainer(victim, transporter.innerContainer);
            }

            return transporter.innerContainer.TryAddOrTransfer(victim);
        }
    }
}
