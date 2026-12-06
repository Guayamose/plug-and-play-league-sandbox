// Historical behavior adapted from Chronobreak 6dcac298, CBProject-Converted
// Characters/Veigar/Scripts/CharScriptVeigar.cs and Spells/VeigarEquilibrium.cs.
// Chronobreak root license: GNU AGPL v3. API adaptation for LeagueSandbox.
// Equilibrium coefficient corrected against official Data Dragon 4.20.1 (1.0).
using System;
using GameServerCore.Scripting.CSharp;
using GameServerLib.GameObjects.AttackableUnits;
using LeagueSandbox.GameServer.API;
using LeagueSandbox.GameServer.GameObjects.AttackableUnits.AI;
using LeagueSandbox.GameServer.GameObjects.SpellNS;
using LeagueSandbox.GameServer.GameObjects.StatsNS;

namespace CharScripts
{
    public class CharScriptVeigar : ICharScript
    {
        private ObjAIBase _owner;
        private readonly StatsModifier _regen = new StatsModifier();

        public void OnActivate(ObjAIBase owner, Spell spell = null)
        {
            _owner = owner;
            ApiEventManager.OnKill.AddListener(this, owner, OnChampionKill);
            RefreshRegeneration();
        }

        private void OnChampionKill(DeathData death)
        {
            if (death.Killer != _owner || !(death.Unit is Champion) || death.Unit.Team == _owner.Team)
                return;
            var rank = _owner.Spells[0].CastInfo.SpellLevel;
            if (rank < 1 || rank > 5) return;
            var permanent = new StatsModifier();
            permanent.AbilityPower.FlatBonus = rank;
            _owner.AddStatModifier(permanent);
        }

        private void RefreshRegeneration()
        {
            _owner.RemoveStatModifier(_regen);
            float maximum = _owner.Stats.ManaPoints.Total;
            _regen.ManaRegeneration.PercentBonus = maximum > 0
                ? Math.Clamp(1f - _owner.Stats.CurrentMana / maximum, 0f, 1f) : 0f;
            _owner.AddStatModifier(_regen);
        }

        public void OnUpdate(float diff) { RefreshRegeneration(); }

        public void OnDeactivate(ObjAIBase owner, Spell spell = null)
        {
            ApiEventManager.RemoveAllListenersForOwner(this);
            owner.RemoveStatModifier(_regen);
        }
    }
}
