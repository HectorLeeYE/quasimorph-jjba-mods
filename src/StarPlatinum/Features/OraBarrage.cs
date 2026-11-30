using System;
using System.Reflection;
using HarmonyLib;
using MGSC;
using StarPlatinum.Fx;
using UnityEngine;

namespace StarPlatinum.Features
{
    /// <summary>
    /// ORA ORA ORA! After the player's melee attack lands, Star Platinum follows up with a
    /// flurry of extra hits on the same target.
    ///
    /// Target: Player.ProcessMeleeAttackOnEnemy(Creature enemy, out DamageHitInfo dmgHit,
    /// Creature.MeleeAttackInput input, BasePickupItem weapon). It performs the whole attack
    /// (roll, enemy.Injure, stun/knockback, sweep/cleave splash), so a postfix sees the final
    /// result in dmgHit and adds more hits through Creature.Injure, the game's normal damage path.
    /// </summary>
    internal static class OraBarrage
    {
        private const string TargetMethod = "ProcessMeleeAttackOnEnemy";

        private static bool _inBarrage;

        internal static bool TryPatch(Harmony harmony)
        {
            if (!Plugin.Config.BarrageEnabled)
            {
                return false;
            }

            try
            {
                MethodInfo target = FindTarget();
                if (target == null)
                {
                    Log.Warn("ORA barrage disabled: MGSC.Player." + TargetMethod + "(enemy, dmgHit, input, weapon) was not found. " +
                        "A game update probably changed it.");
                    return false;
                }

                harmony.Patch(target, postfix: new HarmonyMethod(typeof(OraBarrage), nameof(Postfix)));
                return true;
            }
            catch (Exception e)
            {
                Log.Error("ORA barrage disabled: patching failed", e);
                return false;
            }
        }

        /// <summary>Binds by parameter name, because the postfix reads them by name.</summary>
        private static MethodInfo FindTarget()
        {
            foreach (MethodInfo method in AccessTools.GetDeclaredMethods(typeof(Player)))
            {
                if (method.Name != TargetMethod)
                {
                    continue;
                }

                int matched = 0;
                foreach (ParameterInfo p in method.GetParameters())
                {
                    Type type = p.ParameterType.IsByRef ? p.ParameterType.GetElementType() : p.ParameterType;
                    if ((p.Name == "enemy" && typeof(Creature).IsAssignableFrom(type))
                        || (p.Name == "dmgHit" && type == typeof(DamageHitInfo))
                        || (p.Name == "input" && type == typeof(Creature.MeleeAttackInput))
                        || (p.Name == "weapon" && type == typeof(BasePickupItem)))
                    {
                        matched++;
                    }
                }

                if (matched == 4)
                {
                    return method;
                }
            }

            return null;
        }

        public static void Postfix(Player __instance, Creature enemy, DamageHitInfo dmgHit, Creature.MeleeAttackInput input, BasePickupItem weapon)
        {
            // Sweep/cleave call this method again for each splashed enemy (IsSplash); thrown
            // weapons also come through here (IsThrow). Only the punch itself gets the barrage.
            if (_inBarrage || input.IsSplash || input.IsThrow
                || __instance == null || enemy == null || dmgHit == null || dmgHit.wasMiss)
            {
                return;
            }

            try
            {
                RunBarrage(__instance, enemy, dmgHit, weapon);
            }
            catch (Exception e)
            {
                Log.ErrorOnce("ORA barrage", e);
            }
            finally
            {
                _inBarrage = false;
            }
        }

        private static void RunBarrage(Player player, Creature enemy, DamageHitInfo hit, BasePickupItem weapon)
        {
            ModConfig config = Plugin.Config;

            if (enemy.IsAlly(player))
            {
                return;
            }

            // Bare hands are an "implicit" weapon item, so usedWeapon alone isn't enough.
            bool unarmed = weapon == null || !hit.usedWeapon || weapon.IsImplicit;
            if (config.BarrageUnarmedOnly && !unarmed)
            {
                return;
            }

            if (config.BarrageChancePercent < 100f && UnityEngine.Random.value * 100f >= config.BarrageChancePercent)
            {
                return;
            }

            StandFx fx = StandFx.Ensure();

            if (!enemy.CreatureData.Health.Alive)
            {
                // The first punch already finished it: one triumphant ORA, no flurry.
                fx.Ora(enemy, 1);
                StandSounds.PlayBarrage(1);
                return;
            }

            int extraHits = unarmed ? config.BarrageExtraHitsUnarmed : config.BarrageExtraHitsWithWeapon;
            if (TimeStop.Active)
            {
                extraHits += config.BarrageBonusHitsDuringTimeStop;
            }

            if (extraHits <= 0)
            {
                return;
            }

            // dirtyDmg is the rolled damage before armor; finalDmg has had armor applied by Injure.
            int rawDamage = Math.Max(hit.dirtyDmg, hit.finalDmg);
            int perHit = Math.Max(1, Mathf.RoundToInt(rawDamage * config.BarrageDamagePercent / 100f));
            DungeonHudScreen hud = enemy.IsSeenByPlayer ? UI.Get<DungeonHudScreen>() : null;

            _inBarrage = true;
            int landed = 0;
            int total = 0;

            for (int i = 0; i < extraHits; i++)
            {
                if (!enemy.CreatureData.Health.Alive)
                {
                    break;
                }

                var extra = new DamageHitInfo();
                extra.Clone(hit);
                extra.wasMiss = false;
                extra.wasCrit = false;
                extra.wasStun = false;
                extra.wasImmune = false;
                extra.extraSkipAP = 0;
                extra.statusEffectId = null; // don't stack the weapon's status effect N times
                extra.dirtyDmg = perHit;
                extra.finalDmg = perHit;
                extra.damageDealer = player;

                // Our own flurry sound replaces N overlapping copies of the game's hit sound.
                enemy.Injure(extra, playSounds: false);

                landed++;
                total += extra.finalDmg;

                // The game's own floating damage numbers, one per punch.
                if (hud != null && (extra.finalDmg > 0 || extra.wasImmune))
                {
                    hud.AddFlyingDamage(enemy, extra.finalDmg, false, extra.wasWound ? extra.woundDmgType : string.Empty, extra.wasImmune);
                }
            }

            fx.Ora(enemy, landed + 1);
            StandSounds.PlayBarrage(landed + 1);

            if (landed > 0)
            {
                CombatLogText.Add("<color=#c9a0ff>Star Platinum:</color> <color=#ffd84a>" +
                    OraChant(landed + 1) + "</color> +" + landed + " hit" + (landed == 1 ? "" : "s") +
                    " (" + total + " dmg)");
            }
        }

        private static string OraChant(int count)
        {
            string ora = Plugin.Config.OraText;
            int shown = Mathf.Clamp(count, 1, 6);
            var parts = new string[shown];
            for (int i = 0; i < shown; i++)
            {
                parts[i] = ora;
            }

            return string.Join(" ", parts) + "!";
        }
    }
}
