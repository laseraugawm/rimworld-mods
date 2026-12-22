// Acheron's Blade and Coat - abilities.
//  Skill      : leap to the enemy, cut, leap back (afterimages). Damage = 6.5 x Arasaka stacks.
//  Technique  : her basic attack while she has a charge (AcheronTechnique); this button does it from 8 cells.
//  Ultimate   : needs 9 Arasaka. Draw, black hole, Rainblade x3, Stygian Resurge, sheathe.
using System.Collections.Generic;
using System.Linq;
using RimWorld;
using UnityEngine;
using Verse;

namespace AcheronMod
{
    public abstract class CompAbilityEffect_AcheronBase : CompAbilityEffect
    {
        public override bool Valid(LocalTargetInfo target, bool throwMessages = false)
        {
            Pawn p = target.Pawn;
            return p != null && !p.Dead && p != parent.pawn && base.Valid(target, throwMessages);
        }

        protected MapComponent_AcheronFX FX
        {
            get { return MapComponent_AcheronFX.For(parent.pawn.Map); }
        }

        protected static bool Alive(Pawn p)
        {
            return p != null && p.Spawned && !p.Dead;
        }
    }

    // =====================================================================
    // Skill
    // =====================================================================
    public class CompProperties_AcheronSkill : CompProperties_AbilityEffect
    {
        public float damagePerStack = 6.5f;
        public float armorPenetration = 0.6f;
        public int hitDelay = 8;
        public int returnDelay = 22;

        public CompProperties_AcheronSkill()
        {
            compClass = typeof(CompAbilityEffect_AcheronSkill);
        }
    }

    public class CompAbilityEffect_AcheronSkill : CompAbilityEffect_AcheronBase
    {
        public new CompProperties_AcheronSkill Props
        {
            get { return (CompProperties_AcheronSkill)props; }
        }

        public override void Apply(LocalTargetInfo target, LocalTargetInfo dest)
        {
            base.Apply(target, dest);
            Pawn caster = parent.pawn;
            Pawn victim = target.Pawn;
            Map map = caster.Map;
            MapComponent_AcheronFX fx = FX;
            if (victim == null || map == null || fx == null) return;

            AcheronUtility.EnsureDrawn(caster);
            IntVec3 home = caster.Position;
            Vector3 homePos = caster.DrawPos;
            int stacks = Mathf.Max(1, AcheronUtility.GetStacks(caster));
            float damage = Props.damagePerStack * stacks;
            float armorPen = Props.armorPenetration;

            // Leap in.
            IntVec3 landing = AcheronUtility.CellNextTo(victim, home, caster);
            if (!landing.IsValid) landing = home;
            AcheronUtility.Sound(AcheronDefOf.Acheron_Dash, home, map);
            AcheronUtility.Afterimages(map, homePos, landing.ToVector3Shifted(), 5);
            AcheronUtility.Teleport(caster, landing);

            // Cut.
            fx.Schedule(Props.hitDelay, delegate
            {
                if (!Alive(caster)) return;
                if (Alive(victim))
                {
                    Vector3 p = victim.DrawPos;
                    float a = AcheronUtility.Angle(caster.DrawPos, p);
                    AcheronUtility.SlashAt(map, p, a + 40f, 3f);
                    AcheronUtility.SlashAt(map, p, a - 40f, 3f);
                    AcheronUtility.Sound(AcheronDefOf.Acheron_Slash, victim.Position, map);
                    FleckMaker.ThrowLightningGlow(p, map, 2f);
                    fx.AddShock(p, 9f, 0.035f, 0.55f);
                    AcheronUtility.Strike(caster, victim, damage, armorPen);
                    AcheronUtility.AddStacks(caster, 1);
                }
            });

            // Leap back.
            fx.Schedule(Props.returnDelay, delegate
            {
                if (!Alive(caster)) return;
                IntVec3 back = home;
                if (!back.Standable(map) || (back.GetFirstPawn(map) != null && back.GetFirstPawn(map) != caster))
                {
                    back = caster.Position;
                }
                AcheronUtility.Sound(AcheronDefOf.Acheron_Dash, caster.Position, map);
                AcheronUtility.Afterimages(map, caster.DrawPos, back.ToVector3Shifted(), 5);
                AcheronUtility.Teleport(caster, back);
            });
        }
    }

    // =====================================================================
    // Technique
    // =====================================================================
    public class CompProperties_AcheronTechnique : CompProperties_AbilityEffect
    {
        // no longer used (the technique now runs on charges, AcheronTechnique); kept so older Defs still load cleanly
        public int usesPerDay, grayTicks, killDelay;
        public float killRadius;

        public CompProperties_AcheronTechnique()
        {
            compClass = typeof(CompAbilityEffect_AcheronTechnique);
        }
    }

    /// <summary>The technique from a distance: the same cut as her basic attack (AcheronTechnique), using a charge.</summary>
    public class CompAbilityEffect_AcheronTechnique : CompAbilityEffect_AcheronBase
    {
        public override bool GizmoDisabled(out string reason)
        {
            CompAcheronKatana comp = AcheronUtility.KatanaComp(parent.pawn);
            if (comp != null && comp.Charges <= 0)
            {
                reason = "Acheron_NoCharges".Translate();
                return true;
            }
            return base.GizmoDisabled(out reason);
        }

        public override string ExtraLabelMouseAttachment(LocalTargetInfo target)
        {
            CompAcheronKatana comp = AcheronUtility.KatanaComp(parent.pawn);
            return comp == null ? base.ExtraLabelMouseAttachment(target) : (string)"Acheron_ChargesLabel".Translate(comp.Charges, AcheronTechnique.MaxCharges);
        }

        public override void Apply(LocalTargetInfo target, LocalTargetInfo dest)
        {
            base.Apply(target, dest);
            if (target.Pawn != null) AcheronTechnique.Perform(parent.pawn, target.Pawn);
        }
    }

    // =====================================================================
    // Ultimate (self-cast)
    //  invulnerable -> grab the blade and spin (ring burst, warp) -> split circle
    //  -> the circle becomes a black hole -> blackout and slash -> the world shatters
    //  -> crimson space and a black hole -> it condenses -> explosion that erases the map
    // =====================================================================
    public class CompProperties_AcheronUltimate : CompProperties_AbilityEffect
    {
        public int requiredStacks = 9;
        public bool annihilateMap = true;      // false: only kills enemies on the map
        public bool spareColonists = false;    // true: your own colonists survive the explosion
        public TerrainDef wastelandTerrain;    // what is left of the ground (Gravel by default)

        public CompProperties_AcheronUltimate()
        {
            compClass = typeof(CompAbilityEffect_AcheronUltimate);
        }
    }

    public class CompAbilityEffect_AcheronUltimate : CompAbilityEffect_AcheronBase
    {
        public new CompProperties_AcheronUltimate Props
        {
            get { return (CompProperties_AcheronUltimate)props; }
        }

        public override bool Valid(LocalTargetInfo target, bool throwMessages = false)
        {
            return true;
        }

        public override bool GizmoDisabled(out string reason)
        {
            int have = AcheronUtility.GetStacks(parent.pawn);
            if (have < Props.requiredStacks)
            {
                reason = "Acheron_NeedStacks".Translate(have, Props.requiredStacks);
                return true;
            }
            return base.GizmoDisabled(out reason);
        }

        private const float DomeAt = AcheronUltimateCutIn.AfterEnd;   // starts under the cut-in's last white flash
        private static float DomeEnd { get { return AcheronShaders.BlastAvailable ? Mathf.Max(AcheronUltimateCutIn.Length, DomeAt + AcheronFinalBlast.Duration) : AcheronUltimateCutIn.Length; } }

        private static int T(float seconds)
        {
            return Mathf.RoundToInt(seconds * 60f);
        }

        public override void Apply(LocalTargetInfo target, LocalTargetInfo dest)
        {
            base.Apply(target, dest);
            Run(parent.pawn, Props.annihilateMap, Props.spareColonists, Props.wastelandTerrain, true);
        }

        /// <summary>The whole ultimate. lethal=false plays every effect without killing or erasing anything
        /// (used by the dev-mode "Play ultimate" action and the -acherontestult launch option).</summary>
        public static void Run(Pawn caster, bool annihilate, bool spare, TerrainDef wasteDef, bool lethal)
        {
            Map map = caster.Map;
            MapComponent_AcheronFX fx = MapComponent_AcheronFX.For(map);
            if (map == null || fx == null) return;
            // the prep stance: the world turns grey, the BGM starts and she draws the blade in the world;
            // the cut-in starts when it ends, so its first black hole lands as the BGM finishes
            if (lethal) AcheronUtility.ClearStacks(caster);
            AcheronUtility.SetInvulnerable(caster, true);
            if (Find.TickManager.CurTimeSpeed > TimeSpeed.Normal) Find.TickManager.CurTimeSpeed = TimeSpeed.Normal;
            int stun = T(AcheronPrep.Length + DomeEnd + 1f);
            foreach (Pawn p in map.mapPawns.AllPawnsSpawned.ToList())
            {
                if (p != caster && p.HostileTo(caster) && p.stances != null && p.stances.stunner != null)
                    p.stances.stunner.StunFor(stun, caster, false, false);
            }
            Messages.Message("Acheron_UltimateMessage".Translate(caster.LabelShort), new TargetInfo(caster.Position, map, false), MessageTypeDefOf.NeutralEvent, false);
            fx.StartPrep(caster, delegate { RunMain(caster, annihilate, spare, wasteDef, lethal); });
        }

        private static void RunMain(Pawn caster, bool annihilate, bool spare, TerrainDef wasteDef, bool lethal)
        {
            Map map = caster.Map;
            MapComponent_AcheronFX fx = MapComponent_AcheronFX.For(map);
            if (map == null || fx == null || !Alive(caster)) { if (caster != null) AcheronUtility.SetInvulnerable(caster, false); return; }
            TerrainDef waste = wasteDef ?? DefDatabase<TerrainDef>.GetNamedSilentFail("Gravel");
            Vector3 c = caster.DrawPos;

            // 0.0: untouchable. Time slows to normal speed, the world loses its color, enemies freeze.
            if (lethal) AcheronUtility.ClearStacks(caster);
            AcheronUtility.SetInvulnerable(caster, true);
            if (Find.TickManager.CurTimeSpeed > TimeSpeed.Normal) Find.TickManager.CurTimeSpeed = TimeSpeed.Normal;
            if (Find.CurrentMap == map) fx.PlayUltimate(caster);
            if (!fx.CameraFocused) fx.FocusCamera(c, 7f);                              // close on her: the intro shows her spinning in the world
            AcheronScreen.Grayscale(T(AcheronUltimateCutIn.ShatterAt), map);
            AcheronUtility.UltSound(AcheronDefOf.Acheron_UltStart, caster.Position, map);
            foreach (Pawn p in map.mapPawns.AllPawnsSpawned.ToList())
            {
                if (p != caster && p.HostileTo(caster) && p.stances != null && p.stances.stunner != null)
                {
                    p.stances.stunner.StunFor(T(DomeEnd + 1f), caster, false, false);
                }
            }
            CompAcheronKatana katana = AcheronUtility.KatanaComp(caster);
            if (katana != null) katana.DrawBlade(caster);

            // 0.05-0.6: one full spin, a slash at every quarter turn
            for (int i = 0; i < 4; i++)
            {
                int n = i;
                fx.Schedule(T(0.05f + n * 0.13f), delegate
                {
                    if (!Alive(caster)) return;
                    AcheronUtility.SlashAt(map, caster.DrawPos, n * 90f + 45f, 4.5f);
                    if (n % 2 == 0) AcheronUtility.UltSound(AcheronDefOf.Acheron_Slash, caster.Position, map);
                });
            }
            fx.Schedule(T(0.3f), delegate
            {
                AcheronUtility.Fleck(map, c, AcheronDefOf.Acheron_FleckBlackHoleRing, 14f, 0f, 120f);
                Find.CameraDriver.shaker.DoShake(1.2f);
            });

            // 1.4: energy gathers (lightning strikes around her)
            fx.Schedule(T(1.4f), delegate
            {
                AcheronUtility.UltSound(AcheronDefOf.Acheron_UltCondense, caster.Position, map);
                for (int i = 0; i < 8; i++)
                {
                    Vector3 off = new Vector3(Rand.Range(-5f, 5f), 0f, Rand.Range(-5f, 5f));
                    AcheronUtility.Fleck(map, c + off, AcheronDefOf.Acheron_FleckPillar, Rand.Range(1f, 2f), Rand.Range(-30f, 30f), 0f);
                }
            });

            // the slash
            fx.Schedule(T(AcheronUltimateCutIn.SlashAt), delegate
            {
                AcheronUtility.UltSound(AcheronDefOf.Acheron_Draw, caster.Position, map);
                AcheronUtility.UltSound(AcheronDefOf.Acheron_Slash, caster.Position, map);
                AcheronUtility.SpaceTear(map, c, 40f, 12f);
                Find.CameraDriver.shaker.DoShake(2f);
            });

            // whiteout after the swing
            fx.Schedule(T(AcheronUltimateCutIn.WhiteAt), delegate
            {
                AcheronUtility.UltSound(AcheronDefOf.Acheron_Technique, caster.Position, map);
                Find.CameraDriver.shaker.DoShake(2.5f);
            });

            // the cut bursts into crystal, then the big burst
            fx.Schedule(T(AcheronUltimateCutIn.SplitAt), delegate
            {
                AcheronUtility.UltSound(AcheronDefOf.Acheron_UltShatter, caster.Position, map);
            });
            fx.Schedule(T(AcheronUltimateCutIn.ShatterAt), delegate
            {
                AcheronUtility.UltSound(AcheronDefOf.Acheron_UltBurst, caster.Position, map);
                Find.CameraDriver.shaker.DoShake(3f);
            });

            // the ring forms: the black hole opens, then energy pours into it
            fx.Schedule(T(AcheronUltimateCutIn.CondenseAt), delegate
            {
                AcheronUtility.UltSound(AcheronDefOf.Acheron_UltBlackHole, caster.Position, map);
            });
            fx.Schedule(T(AcheronUltimateCutIn.ConvergeAt), delegate
            {
                AcheronUtility.UltSound(AcheronDefOf.Acheron_UltCondense, caster.Position, map);
            });

            // 5.9: explosion
            fx.Schedule(T(AcheronUltimateCutIn.ExplodeAt), delegate
            {
                AcheronUtility.UltSound(AcheronDefOf.Acheron_UltExplode, caster.Position, map);
                AcheronUtility.UltSound(AcheronDefOf.Acheron_UltBurst, caster.Position, map);
                Find.CameraDriver.shaker.DoShake(4f);
            });

            // hidden behind the cut-in: bring the camera in close on her, so the dome fills the view like the reference
            fx.Schedule(T(DomeAt - 0.5f), delegate
            {
                if (AcheronShaders.FxAvailable) fx.FocusCamera(c, 18f);
            });

            // as the cut-in fades out of white: the dome burst plays in the world where she stands
            fx.Schedule(T(DomeAt), delegate
            {
                // the dome is now part of the full-screen sequence: out of its white burst comes the final blast
                AcheronFinalBlast blast = AcheronShaders.BlastAvailable ? fx.AddFinalBlast(c) : null;
                if (blast == null) fx.AddShock(c, 70f, 0.06f, 1.8f);
                float radius = blast != null ? blast.FinalRadius : AcheronFinalBlast.FinalRadiusFor(map, 18f);
                float strikeIn = blast != null ? AcheronFinalBlast.FullAt : 0.3f;
                // the circle is emptied bit by bit under the fireball (AcheronErase)
                AcheronErase erase = null;
                if (lethal && Alive(caster))
                {
                    float began = Time.realtimeSinceStartup;
                    System.Func<float> clock = delegate { return Time.realtimeSinceStartup - began; };
                    if (blast != null) clock = delegate { return blast.Time_; };
                    erase = new AcheronErase(caster, map, c, radius, annihilate, spare, waste, clock, strikeIn, blast != null ? AcheronFinalBlast.CoverFrom : 0f, blast != null ? AcheronFinalBlast.ClearAt : 0f);
                }
                // when the fireball is at its full size: inside it everything dies, outside the damage falls off
                fx.Schedule(T(strikeIn), delegate
                {
                    if (erase != null) erase.Strike();
                });
            });

            // done; sheathe with a click
            fx.Schedule(T(DomeEnd), delegate
            {
                fx.RestoreCamera();
                AcheronUtility.SetInvulnerable(caster, false);
                if (!Alive(caster)) return;
                CompAcheronKatana k = AcheronUtility.KatanaComp(caster);
                if (k != null) k.SheatheBlade(caster);
            });
        }
    }
}
