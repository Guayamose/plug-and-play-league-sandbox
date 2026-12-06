// Riot patch 4.20: one Smite every 90s; Chilling Smite deals 28-164
// true damage and slows 50% for 2s. The charge system came later.
using System;
using GameServerCore.Enums;
using static LeagueSandbox.GameServer.API.ApiFunctionManager;
using LeagueSandbox.GameServer.Scripting.CSharp;
using System.Numerics;
using GameServerCore.Scripting.CSharp;
using LeagueSandbox.GameServer.GameObjects.AttackableUnits;
using LeagueSandbox.GameServer.GameObjects.AttackableUnits.AI;
using LeagueSandbox.GameServer.GameObjects.SpellNS;
using LeagueSandbox.GameServer.GameObjects;

namespace Spells
{
    public class SummonerSmite : ISpellScript, ISpellCastValidator
    {
        public SpellScriptMetadata ScriptMetadata { get; private set; } = new SpellScriptMetadata()
        {
            CooldownIsAffectedByCDR = false,
        };

        public void OnActivate(ObjAIBase owner, Spell spell)
        {
            // Inventory gates the optional champion target. Never replace this
            // spell on purchase, upgrade or sale: cooldown must survive them.
            spell.SpellData.Flags |= SpellDataFlags.AffectHeroes;
            spell.SpellData.MaxAmmo = 1;
            for (var i = 0; i < spell.SpellData.Cooldown.Length; i++) spell.SpellData.Cooldown[i] = 90f;
        }

        public bool CanCast(Spell spell, AttackableUnit target, Vector2 start, Vector2 end)
        {
            var owner = spell.CastInfo.Owner;
            if (owner.IsDead || target == null || target.IsDead || target.Team == owner.Team) return false;
            if (target is Champion) return JungleItems420.Rules.HasBlue(owner);
            // Riot 4.20.1 restricts jungle targets to large/epic monsters.
            if (target is Monster monster) return (monster.CharData.UnitTags & (UnitTag.Monster_Large | UnitTag.Monster_Epic)) != 0;
            return target is Minion minion && !minion.IsWard;
        }

        public void OnSpellPreCast(ObjAIBase owner, Spell spell, AttackableUnit target, Vector2 start, Vector2 end)
        {
            if (!CanCast(spell, target, start, end)) return;
            AddParticleTarget(owner, target, "Global_SS_Smite", target);
            var level = Math.Clamp((int)owner.Stats.Level, 1, 18);
            if (target is Champion)
            {
                target.TakeDamage(owner, 20f + 8f * level, DamageType.DAMAGE_TYPE_TRUE, DamageSource.DAMAGE_SOURCE_SPELL, false);
                if (!target.IsDead) AddBuff("Jungle420ChillingSmite", 2f, 1, spell, target, owner);
                return;
            }
            var damage = new float[] {390, 410, 430, 450, 480, 510, 540, 570, 600, 640, 680, 720,
                760, 800, 850, 900, 950, 1000}[level - 1];
            // Harvest is a cast reward, including a nonlethal cast, and must
            // happen before a lethal Smite dispatches ordinary kill rewards.
            JungleSmite420.Rewards.Harvest(owner, spell, target);
            target.TakeDamage(owner, damage, DamageType.DAMAGE_TYPE_TRUE, DamageSource.DAMAGE_SOURCE_SPELL, false);
        }
    }
}

