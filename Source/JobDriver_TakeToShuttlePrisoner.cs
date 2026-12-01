using System.Collections.Generic;
using RimWorld;
using Verse;
using Verse.AI;
using Verse.AI.Group;

namespace OdysseyTransportShuttleEnhanced
{
    /// <summary>
    /// 把一名小人抱到玩家穿梭机里，装进货舱后再记成殖民地俘虏。
    ///
    /// 维护说明 · 联动
    ///   OTS_CaptureToShuttle 与 OTS_ArrestToShuttle 共用本驱动。菜单在 FloatMenuOptionProvider_ShuttlePrisoner。
    ///   目标 A 是小人，目标 B 是穿梭机。装舱调用 ShuttlePrisonerUtility.TryLoadPrisoner。
    ///   逮捕是否接受沿用 Pawn.CheckAcceptArrest，拒绝时工作结束，不会装舱，也不会调用 CapturedBy。
    ///
    /// 维护说明 · 易错
    ///   不要把穿梭机当成 Building_Bed 塞进原版 JobDriver_TakeToBed，那个驱动会强制转换并塞进床位。
    ///   dropThingBeforeJob 必须是 false，否则已经抱着的人在下达命令时会被放下。
    ///   CapturedBy 只在装舱成功之后调用。逮捕拒绝发生在抱起之前。
    /// </summary>
    public class JobDriver_TakeToShuttlePrisoner : JobDriver
    {
        private Pawn Takee => (Pawn)job.GetTarget(TargetIndex.A).Thing;

        private Thing Shuttle => job.GetTarget(TargetIndex.B).Thing;

        private bool IsArrest => job.def == OTSDefOf.OTS_ArrestToShuttle;

        public override bool TryMakePreToilReservations(bool errorOnFailed)
        {
            Takee.ClearAllReservations();
            if (!pawn.Reserve(Takee, job, 1, -1, null, errorOnFailed))
            {
                return false;
            }

            return pawn.Reserve(Shuttle, job, 10, 1, null, errorOnFailed);
        }

        protected override IEnumerable<Toil> MakeNewToils()
        {
            this.FailOnDestroyedOrNull(TargetIndex.A);
            this.FailOnDestroyedOrNull(TargetIndex.B);
            this.FailOn(() => !ShuttlePrisonerUtility.IsPlayerShuttle(Shuttle));
            this.FailOn(() => !IsArrest && !Takee.Downed);
            this.FailOn(() => IsArrest && !Takee.CanBeArrestedBy(pawn));
            this.FailOnForbidden(TargetIndex.B);

            Toil arrestOrSkip = ToilMaker.MakeToil("ArrestOrSkip");
            arrestOrSkip.initAction = delegate
            {
                if (!IsArrest)
                {
                    return;
                }

                Pawn victim = (Pawn)job.targetA.Thing;
                victim.GetLord()?.Notify_PawnAttemptArrested(victim);
                GenClamor.DoClamor(victim, 10f, ClamorDefOf.Harm);
                if (!victim.IsPrisoner && !victim.IsSlave)
                {
                    bool questLodger = victim.IsQuestLodger();
                    Faction homeFaction = victim.HomeFaction;
                    QuestUtility.SendQuestTargetSignals(victim.questTags, "Arrested", victim.Named("SUBJECT"));
                    if (victim.Faction != null)
                    {
                        QuestUtility.SendQuestTargetSignals(victim.Faction.questTags, "FactionMemberArrested", victim.Faction.Named("FACTION"));
                    }

                    if (questLodger)
                    {
                        victim.SetFaction(homeFaction);
                    }
                }

                if (!victim.CheckAcceptArrest(pawn))
                {
                    pawn.jobs.EndCurrentJob(JobCondition.Incompletable);
                }
            };

            Toil goToShuttle = Toils_Goto.GotoThing(TargetIndex.B, PathEndMode.ClosestTouch);
            goToShuttle.FailOn(() => !pawn.IsCarryingPawn(Takee));

            yield return Toils_Jump.JumpIf(arrestOrSkip, () => pawn.IsCarryingPawn(Takee));
            yield return Toils_Goto.GotoThing(TargetIndex.A, PathEndMode.ClosestTouch)
                .FailOnSomeonePhysicallyInteracting(TargetIndex.A);
            yield return arrestOrSkip;
            yield return Toils_Jump.JumpIf(goToShuttle, () => pawn.IsCarryingPawn(Takee));
            yield return Toils_Haul.StartCarryThing(TargetIndex.A);
            yield return goToShuttle;
            yield return Toils_General.Do(LoadPrisoner);
        }

        private void LoadPrisoner()
        {
            Pawn victim = Takee;
            Thing shuttle = Shuttle;
            if (!ShuttlePrisonerUtility.TryLoadPrisoner(pawn, victim, shuttle))
            {
                Messages.Message("OTS.ShuttleNoMass".Translate(), shuttle, MessageTypeDefOf.RejectInput, historical: false);
                pawn.jobs.EndCurrentJob(JobCondition.Incompletable);
                return;
            }

            if (victim.guest.Released)
            {
                victim.guest.Released = false;
                victim.guest.SetExclusiveInteraction(PrisonerInteractionModeDefOf.MaintainOnly);
                GenGuest.RemoveHealthyPrisonerReleasedThoughts(victim);
            }

            if (!victim.IsPrisonerOfColony)
            {
                victim.guest.CapturedBy(Faction.OfPlayer, pawn);
            }

            if (victim.playerSettings == null)
            {
                victim.playerSettings = new Pawn_PlayerSettings(victim);
            }
        }
    }
}
