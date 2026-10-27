using HarmonyLib;
using RimWorld;
using Verse;
using Verse.AI;

namespace OdysseyTransportShuttleEnhanced
{
    /// <summary>
    /// 护卫模式下，绑定飞船指挥圈内的工作机械族照常工作。
    ///
    /// 联动关系：Satisfied 后缀让 Work 条件在护卫+圈内时也为真，思维树先走工作分支。
    /// JobGiver_Work 前后缀打开 ShuttleEscortWork 约束；IsForbidden 后缀在约束期间把圈外格子判为禁止，
    /// 这样原版扫描逻辑不会接到圈外活。Thing.IsForbidden 最终也问格子，不必再打一层。
    ///
    /// 注意：不可长期改写 IsForbidden，否则护卫跟随会被圈外禁止卡住；约束只包住 JobGiver_Work。
    /// </summary>
    [HarmonyPatch(typeof(ThinkNode_ConditionalWorkMode), "Satisfied")]
    public static class Patch_ConditionalWorkMode_EscortNearShip
    {
        public static void Postfix(ThinkNode_ConditionalWorkMode __instance, Pawn pawn, ref bool __result)
        {
            if (__result)
            {
                return;
            }

            if (__instance.workMode != MechWorkModeDefOf.Work)
            {
                return;
            }

            if (ShuttleEscortWork.ShouldWorkNearShip(pawn))
            {
                __result = true;
            }
        }
    }

    [HarmonyPatch(typeof(JobGiver_Work), nameof(JobGiver_Work.TryIssueJobPackage))]
    public static class Patch_JobGiver_Work_ShuttleRange
    {
        public static void Prefix(Pawn pawn, ref bool __state)
        {
            __state = ShuttleEscortWork.TryBegin(pawn);
        }

        public static void Postfix(bool __state)
        {
            if (__state)
            {
                ShuttleEscortWork.End();
            }
        }
    }

    [HarmonyPatch(typeof(ForbidUtility), nameof(ForbidUtility.IsForbidden), typeof(IntVec3), typeof(Pawn))]
    public static class Patch_IsForbidden_ShuttleWorkRange
    {
        public static void Postfix(IntVec3 c, Pawn pawn, ref bool __result)
        {
            if (__result || !ShuttleEscortWork.IsConstraining)
            {
                return;
            }

            if (!ShuttleEscortWork.CellInShipRange(pawn, c))
            {
                __result = true;
            }
        }
    }
}
