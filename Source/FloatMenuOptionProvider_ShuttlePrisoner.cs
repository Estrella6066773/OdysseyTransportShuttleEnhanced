using System.Collections.Generic;
using RimWorld;
using Verse;
using Verse.AI;

namespace OdysseyTransportShuttleEnhanced
{
    /// <summary>
    /// 在原版俘虏、逮捕菜单旁边，增加把人送进某一艘玩家穿梭机的命令。
    ///
    /// 维护说明 · 联动
    ///   右键小人时，为本图每一艘玩家穿梭机加一条命令，工作是 OTS_CaptureToShuttle 或 OTS_ArrestToShuttle。
    ///   已经抱着人时，右键穿梭机只对这艘船给出命令，避免和小人菜单重复。
    ///   原版送去俘虏床的命令保留。本类不修改 FindBedFor。
    ///
    /// 维护说明 · 易错
    ///   俘虏只给倒地、且原版允许抱起的人。逮捕不给倒地有罪的人，那条走俘虏。
    ///   未征召时只有野人逮捕，和原版 FloatMenuOptionProvider_Arrest 一致。
    ///   载重不够或走不到穿梭机时，命令仍然显示，但点了没有效果。
    /// </summary>
    public class FloatMenuOptionProvider_ShuttlePrisoner : FloatMenuOptionProvider
    {
        protected override bool Drafted => true;

        protected override bool Undrafted => true;

        protected override bool Multiselect => false;

        protected override bool RequiresManipulation => true;

        public override IEnumerable<FloatMenuOption> GetOptionsFor(Pawn clickedPawn, FloatMenuContext context)
        {
            Pawn actor = context.FirstSelectedPawn;
            if (actor.IsCarryingPawn())
            {
                yield break;
            }

            bool capture = ShuttlePrisonerUtility.CanOfferCapture(actor, clickedPawn);
            bool arrest = !capture && ShuttlePrisonerUtility.CanOfferArrest(actor, clickedPawn);
            if (!capture && !arrest)
            {
                yield break;
            }

            if (!actor.CanReach(clickedPawn, PathEndMode.OnCell, Danger.Deadly))
            {
                yield break;
            }

            List<Thing> shuttles = ShuttlePrisonerUtility.PlayerShuttles(clickedPawn.Map, actor);
            for (int i = 0; i < shuttles.Count; i++)
            {
                yield return MakeOption(actor, clickedPawn, shuttles[i], capture);
            }
        }

        public override IEnumerable<FloatMenuOption> GetOptionsFor(Thing clickedThing, FloatMenuContext context)
        {
            Pawn actor = context.FirstSelectedPawn;
            if (!actor.IsCarryingPawn() || !ShuttlePrisonerUtility.IsPlayerShuttle(clickedThing))
            {
                yield break;
            }

            Pawn carried = actor.carryTracker.CarriedThing as Pawn;
            if (carried == null)
            {
                yield break;
            }

            bool capture = ShuttlePrisonerUtility.CanOfferCapture(actor, carried);
            bool arrest = !capture && ShuttlePrisonerUtility.CanOfferArrest(actor, carried);
            if (!capture && !arrest)
            {
                yield break;
            }

            yield return MakeOption(actor, carried, clickedThing, capture);
        }

        private static FloatMenuOption MakeOption(Pawn actor, Pawn victim, Thing shuttle, bool capture)
        {
            string label = capture
                ? "OTS.CaptureToShuttle".Translate(victim.LabelCap, shuttle.LabelShort)
                : "OTS.ArrestToShuttle".Translate(victim.LabelCap, victim.GetAcceptArrestChance(actor).ToStringPercent(), shuttle.LabelShort);

            if (!actor.CanReach(shuttle, PathEndMode.ClosestTouch, Danger.Deadly))
            {
                return new FloatMenuOption(label + ": " + "NoPath".Translate().CapitalizeFirst(), null);
            }

            if (!ShuttlePrisonerUtility.HasRoomFor(shuttle, victim))
            {
                return new FloatMenuOption(label + ": " + "OTS.ShuttleNoMass".Translate(), null);
            }

            FloatMenuOption option = new FloatMenuOption(label, delegate
            {
                shuttle.SetForbidden(false, warnOnFail: false);
                JobDef def = capture ? OTSDefOf.OTS_CaptureToShuttle : OTSDefOf.OTS_ArrestToShuttle;
                Job job = JobMaker.MakeJob(def, victim, shuttle);
                job.count = 1;
                job.playerForced = true;
                actor.jobs.TryTakeOrderedJob(job, JobTag.Misc);
                if (capture)
                {
                    WarnCaptureAngersFaction(victim);
                }
                else
                {
                    WarnArrestCreatesEnemies(actor, victim);
                }
            }, capture ? MenuOptionPriority.RescueOrCapture : MenuOptionPriority.High, null, victim);
            return FloatMenuUtility.DecoratePrioritizedTask(option, actor, capture ? (LocalTargetInfo)victim : shuttle);
        }

        private static void WarnCaptureAngersFaction(Pawn victim)
        {
            if (victim.Faction != null && victim.Faction != Faction.OfPlayer && !victim.Faction.Hidden && !victim.Faction.HostileTo(Faction.OfPlayer) && !victim.IsPrisonerOfColony)
            {
                Messages.Message("MessageCapturingWillAngerFaction".Translate(victim.Named("PAWN")).AdjustedFor(victim), victim, MessageTypeDefOf.CautionInput, historical: false);
            }
        }

        private static void WarnArrestCreatesEnemies(Pawn actor, Pawn victim)
        {
            if (victim.Faction != null && ((victim.Faction != Faction.OfPlayer && !victim.Faction.Hidden) || victim.IsQuestLodger()))
            {
                TutorUtility.DoModalDialogIfNotKnown(ConceptDefOf.ArrestingCreatesEnemies, victim.GetAcceptArrestChance(actor).ToStringPercent());
            }
        }
    }
}
