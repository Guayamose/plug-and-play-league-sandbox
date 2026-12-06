// Adapted from Chronobreak Converted RocketGrab2. Buff-owned status flags compose with other CC.
using GameServerCore.Enums;
using GameServerCore.Scripting.CSharp;
using LeagueSandbox.GameServer.API;
using LeagueSandbox.GameServer.Scripting.CSharp;
using LeagueSandbox.GameServer.GameObjects;
using LeagueSandbox.GameServer.GameObjects.AttackableUnits;
using LeagueSandbox.GameServer.GameObjects.AttackableUnits.AI;
using LeagueSandbox.GameServer.GameObjects.SpellNS;
using LeagueSandbox.GameServer.GameObjects.StatsNS;
using static LeagueSandbox.GameServer.API.ApiFunctionManager;
namespace Buffs
{
    internal class RocketGrab2 : IBuffGameScript
    {
        public BuffScriptMetaData BuffMetaData { get; } = new BuffScriptMetaData { BuffType = BuffType.KNOCKBACK, BuffAddType = BuffAddType.REPLACE_EXISTING };
        public StatsModifier StatsModifier { get; } = new StatsModifier();
        private Buff _buff;
        private bool _moving;
        public void OnActivate(AttackableUnit unit, Buff buff, Spell ownerSpell)
        {
            _buff = buff;
            buff.SetStatusEffect(StatusFlags.CanAttack | StatusFlags.CanMove | StatusFlags.CanCast, false);
            buff.SetStatusEffect(StatusFlags.Stunned, true);
            if (unit is ObjAIBase ai) { ai.CancelAutoAttack(false, true); ai.SetTargetUnit(null, true); ai.StopChanneling(ChannelingStopCondition.Cancel, ChannelingStopSource.StunnedOrSilencedOrTaunted); }
            ApiEventManager.OnMoveEnd.AddListener(this, unit, MoveEnd);
            _moving = true;
            ForceMovement(unit, "RUN", buff.SourceUnit.Position, 1800f, 0, 5f, 0, movementOrdersType: ForceMovementOrdersType.CANCEL_ORDER);
        }
        private void MoveEnd(AttackableUnit unit) { _moving = false; _buff.DeactivateBuff(); }
        public void OnUpdate(float diff) { if (_buff.TargetUnit.IsDead || _buff.SourceUnit.IsDead) _buff.DeactivateBuff(); }
        public void OnDeactivate(AttackableUnit unit, Buff buff, Spell ownerSpell)
        {
            ApiEventManager.RemoveAllListenersForOwner(this);
            if (_moving && unit.MovementParameters != null) { _moving = false; unit.SetDashingState(false); }
            if (!unit.IsDead && !buff.SourceUnit.IsDead && unit is Champion) buff.SourceUnit.SetTargetUnit(unit, true);
        }
    }
}
