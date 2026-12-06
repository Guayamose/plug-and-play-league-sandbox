using GameServerCore.Enums;
using GameServerCore.Scripting.CSharp;
using LeagueSandbox.GameServer.API;
using LeagueSandbox.GameServer.GameObjects;
using LeagueSandbox.GameServer.GameObjects.AttackableUnits;
using LeagueSandbox.GameServer.GameObjects.SpellNS;
using LeagueSandbox.GameServer.GameObjects.StatsNS;
using LeagueSandbox.GameServer.Scripting.CSharp;

namespace Buffs
{
    public class ResistantSkin : IBuffGameScript
    {
        public BuffScriptMetaData BuffMetaData { get; } = new BuffScriptMetaData { IsHidden = true };
        public StatsModifier StatsModifier { get; } = new StatsModifier();
        private CrowdControlImmunity _immunity;
        public void OnActivate(AttackableUnit unit, Buff buff, Spell spell)
        {
            _immunity = unit.BeginCrowdControlImmunity();
            ApiEventManager.OnDeath.AddListener(this, unit, death => buff.DeactivateBuff());
            ApiEventManager.OnAllowAddBuff.AddListener(this, unit,
                (AttackableUnit target, AttackableUnit source, Buff incoming) => incoming.BuffType != BuffType.SHRED);
        }
        public void OnDeactivate(AttackableUnit unit, Buff buff, Spell spell) { _immunity?.Dispose(); }
    }
}
