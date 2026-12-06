// Adapted from Jorge 74f9720dd1873385ecf3cf56cfaedad516b180f7, Buffs/Darius/*.cs.
// Preserve donor provenance; see docs/champions/top-darius.md.
using GameServerCore.Enums;
using CharScripts;
using GameServerLib.GameObjects.AttackableUnits;
using LeagueSandbox.GameServer.API;
using GameServerCore.Scripting.CSharp;
using LeagueSandbox.GameServer.GameObjects;
using LeagueSandbox.GameServer.GameObjects.AttackableUnits;
using LeagueSandbox.GameServer.GameObjects.AttackableUnits.AI;
using LeagueSandbox.GameServer.GameObjects.SpellNS;
using LeagueSandbox.GameServer.GameObjects.StatsNS;
using LeagueSandbox.GameServer.Scripting.CSharp;
using static LeagueSandbox.GameServer.API.ApiFunctionManager;

namespace Buffs
{
    public class DariusHemo : IBuffGameScript
    {
        private bool _beingReplaced;
        public BuffScriptMetaData BuffMetaData { get; } = new BuffScriptMetaData
        { BuffType = BuffType.DAMAGE, BuffAddType = BuffAddType.REPLACE_EXISTING, MaxStacks = 5 };
        public StatsModifier StatsModifier { get; } = new StatsModifier();
        public void OnActivate(AttackableUnit unit, Buff buff, Spell spell)
        {
            ApiEventManager.OnAllowAddBuff.AddListener(this, unit,
                (AttackableUnit target, AttackableUnit source, Buff incoming) =>
                {
                    if (incoming.Name == "DariusHemo") _beingReplaced = true;
                    return true;
                });
        }
        public void OnUpdate(float diff) { _beingReplaced = false; }
        public void OnDeactivate(AttackableUnit unit, Buff buff, Spell spell)
        {
            if (_beingReplaced || buff.TimeElapsed >= buff.Duration) return;
            // A dispel removes Hemorrhage from every source; icon replacement does not.
            foreach (var champion in GetAllChampions())
                (champion.CharScript as CharScriptDarius)?.RemoveHemorrhage(unit);
        }
    }
    public class DariusNoxianTacticsONH : IBuffGameScript
    {
        public BuffScriptMetaData BuffMetaData { get; } = new BuffScriptMetaData
        { BuffType = BuffType.COMBAT_ENCHANCER, BuffAddType = BuffAddType.REPLACE_EXISTING };
        public StatsModifier StatsModifier { get; } = new StatsModifier();
        public void OnActivate(AttackableUnit unit, Buff buff, Spell spell)
        {
            StatsModifier.Range.FlatBonus = 50;
            unit.AddStatModifier(StatsModifier);
            ApiEventManager.OnDeath.AddListener(this, unit, (DeathData death) => buff.DeactivateBuff());
        }
    }
    public class DariusNoxianTacticsSlow : IBuffGameScript
    {
        public BuffScriptMetaData BuffMetaData { get; } = new BuffScriptMetaData
        { BuffType = BuffType.SLOW, BuffAddType = BuffAddType.REPLACE_EXISTING };
        public StatsModifier StatsModifier { get; } = new StatsModifier();
        public void OnActivate(AttackableUnit unit, Buff buff, Spell spell)
        {
            var magnitude = 0.15f + 0.05f * spell.CastInfo.SpellLevel;
            StatsModifier.MoveSpeed.PercentBonus = -magnitude;
            StatsModifier.AttackSpeed.PercentBonus = -magnitude;
            unit.AddStatModifier(StatsModifier);
        }
    }
    public class DariusAxeGrabArmorPen : IBuffGameScript
    {
        public BuffScriptMetaData BuffMetaData { get; } = new BuffScriptMetaData
        { BuffAddType = BuffAddType.REPLACE_EXISTING, PersistsThroughDeath = true };
        public StatsModifier StatsModifier { get; } = new StatsModifier();
        public void OnActivate(AttackableUnit unit, Buff buff, Spell spell)
        {
            StatsModifier.ArmorPenetration.PercentBonus = 0.05f * spell.CastInfo.SpellLevel;
            unit.AddStatModifier(StatsModifier);
        }
    }
    public class DariusExecuteMulticast : IBuffGameScript
    {
        public BuffScriptMetaData BuffMetaData { get; } = new BuffScriptMetaData
        {
            BuffType = BuffType.COMBAT_ENCHANCER, BuffAddType = BuffAddType.REPLACE_EXISTING,
            // Extracted 4.20 client DariusExecuteMulticast.lua declares this explicitly.
            PersistsThroughDeath = true
        };
        public StatsModifier StatsModifier { get; } = new StatsModifier();
        public void OnActivate(AttackableUnit unit, Buff buff, Spell spell)
        {
            spell.SetCooldown(0, true);
        }
        // Donor-compatible fallback: the historical cooldown anchor is not proven.
        // Do not mistake this full cooldown on expiry for independently verified 4.20 timing.
        public void OnDeactivate(AttackableUnit unit, Buff buff, Spell spell) { spell.SetCooldown(140 - 20 * spell.CastInfo.SpellLevel); }
    }
}
