using GameServerCore.Enums;
using GameServerCore.Scripting.CSharp;
using LeagueSandbox.GameServer.API;
using LeagueSandbox.GameServer.GameObjects;
using            GameServerLib.GameObjects.AttackableUnits;
using LeagueSandbox.GameServer.GameObjects.AttackableUnits;
using LeagueSandbox.GameServer.GameObjects.AttackableUnits.AI;
using LeagueSandbox.GameServer.GameObjects.AttackableUnits.Buildings;
using LeagueSandbox.GameServer.GameObjects.SpellNS;
using LeagueSandbox.GameServer.GameObjects.StatsNS;
using static LeagueSandbox.GameServer.API.ApiFunctionManager;
using LeagueSandbox.GameServer.Scripting.CSharp;

namespace Buffs
{
    internal class BlessingoftheLizardElder : IBuffGameScript
    {
        public BuffScriptMetaData BuffMetaData { get; set; } = new BuffScriptMetaData
        {
            BuffType = BuffType.COMBAT_ENCHANCER,
            BuffAddType = BuffAddType.REPLACE_EXISTING
        };

        public StatsModifier StatsModifier { get; private set; } = new StatsModifier();

        Buff thisBuff;
        ObjAIBase owner;
        Particle particle;
        public void OnActivate(AttackableUnit unit, Buff buff, Spell ownerSpell)
        {
            thisBuff  = buff;
            owner = unit as ObjAIBase;

            if (unit is Champion champ)
            {
                StatsModifier.HealthRegeneration.FlatBonus = unit.Stats.HealthPoints.Total * .002f;
                unit.AddStatModifier(StatsModifier);
                particle = AddParticleTarget(unit, unit, "NeutralMonster_buf_red_offense", unit, buff.Duration);
            }
            else
            {
                particle = AddParticleTarget(unit, unit, "NeutralMonster_buf_red_offense_big", unit, buff.Duration);
            }

            ApiEventManager.OnDeath.AddListener(this, unit, OnDeath, false);
            if (unit is Champion) ApiEventManager.OnDealDamage.AddListener(this, unit, OnDealDamage);
        }

        public void OnDeath(DeathData deathData)
        {
            var unit = deathData.Unit as ObjAIBase;
            var killer = MapScripts.Map11.ObjectiveRewards.GetKillerChampion(deathData.Killer);

            if (unit != null && killer != null && !killer.IsDead)
            {
                thisBuff.DeactivateBuff();

                AddBuff("BlessingoftheLizardElder", 120f, 1, null, killer, unit);
            }
        }

        public void OnDealDamage(DamageData data)
        {
            if (!(data.Attacker is Champion ai) || !(data.Target is ObjAIBase) || data.Target is BaseTurret || data.Target is ObjBuilding
                || !data.IsAutoAttack || data.HealthDamage + data.AbsorbedDamage <= 0
                || (data.DamageResultType != DamageResultType.RESULT_NORMAL && data.DamageResultType != DamageResultType.RESULT_CRITICAL)) return;
            var existing = data.Target.GetBuffWithName("Burning");
            if (existing != null && !existing.Elapsed() && existing.SourceUnit == ai) existing.ResetTimeElapsed(3);
            else AddBuff("Burning", 3, 1, null, data.Target, ai);
            AddBuff("CrestOfCindersSlow420", 3, 1, null, data.Target, ai);
        }
        public void OnDeactivate(AttackableUnit unit, Buff buff, Spell ownerSpell)
        {
            ApiEventManager.OnDeath.RemoveListener(this);
            ApiEventManager.OnHitUnit.RemoveListener(this);
            RemoveParticle(particle);
        }
        public void OnUpdate(float diff)
        {
            if (!(owner is Champion champion)) return;
            var regen = champion.Stats.HealthPoints.Total * .002f;
            if (StatsModifier.HealthRegeneration.FlatBonus == regen) return;
            champion.RemoveStatModifier(StatsModifier);
            StatsModifier.HealthRegeneration.FlatBonus = regen;
            champion.AddStatModifier(StatsModifier);
        }
    }
}
