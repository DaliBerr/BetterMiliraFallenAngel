using System;
using System.Collections.Generic;
using HarmonyLib;
using RimWorld;
using RimWorld.QuestGen;
using Verse;

namespace BetterFallenAngel
{
    public enum FactionFilter { Any, Player, MiliraFaction }


    public class Hediff_Hidden : HediffWithComps
    {
        public override bool Visible => false;
        public override string LabelBase => string.Empty;
        public override string LabelInBrackets => null;
        public override string TipStringExtra => string.Empty;
    }
    public class HediffCompProperties_FriendlyProximityTrigger : HediffCompProperties
    {
        public float radius = 8f;
        public int tickInterval = 60;
        public bool oneShot = true;
        public int cooldownTicks = 0;
        public FactionFilter factionFilter = FactionFilter.Player;

        // 触发效果（可选项）
        public HediffDef applyHediffDef;
        public string sendSignalTagA = "Accept";         // 用于 Quest/其他监听：Signal 参数里会带 SUBJECT=目标pawn, SOURCE=堕天使
        public string sendSignalTagB = "Reject";        // 用于 Quest/其他监听：Signal 参数里会带 SUBJECT=目标pawn, SOURCE=堕天使

        public string AcceptLabelKey;
        public string AcceptTextKey;
        public string RejectLabelKey;
        public string RejectTextKey;

        public HediffCompProperties_FriendlyProximityTrigger()
        {
            this.compClass = typeof(HediffComp_FriendlyProximityTrigger);
        }
    }
    public class HediffComp_FriendlyProximityTrigger : HediffComp
    {
        private HediffCompProperties_FriendlyProximityTrigger Props => (HediffCompProperties_FriendlyProximityTrigger)props;

        private int lastTick;
        private int cooldownUntil;
        private HashSet<int> affectedPawnIds = new HashSet<int>();
        private Dialog_MessageBox pendingChoice;

        public override void CompExposeData()
        {
            Scribe_Values.Look(ref lastTick, "lastTick", 0);
            Scribe_Values.Look(ref cooldownUntil, "cooldownUntil", 0);
            Scribe_Collections.Look(ref affectedPawnIds, "affectedPawnIds", LookMode.Value);
            if (affectedPawnIds == null)
            {
                affectedPawnIds = new HashSet<int>();
            }
        }

        public override void CompPostTick(ref float severityAdjustment)
        {
            CheckProximity();
        }

        public override void CompPostTickInterval(ref float severityAdjustment, int delta)
        {
            CheckProximity();
        }

        private void CheckProximity()
        {
            var pawn = parent.pawn;
            if (pawn == null || pawn.Dead || !pawn.Spawned) return;
            if (pendingChoice != null && Find.WindowStack.IsOpen(pendingChoice)) return;

            int cur = Find.TickManager.TicksGame;
            if (cur - lastTick < Props.tickInterval) return;
            lastTick = cur;

            if (cur < cooldownUntil) return;

            // 获取候选目标
            var candidates = GetCandidates(pawn);
            if (candidates == null || candidates.Count == 0) return;

            float r2 = Props.radius * Props.radius;
            foreach (var p in candidates)
            {
                if (p == null || p == pawn || p.Dead || !p.Spawned) continue;
                if ((p.Position - pawn.Position).LengthHorizontalSquared > r2) continue;

                if (!affectedPawnIds.Contains(p.thingIDNumber))
                {
                    ApplyEffects(pawn, p);
                    return;
                }
            }
        }

        private List<Pawn> GetCandidates(Pawn self)
        {
            var mapPawns = self.Map.mapPawns;
            return mapPawns.SpawnedPawnsInFaction(Faction.OfPlayer);
        }

        private void ApplyEffects(Pawn sourceFallenAngel, Pawn target)
        {
            pendingChoice = CoreUtilities.FallenAngelQuestPopup("Milira_FallenAngel_Action_Desc".Translate(target.LabelShortCap),
                A: () =>
                {
                    if (!StartFallenAngelQuest(sourceFallenAngel, target))
                    {
                        Messages.Message("[BetterMiliraFallenAngel] Failed to start Fallen Angel quest.", MessageTypeDefOf.RejectInput, false);
                        return;
                    }
                    FinishChoice(sourceFallenAngel, target, Props.sendSignalTagA);

                    var label = !string.IsNullOrEmpty(Props.AcceptLabelKey) ? Props.AcceptLabelKey.Translate() : "Milira_FallenAngel_Action_A".Translate();
                    var text = !string.IsNullOrEmpty(Props.AcceptTextKey) ? Props.AcceptTextKey.Translate(target.Named("PAWN"), sourceFallenAngel.Named("SOURCE")) : "Milira_FallenAngel_Action_A_Desc".Translate(target.LabelShortCap);
                    Find.LetterStack.ReceiveLetter(label, text, LetterDefOf.PositiveEvent, new LookTargets(target, sourceFallenAngel));


                },
                B: () =>
                {
                    if (!CoreUtilities.TryStartRejectQuest(sourceFallenAngel))
                    {
                        Messages.Message("[BetterMiliraFallenAngel] Failed to start Milira church quest.", MessageTypeDefOf.RejectInput, false);
                        return;
                    }
                    FinishChoice(sourceFallenAngel, target, Props.sendSignalTagB);
                    var label = !string.IsNullOrEmpty(Props.RejectLabelKey) ? Props.RejectLabelKey.Translate() : "Milira_FallenAngel_Action_B".Translate();
                    var text = !string.IsNullOrEmpty(Props.RejectTextKey) ? Props.RejectTextKey.Translate(target.Named("PAWN"), sourceFallenAngel.Named("SOURCE")) : "Milira_FallenAngel_Action_B_Desc".Translate(target.LabelShortCap);
                    Find.LetterStack.ReceiveLetter(label, text, LetterDefOf.NegativeEvent, new LookTargets(target, sourceFallenAngel));
                },
                title: "BetterFallenAngel".Translate()
            );

        }


        private void FinishChoice(Pawn angel, Pawn subject, string signalTag)
        {
            affectedPawnIds.Add(subject.thingIDNumber);
            cooldownUntil = Find.TickManager.TicksGame + Props.cooldownTicks;
            if (Props.applyHediffDef != null && !subject.health.hediffSet.HasHediff(Props.applyHediffDef))
                subject.health.AddHediff(Props.applyHediffDef);
            if (Props.oneShot) angel.health.RemoveHediff(parent);

            if (signalTag.NullOrEmpty()) return;
            var signal = new Signal(signalTag);
            signal.args.Add("SUBJECT", subject);
            signal.args.Add("SOURCE", angel);
            Find.SignalManager.SendSignal(signal);
        }

        private static bool StartFallenAngelQuest(Pawn fallenAngel, Pawn subject)
        {
            var def = DefDatabase<QuestScriptDef>.GetNamedSilentFail(FallenAngelRewards.QuestDefName);
            WorldComponent_BFA component = WorldComponent_BFA.Instance;
            Map map = fallenAngel?.Map;
            if (def == null || component == null || component.QuestActive || map == null || fallenAngel.Dead) return false;

            var slate = new Slate();
            slate.Set("fallenAngel", fallenAngel);
            slate.Set("subject", subject);
            slate.Set("map", map);
            slate.Set("points", StorytellerUtility.DefaultThreatPointsNow(map)); // 给战斗事件用
            slate.Set("playerFaction", Faction.OfPlayer);

            Quest quest = QuestGen.Generate(def, slate);
            if (quest == null || !quest.PartsListForReading.Exists(part => part is QuestPart_JoinPlayer)) return false;

            CoreUtilities.ClaimAngelForBfa(fallenAngel);
            component.RegisterQuest(quest);
            CoreUtilities.UnlockGoodWill(ExtendBool.True);
            Find.QuestManager.Add(quest);
            if (quest.State == QuestState.NotYetAccepted) quest.Accept(subject);
            return true;
        }

    }
}
