using RimWorld;
using Verse;

namespace OdysseyTransportShuttleEnhanced
{
    /// <summary>
    /// 护卫模式 + 绑定飞船时，让工作机械族在飞船指挥圈内照常接活。
    ///
    /// 联动关系：Patch_EscortWorkNearShip 在 ThinkNode_ConditionalWorkMode（Work）上放行，
    /// 使思维树走进原版工作分支；同时在 JobGiver_Work 扫描期间打开本类的约束开关，
    /// ForbidUtility.IsForbidden(格子) 把圈外格子当成禁止，工作扫描就不会选圈外目标。
    /// 扫描结束后关掉开关，护卫分支仍可跟去圈外跟随机械师。
    /// 飞船名单与半径仍由 Hediff_MechanitorShuttleLink.Covers 提供，与征召指挥圈一致。
    ///
    /// 注意：只对 IsWorkMech 生效；战斗机械族护卫时仍只跟随与防卫。
    /// 机械族必须身在圈内才会进入工作分支，避免人在远处却跑回飞船接活。
    /// IsConstraining 用深度计数，防止 JobGiver_Work 重入时提前 End 掉约束。
    /// </summary>
    public static class ShuttleEscortWork
    {
        private static int constrainDepth;

        public static bool IsConstraining => constrainDepth > 0;

        public static bool ShouldWorkNearShip(Pawn pawn)
        {
            if (!ModsConfig.BiotechActive || pawn == null || !pawn.Spawned)
            {
                return false;
            }

            if (!pawn.RaceProps.IsMechanoid || !pawn.RaceProps.IsWorkMech || pawn.Faction != Faction.OfPlayer)
            {
                return false;
            }

            if (MechWorkModeDefOf.Escort == null)
            {
                return false;
            }

            Pawn overseer = pawn.GetOverseer();
            if (overseer?.mechanitor == null)
            {
                return false;
            }

            MechanitorControlGroup group = overseer.mechanitor.GetControlGroup(pawn);
            if (group == null || group.WorkMode != MechWorkModeDefOf.Escort)
            {
                return false;
            }

            Hediff_MechanitorShuttleLink link = Hediff_MechanitorShuttleLink.Of(overseer);
            return link != null && link.Covers(pawn.Map, pawn.Position);
        }

        public static bool TryBegin(Pawn pawn)
        {
            if (!ShouldWorkNearShip(pawn))
            {
                return false;
            }

            constrainDepth++;
            return true;
        }

        public static void End()
        {
            if (constrainDepth > 0)
            {
                constrainDepth--;
            }
        }

        public static bool CellInShipRange(Pawn pawn, IntVec3 cell)
        {
            if (pawn == null)
            {
                return false;
            }

            Pawn overseer = pawn.GetOverseer();
            Hediff_MechanitorShuttleLink link = Hediff_MechanitorShuttleLink.Of(overseer);
            return link != null && link.Covers(pawn.Map, cell);
        }
    }
}
