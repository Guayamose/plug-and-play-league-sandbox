// New ICharScript implementation; mechanic reference Chronobreak 6dcac298 (AGPL-3.0),
// CBProject-Converted/Spells/Pyromania*.cs. Converted callbacks are not copied.
// Riot Data Dragon 4.20.1: four casts then next offensive spell stuns.
using GameServerCore.Scripting.CSharp;
using LeagueSandbox.GameServer.API;
using LeagueSandbox.GameServer.GameObjects;
using LeagueSandbox.GameServer.GameObjects.AttackableUnits;
using LeagueSandbox.GameServer.GameObjects.AttackableUnits.AI;
using LeagueSandbox.GameServer.GameObjects.SpellNS;
using GameServerLib.GameObjects.AttackableUnits;
using static LeagueSandbox.GameServer.API.ApiFunctionManager;
namespace CharScripts
{
    public class CharScriptAnnie : ICharScript
    {
        public int StackCount { get; private set; }
        public bool IsReady => StackCount == 4;
        private Buff _counter, _ready;
        public void OnActivate(ObjAIBase owner, Spell spell = null)
        { }
        public void OnDeactivate(ObjAIBase owner, Spell spell = null)
        { ApiEventManager.RemoveAllListenersForOwner(this); Reset(); }
        private void Reset()
        {
            StackCount = 0;
            _counter?.DeactivateBuff(); _counter = null;
            _ready?.DeactivateBuff(); _ready = null;
        }
        public static float UseSpell(ObjAIBase owner, bool offensive)
        {
            if (!(owner.CharScript is CharScriptAnnie passive)) return 0;
            if (passive.IsReady)
            {
                if (!offensive) return 0;
                passive.Reset();
                return owner.Stats.Level >= 11 ? 1.75f : owner.Stats.Level >= 6 ? 1.5f : 1.25f;
            }
            passive.StackCount++;
            if (passive._counter == null || passive._counter.Elapsed())
                passive._counter = AddBuff("Pyromania", 0, (byte)passive.StackCount, null, owner, owner, true);
            else passive._counter.SetStacks(passive.StackCount);
            if (passive.IsReady) passive._ready = AddBuff("Pyromania_particle", 0, 1, null, owner, owner, true);
            return 0;
        }
        public static void Stun(Spell spell, AttackableUnit target, float duration)
        {
            if (target.IsDead) return;
            AddBuff("AnniePyromaniaStun", duration, 1, spell, target, spell.CastInfo.Owner);
            if (target is Champion victim && spell.CastInfo.Owner is Champion caster)
                victim.RecordAssistContribution(caster);
        }
    }
}
