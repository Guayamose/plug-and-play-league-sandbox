using GameServerCore.Enums;
using static LeagueSandbox.GameServer.API.ApiFunctionManager;
using LeagueSandbox.GameServer.GameObjects;
using LeagueSandbox.GameServer.GameObjects.AttackableUnits;
using LeagueSandbox.GameServer.GameObjects.AttackableUnits.AI;
using LeagueSandbox.GameServer.GameObjects.SpellNS;
using LeagueSandbox.GameServer.GameObjects.StatsNS;
using GameServerCore.Scripting.CSharp;
using LeagueSandbox.GameServer.Scripting.CSharp;

namespace Buffs
{
    internal class SummonerDot : IBuffGameScript
    {
        public BuffScriptMetaData BuffMetaData { get; set; } = new BuffScriptMetaData
        {
            BuffType = BuffType.DAMAGE,
            BuffAddType = BuffAddType.REPLACE_EXISTING
        };

        public StatsModifier StatsModifier { get; private set; } = new StatsModifier();

        Particle ignite;
        ObjAIBase Owner;
        AttackableUnit Target;

        float timeSinceLastTick;
        int ticks;
        float damage;

        public void OnActivate(AttackableUnit unit, Buff buff, Spell ownerSpell)
        {
            Owner = ownerSpell.CastInfo.Owner;
            Target = unit;
            damage = 10 + Owner.Stats.Level * 4;
            StatsModifier.HealingReductionPercent = 0.5f;
            unit.AddStatModifier(StatsModifier);
            ignite = AddParticleTarget(Owner, unit, "Global_SS_Ignite", unit, buff.Duration, bone: "C_BUFFBONE_GLB_CHEST_LOC");
            Tick();
        }

        public void OnDeactivate(AttackableUnit unit, Buff buff, Spell ownerSpell)
        {
            Owner = null;
            Target = null;
            ignite?.SetToRemove();
        }

        public void OnUpdate(float diff)
        {
            if (Target == null || Owner == null)
            {
                return;
            }

            timeSinceLastTick += diff;

            while (timeSinceLastTick >= 1000.0f && ticks < 5)
            {
                Tick();
                timeSinceLastTick -= 1000.0f;
            }
        }

        private void Tick()
        {
            if (Target != null && !Target.IsDead && ticks < 5)
                Target.TakeDamage(Owner, damage, DamageType.DAMAGE_TYPE_TRUE, DamageSource.DAMAGE_SOURCE_PERIODIC, false);
            ticks++;
        }
    }
}
