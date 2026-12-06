using GameServerCore.Enums;
using System.Linq;
using GameServerCore.Scripting.CSharp;
using LeagueSandbox.GameServer.GameObjects;
using LeagueSandbox.GameServer.GameObjects.AttackableUnits;
using LeagueSandbox.GameServer.GameObjects.AttackableUnits.AI;
using LeagueSandbox.GameServer.GameObjects.SpellNS;
using LeagueSandbox.GameServer.GameObjects.StatsNS;
using LeagueSandbox.GameServer.Scripting.CSharp;

namespace Buffs
{
    public class ExaltedWithBaronNashor : IBuffGameScript
    {
        public BuffScriptMetaData BuffMetaData { get; } = new BuffScriptMetaData
        { BuffType = BuffType.COMBAT_ENCHANCER, BuffAddType = BuffAddType.REPLACE_EXISTING };
        public StatsModifier StatsModifier { get; } = new StatsModifier();
        private Spell _recall;
        private float _normalChannel;
        private Champion _owner;
        public void OnActivate(AttackableUnit unit, Buff buff, Spell spell)
        {
            var bonus = MapScripts.Map11.ObjectiveRewards.BaronCombatBonus(LeagueSandbox.GameServer.API.ApiMapFunctionManager.GameTime());
            StatsModifier.AttackDamage.FlatBonus = bonus;
            StatsModifier.AbilityPower.FlatBonus = bonus;
            unit.AddStatModifier(StatsModifier);
            _owner = unit as Champion;
            if (unit is ObjAIBase owner && owner.Spells.TryGetValue((short)SpellSlotType.BluePillSlot, out _recall))
            {
                _normalChannel = _recall.Script.ScriptMetadata.ChannelDuration;
                _recall.Script.ScriptMetadata.ChannelDuration = 4f;
            }
        }
        public void OnUpdate(float diff)
        {
            if (_owner == null || _owner.IsDead) return;
            // Spatial envelope is isolated and explicitly marked as requiring
            // historical verification in OBJECTIVES_4_20.md. Do not confuse it
            // with the version-pinned 4.20 promote values below.
            var nearby = LeagueSandbox.GameServer.API.ApiFunctionManager.GetUnitsInRange(_owner.Position, 1450f, true)
                .OfType<LaneMinion>().Where(x => x.Team == _owner.Team).ToArray();
            if (!nearby.Any(x => System.Numerics.Vector2.DistanceSquared(x.Position, _owner.Position) <= 600f * 600f
                && !MapScripts.Map11.ObjectiveRewards.HasActiveBuff(x, "ExaltedWithBaronNashorMinion"))) return;
            foreach (var minion in nearby)
                if (!MapScripts.Map11.ObjectiveRewards.HasActiveBuff(minion, "ExaltedWithBaronNashorMinion"))
                    LeagueSandbox.GameServer.API.ApiFunctionManager.AddBuff("ExaltedWithBaronNashorMinion", 0, 1, null, minion, _owner, true);
        }
        public void OnDeactivate(AttackableUnit unit, Buff buff, Spell spell)
        {
            if (_recall != null) _recall.Script.ScriptMetadata.ChannelDuration = _normalChannel;
        }
    }

    public class BaronEmpoweredRecallSpeed : IBuffGameScript
    {
        public BuffScriptMetaData BuffMetaData { get; } = new BuffScriptMetaData
        { BuffType = BuffType.COMBAT_ENCHANCER, BuffAddType = BuffAddType.REPLACE_EXISTING };
        public StatsModifier StatsModifier { get; } = new StatsModifier();
        public void OnActivate(AttackableUnit unit, Buff buff, Spell spell)
        {
            StatsModifier.MoveSpeed.PercentBonus = .5f;
            unit.AddStatModifier(StatsModifier);
        }
    }
}
