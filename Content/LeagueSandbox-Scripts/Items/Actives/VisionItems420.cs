// LeagueSandbox, GPL-3.0. Values: Riot Data Dragon 4.20.1 and bundled 4.20 spell/unit data.
using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using System.Runtime.CompilerServices;
using GameServerCore.Enums;
using GameServerCore.Scripting.CSharp;
using LeagueSandbox.GameServer.API;
using LeagueSandbox.GameServer.GameObjects.AttackableUnits;
using LeagueSandbox.GameServer.GameObjects.AttackableUnits.AI;
using LeagueSandbox.GameServer.GameObjects.SpellNS;
using LeagueSandbox.GameServer.Scripting.CSharp;
using static LeagueSandbox.GameServer.API.ApiFunctionManager;
using static LeagueSandbox.GameServer.API.ApiMapFunctionManager;

namespace VisionItems420
{
    public sealed class PlayerVisionState
    {
        public int Charges;
        public float TrinketBlockedUntil;
        public float TrinketReadyAt;
        public readonly List<Minion> StealthWards = new List<Minion>();
        public readonly List<Minion> VisionWards = new List<Minion>();
    }
    public static class WardItems
    {
        private static readonly ConditionalWeakTable<ObjAIBase, PlayerVisionState> Players = new ConditionalWeakTable<ObjAIBase, PlayerVisionState>();
        public static PlayerVisionState State(ObjAIBase owner) => Players.GetOrCreateValue(owner);
        public static int Capacity(ObjAIBase owner) => owner.Inventory.HasItemWithID(2045) ? 5 : owner.Inventory.HasItemWithID(2049) ? 4 : 0;
        public static void Refill(ObjAIBase owner)
        {
            // Death allows shopping but is not a visit to the shop for Ward Refresh.
            if (owner is Champion champion && !owner.IsDead && champion.Shop.IsEnabled)
                State(owner).Charges = Capacity(owner);
        }
        public static Minion Place(ObjAIBase owner, Spell spell, Vector2 position, bool pink, float duration)
        {
            var state = State(owner);
            var list = pink ? state.VisionWards : state.StealthWards;
            list.RemoveAll(w => w.IsDead || w.IsToRemove());
            var maximum = pink ? 1 : 3;
            while (list.Count >= maximum)
            {
                list[0].GetBuffWithName("WardLifetime420")?.DeactivateBuff();
                list[0].SetToRemove(); list.RemoveAt(0);
            }
            var model = pink ? "VisionWard" : spell.SpellName == "ItemGhostWard" ? "GhostWard"
                : spell.SpellName.StartsWith("TrinketTotem", StringComparison.Ordinal) ? "YellowTrinket" : "SightWard";
            var ward = AddMinion(owner, model, model, position,
                team: owner.Team, ignoreCollision: true, isWard: true);
            list.Add(ward);
            var buff = AddBuff("WardLifetime420", duration, 1, spell, ward, owner, infiniteduration: pink);
            ((Buffs.WardLifetime420)buff.BuffScript).Configure(pink);
            return ward;
        }
    }
}

namespace ItemSpells
{
    public abstract class VisionActive420 : ISpellScript
    {
        protected ObjAIBase Owner;
        protected Spell Spell;
        private float _nextReady;
        private float _pendingCooldown = -1;
        private float _lastRange = -1;
        protected abstract int[] ItemIds { get; }
        protected virtual bool Trinket => false;
        protected virtual bool Upgrade => false;
        protected virtual float Range => 600;
        protected virtual float Cooldown => .5f;
        public SpellScriptMetadata ScriptMetadata { get; } = new SpellScriptMetadata { CooldownIsAffectedByCDR = false, AutoFaceDirection = false };
        public virtual void OnActivate(ObjAIBase owner, Spell spell)
        {
            Owner = owner; Spell = spell;
            UpdateRange();
            ApiEventManager.OnCanCast.AddListener(this, owner, CanCast);
            if (Trinket)
            {
                var state = VisionItems420.WardItems.State(owner);
                var readyAt = Math.Max(30000, Math.Max(state.TrinketBlockedUntil, state.TrinketReadyAt));
                if (readyAt > GameTime()) spell.SetCooldown((readyAt - GameTime()) / 1000, true);
            }
        }
        protected virtual bool HasCharge() => true;
        private bool CanCast(AttackableUnit owner, Spell spell)
        {
            if (spell != Spell) return true;
            var slot = spell.CastInfo.SpellSlot - (byte)SpellSlotType.InventorySlots;
            var item = slot >= 0 ? Owner.Inventory.GetItem((byte)slot) : null;
            return item != null && ItemIds.Contains(item.ItemData.ItemId)
                && (!Upgrade || Owner.Stats.Level >= 9)
                && (!Trinket || (GameTime() >= 30000 && GameTime() >= VisionItems420.WardItems.State(Owner).TrinketBlockedUntil
                    && GameTime() >= VisionItems420.WardItems.State(Owner).TrinketReadyAt))
                && GameTime() >= _nextReady && HasCharge();
        }
        protected void UpdateRange()
        {
            var range = Range;
            if (range != _lastRange) { Spell.SetOverrideCastRange(range); _lastRange = range; }
        }
        public virtual void OnSpellPreCast(ObjAIBase owner, Spell spell, AttackableUnit target, Vector2 start, Vector2 end)
        {
            Execute(end);
            _nextReady = GameTime() + Cooldown * 1000;
            if (Trinket) VisionItems420.WardItems.State(owner).TrinketReadyAt = _nextReady;
            _pendingCooldown = Cooldown;
        }
        protected abstract void Execute(Vector2 end);
        public virtual void OnUpdate(float diff)
        {
            UpdateRange();
            if (_pendingCooldown >= 0) { Spell.SetCooldown(Math.Max(0, (_nextReady - GameTime()) / 1000), true); _pendingCooldown = -1; }
        }
        public virtual void OnDeactivate(ObjAIBase owner, Spell spell) { ApiEventManager.RemoveAllListenersForOwner(this); }
    }
    public class SightWard : VisionActive420
    {
        protected override int[] ItemIds => new[] { 2044 };
        protected override void Execute(Vector2 end)
        {
            VisionItems420.WardItems.Place(Owner, Spell, end, false, 180);
            Owner.Inventory.RemoveItem((byte)(Spell.CastInfo.SpellSlot - (byte)SpellSlotType.InventorySlots), Owner);
        }
    }
    public class VisionWard : VisionActive420
    {
        protected override int[] ItemIds => new[] { 2043 };
        protected override void Execute(Vector2 end)
        {
            VisionItems420.WardItems.Place(Owner, Spell, end, true, 0);
            Owner.Inventory.RemoveItem((byte)(Spell.CastInfo.SpellSlot - (byte)SpellSlotType.InventorySlots), Owner);
        }
    }
    public class ItemGhostWard : VisionActive420
    {
        protected override int[] ItemIds => new[] { 2049, 2045 };
        protected override bool HasCharge() { VisionItems420.WardItems.Refill(Owner); return VisionItems420.WardItems.State(Owner).Charges > 0; }
        protected override void Execute(Vector2 end)
        {
            VisionItems420.WardItems.State(Owner).Charges--;
            VisionItems420.WardItems.Place(Owner, Spell, end, false, 180);
        }
    }
    public class TrinketTotemLvl1 : VisionActive420
    {
        protected override int[] ItemIds => new[] { 3340 };
        protected override bool Trinket => true;
        protected override float Cooldown => 120;
        protected override void Execute(Vector2 end) { VisionItems420.WardItems.Place(Owner, Spell, end, false, Owner.Stats.Level >= 9 ? 120 : 60); }
    }
    public class TrinketTotemLvl3 : TrinketTotemLvl1
    {
        protected override int[] ItemIds => new[] { 3361 };
        protected override bool Upgrade => true;
        protected override float Cooldown => 90;
        protected override void Execute(Vector2 end) { VisionItems420.WardItems.Place(Owner, Spell, end, false, 180); }
    }
    public class TrinketTotemLvl3B : TrinketTotemLvl1
    {
        protected override int[] ItemIds => new[] { 3362 };
        protected override bool Upgrade => true;
        protected override float Cooldown => 180;
        protected override void Execute(Vector2 end) { VisionItems420.WardItems.Place(Owner, Spell, end, true, 0); }
    }
    public class TrinketOrbLvl1 : VisionActive420
    {
        protected override int[] ItemIds => new[] { 3342 };
        protected override bool Trinket => true;
        protected override float Range => Owner.Stats.Level >= 9 ? 3500 : 2500;
        protected override float Cooldown => 120;
        protected override void Execute(Vector2 end)
        {
            // 4.20 orb is temporary sight, never a modern Farsight ward or true sight.
            AddPosPerceptionBubble(end, 250, 2, Owner.Team);
            foreach (var champion in GetUnitsInRange(end, 250, true).OfType<Champion>().Where(c => c.Team != Owner.Team && !c.Status.HasFlag(StatusFlags.Stealthed)))
                AddUnitPerceptionBubble(champion, 0, 5, Owner.Team, revealSpecificUnitOnly: champion);
        }
    }
    public class TrinketOrbLvl3 : TrinketOrbLvl1
    {
        protected override int[] ItemIds => new[] { 3363 };
        protected override bool Upgrade => true;
        protected override float Range => 4000;
        protected override float Cooldown => 90;
    }
    public class TrinketSweeperLvl1 : VisionActive420
    {
        protected override int[] ItemIds => new[] { 3341 };
        protected override bool Trinket => true;
        protected override float Range => Owner.Stats.Level >= 9 ? 600 : 400;
        protected override float Cooldown => Owner.Stats.Level >= 9 ? 60 : 120;
        protected virtual bool Oracle => false;
        protected override void Execute(Vector2 end)
        {
            var buff = AddBuff("WardSweep420", 6, 1, Spell, Owner, Owner);
            ((Buffs.WardSweep420)buff.BuffScript).Configure(end, Range);
            if (Oracle) AddUnitPerceptionBubble(Owner, 600, 10, Owner.Team, revealStealthed: true);
        }
    }
    public class TrinketSweeperLvl3 : TrinketSweeperLvl1
    {
        protected override int[] ItemIds => new[] { 3364 };
        protected override bool Upgrade => true;
        protected override float Range => 600;
        protected override float Cooldown => 60;
        protected override bool Oracle => true;
    }
}
