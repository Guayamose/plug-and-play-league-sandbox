using GameServerCore.Content;
using GameServerCore.Enums;
using GameServerCore.Scripting.CSharp;
using LeagueSandbox.GameServer.API;
using LeagueSandbox.GameServer.GameObjects.SpellNS.Missile;
using LeagueSandbox.GameServer.GameObjects.SpellNS.Sector;
using LeagueSandbox.GameServer.GameObjects.StatsNS;
using LeagueSandbox.GameServer.Packets;
using LeagueSandbox.GameServer.Scripting.CSharp;
using System;
using System.Collections.Generic;
using System.Numerics;
using LeagueSandbox.GameServer.Content;
using static GameServerCore.Content.HashFunctions;
using LeagueSandbox.GameServer.Logging;
using log4net;
using LeagueSandbox.GameServer.GameObjects.AttackableUnits.AI;
using LeagueSandbox.GameServer.GameObjects.AttackableUnits;

namespace LeagueSandbox.GameServer.GameObjects.SpellNS
{
    public class Spell: IEventSource
    {
        // Crucial Vars.
        private readonly Game _game;
        private readonly NetworkIdManager _networkIdManager;
        private float _overrrideCastRange;
        private AttackType _attackType;
        private static ILog _logger = LoggerProvider.GetLogger();

        /// <summary>
        /// General information about this spell when it is cast. Refer to CastInfo class.
        /// </summary>
        public CastInfo CastInfo { get; private set; } = new CastInfo();
        public int CurrentAmmo { get; private set; }
        public float CurrentAmmoCooldown { get; private set; }
        /// <summary>
        /// Current cooldown of this spell.
        /// </summary>
        public float CurrentCooldown { get; protected set; }
        /// <summary>
        /// Time until casting will end for this spell.
        /// </summary>
        public float CurrentCastTime { get; protected set; }
        /// <summary>
        /// Time until channeling will finish for this spell.
        /// </summary>
        public float CurrentChannelDuration { get; protected set; }
        /// <summary>
        /// Time until the same spell can be cast again. Usually only applicable to auto attack spells.
        /// </summary>
        public float CurrentDelayTime { get; protected set; }
        /// <summary>
        /// The toggle state of this spell.
        /// </summary>
        public bool Toggle { get; protected set; }
        /// <summary>
        /// Spell data for this spell used for interactions between units, cooldown, channeling time, etc. Refer to SpellData class.
        /// </summary>
        public SpellData SpellData { get; }
        private readonly bool _hasSpellData;
        public SpellScriptIntegrityEntry ScriptIntegrity { get; private set; }
        /// <summary>
        /// Internal name of this spell.
        /// </summary>
        public string SpellName { get; }
        /// <summary>
        /// State of this spell. Refer to SpellState enum.
        /// </summary>
        public SpellState State { get; private set; }
        /// <summary>
        /// Script instance assigned to this spell.
        /// </summary>
        public ISpellScript Script { get; private set; }

        public uint ScriptNameHash { get; private set; }
        public IEventSource ParentScript => null;
        /// <summary>
        /// Whether or not the script for this spell is the default empty script.
        /// </summary>
        public bool HasEmptyScript { get; private set; } = true;
        /// <summary>
        /// Used to update player ability tool tip values.
        /// </summary>
        public ToolTipData ToolTipData { get; protected set; }

        public Spell(Game game, ObjAIBase owner, string spellName, byte slot)
        {
            _game = game;
            _networkIdManager = game.NetworkIdManager;
            CastInfo.MissileNetID = _networkIdManager.GetNewNetId();
            _overrrideCastRange = 0;
            _attackType = AttackType.ATTACK_TYPE_RADIAL;

            State = SpellState.STATE_READY;
            CurrentAmmo = 1;
            CastInfo.Owner = owner;
            SpellName = spellName;
            CastInfo.SpellHash = (uint)GetId();
            CastInfo.AttackSpeedModifier = owner.Stats.AttackSpeedMultiplier.Total;
            CastInfo.PackageHash = owner.GetObjHash();
            CastInfo.Targets = new List<CastTarget>();
            CastInfo.SpellSlot = slot;

            CastInfo.IsSecondAutoAttack = false;

            if (CastInfo.SpellSlot >= 64)
            {
                CastInfo.IsAutoAttack = true;
            }

            try
            {
                SpellData = game.Config.ContentManager.GetSpellData(spellName).Clone();
                _hasSpellData = true;
            }
            catch (ContentNotFoundException)
            {
                SpellData = new SpellData();
            }
            
            //Checks if the spell is in the passive slot, so it doesn't try to load it twice under the "Spells" and "Passives" namespaces
            if (CastInfo.SpellSlot != (int)SpellSlotType.PassiveSpellSlot)
            {
                //Set the game script for the spell
                LoadScript();
                HasEmptyScript = Script.GetType() == typeof(SpellScriptEmpty);
            }
            else
            {
                owner.LoadCharScript(this);
            }
            
            ScriptNameHash = HashString(SpellName);
            
            ToolTipData = new ToolTipData(owner, this);
        }

        public int GetId()
        {
            return (int)HashFunctions.HashString(SpellName);
        }

        public void LoadScript()
        {
            ApiEventManager.RemoveAllListenersForOwner(Script);
            string nameSpace = "Spells";
            if (CastInfo.SpellSlot >= (byte)SpellSlotType.InventorySlots && CastInfo.SpellSlot < (byte)SpellSlotType.BluePillSlot)
            {
                nameSpace = "ItemSpells";
            }
            ScriptIntegrity = _game.ScriptEngine.SpellIntegrity.Record(nameSpace, SpellName,
                CSharpScriptEngine.FindStaticScriptType(nameSpace, SpellName), _hasSpellData, CastInfo.IsAutoAttack);
            try
            {
                Script = CSharpScriptEngine.CreateObjectStatic<ISpellScript>(nameSpace, SpellName, warnIfMissing: false) ?? new SpellScriptEmpty();
            }
            catch (Exception e)
            {
                ScriptIntegrity.RecordFailure(SpellScriptExecutionStage.Construction, e);
                throw;
            }

            if (Script.ScriptMetadata.TriggersSpellCasts)
            {
                ApiEventManager.OnSpellCast.AddListener(Script, this, Script.OnSpellCast);
                ApiEventManager.OnSpellPostCast.AddListener(Script, this, Script.OnSpellPostCast);
            }

            if (Script.ScriptMetadata.ChannelDuration > 0)
            {
                ApiEventManager.OnSpellChannel.AddListener(Script, this, Script.OnSpellChannel);
                ApiEventManager.OnSpellChannelCancel.AddListener(Script, this, Script.OnSpellChannelCancel);
                ApiEventManager.OnSpellPostChannel.AddListener(Script, this, Script.OnSpellPostChannel);
            }

            //Activate spell - Notes: Deactivate is never called as spell removal hasn't been added
            try
            {
                Script.OnActivate(CastInfo.Owner, this);
            }
            catch(Exception e)
            {
                ScriptIntegrity.RecordFailure(SpellScriptExecutionStage.Activation, e);
                _logger.Error(null, e);
            }
        }

        public void ApplyEffects(AttackableUnit u, SpellMissile m = null, SpellSector s = null)
        {
            if (SpellData.HaveHitEffect && !string.IsNullOrEmpty(SpellData.HitEffectName) && !CastInfo.IsAutoAttack && HasEmptyScript)
            {
                if (SpellData.HaveHitBone)
                {
                    ApiFunctionManager.AddParticleTarget(CastInfo.Owner, null, SpellData.HitEffectName, u, targetBone: SpellData.HitBoneName, lifetime: 1.0f);
                }
                else
                {
                    ApiFunctionManager.AddParticleTarget(CastInfo.Owner, null, SpellData.HitEffectName, u, lifetime: 1.0f);
                }
            }

            if (m?.IsAutoAttack ?? s?.IsAutoAttack ?? CastInfo.IsAutoAttack)
            {
                ApiEventManager.OnBeingHit.Publish(u, CastInfo.Owner);
                if (m != null) ApiEventManager.OnSpellMissileHit.Publish(m, u);
            }
            else
            {
                ApiEventManager.OnSpellHit.Publish(this, (u, m, s));
                if (m != null)
                {
                    ApiEventManager.OnSpellMissileHit.Publish(m, u);
                }
                if (s != null)
                {
                    ApiEventManager.OnSpellSectorHit.Publish(s, u);
                }

                ApiEventManager.OnBeingSpellHit.Publish(u, (this, m, s));
            }
        }

        /// <summary>
        /// Whether or not this spell can be cancelled during cast.
        /// </summary>
        /// <returns></returns>
        public bool CastCancelCheck()
        {
            if (CastInfo.Owner.IsDead
            && !SpellData.CanOnlyCastWhileDead)
            {
                ResetSpellCast();
                return true;
            }

            if (CastInfo.Targets.Count > 0 && CastInfo.Targets[0].Unit != null)
            {
                // Uncancellable.
                if (SpellData.CantCancelWhileWindingUp)
                {
                    return false;
                }

                var spellTarget = CastInfo.Targets[0].Unit;

                if (!CanKeepCastTarget(spellTarget))
                {
                    if (CastInfo.IsAutoAttack)
                    {
                        CastInfo.Owner.CancelAutoAttack(true);
                        return true;
                    }

                    ResetSpellCast();
                    return true;
                }

                // Regular auto attacks can lose their target due to untargetability and distance.
                if (CastInfo.IsAutoAttack
                && (spellTarget != CastInfo.Owner.TargetUnit
                || Vector2.Distance(spellTarget.Position, CastInfo.Owner.Position) > (CastInfo.Owner.Stats.Range.Total + spellTarget.CollisionRadius) // TODO: Verify if edge-to-edge
                || CastInfo.Owner.GetCastSpell() != null
                || CastInfo.Owner.ChannelSpell != null))
                {
                    CastInfo.Owner.CancelAutoAttack(!CastInfo.Owner.HasAutoAttacked, true);
                    return true;
                }
            }
            else
            {
                if (CastInfo.IsAutoAttack)
                {
                    CastInfo.Owner.CancelAutoAttack(true);
                    return true;
                }
                // Untarget removes a dead unit from the cast target list. A
                // cancellable unit-targeted cast must not keep winding up with
                // an empty list; location casts legitimately have no unit.
                if (SpellData.TargetingType == TargetingType.Target && !SpellData.CantCancelWhileWindingUp)
                {
                    ResetSpellCast();
                    return true;
                }
            }


            var status = CastInfo.Owner.Status;

            if (status == StatusFlags.Charmed
            || status == StatusFlags.Feared
            || status == StatusFlags.Stunned
            || status == StatusFlags.Suppressed
            || status == StatusFlags.Taunted
            || (CastInfo.IsAutoAttack && (status == StatusFlags.Disarmed || !status.HasFlag(StatusFlags.CanAttack)))
            || (!CastInfo.IsAutoAttack && (status == StatusFlags.Silenced || !status.HasFlag(StatusFlags.CanCast))))
            {
                ResetSpellCast();
                return true;
            }

            return false;
        }

        private static bool IsFinite(float value) => !float.IsNaN(value) && !float.IsInfinity(value);

        public bool AllowsRetainedAllyTurret(BaseTurret turret)
        {
            return turret != null && turret.Team == CastInfo.Owner.Team && turret.IsDead
                && SpellData.Flags.HasFlag(SpellDataFlags.AffectDead)
                && SpellData.Flags.HasFlag(SpellDataFlags.AffectTurrets);
        }

        private bool CanKeepCastTarget(AttackableUnit target)
        {
            bool retainedAnchor = target is BaseTurret turret && AllowsRetainedAllyTurret(turret);
            bool usable = target.CharData.IsUseable && SpellData.Flags.HasFlag(SpellDataFlags.AffectUseable);
            return (retainedAnchor || target.IsVisibleByTeam(CastInfo.Owner.Team) || SpellData.Flags.HasFlag(SpellDataFlags.IgnoreVisibilityCheck))
                && (!target.IsDead || SpellData.Flags.HasFlag(SpellDataFlags.AffectDead))
                && (target.GetIsTargetableToTeam(CastInfo.Owner.Team) || usable || SpellData.Flags.HasFlag(SpellDataFlags.AffectUntargetable));
        }

        private float GetCastManaCost(CastInfo info)
        {
            // Turning an active toggle off never pays its activation/upkeep cost.
            // In particular, an exhausted aura must still be switchable off.
            return SpellData.IsToggleSpell && Toggle ? 0
                : SpellData.ManaCost[info.SpellLevel] * (1 - info.Owner.Stats.SpellCostReduction);
        }

        private bool TryScriptRecast(Vector2 start, Vector2 end, AttackableUnit unit, out bool handled)
        {
            handled = false;
            if (!(Script is ISpellRecastScript recast)) return false;
            try
            {
                handled = recast.CanRecast(this);
                if (!handled) return false;
                var owner = CastInfo.Owner;
                if (!ApiEventManager.OnCanCast.Publish(owner, this) || owner.IsDead
                    || owner.Status.HasFlag(StatusFlags.Stasis) || owner.Status.HasFlag(StatusFlags.Suppressed)) return false;
                // The explicit script predicate admits only its own live recast
                // state, so the owner's current channel/cast is not a new-cast lock.
                if (!SpellData.CanCastWhileDisabled && (owner.Status.HasFlag(StatusFlags.Charmed)
                    || owner.Status.HasFlag(StatusFlags.Feared) || owner.Status.HasFlag(StatusFlags.Pacified)
                    || owner.Status.HasFlag(StatusFlags.Silenced) || owner.Status.HasFlag(StatusFlags.Sleep)
                    || owner.Status.HasFlag(StatusFlags.Stunned) || owner.Status.HasFlag(StatusFlags.Taunted))) return false;
                return recast.OnRecast(this, unit, start, end);
            }
            catch (Exception error)
            {
                handled = true;
                _logger.Error(null, error);
                return false;
            }
        }

        private bool ValidateCastInput(CastInfo info, Vector2 start, Vector2 end, AttackableUnit unit, bool cast)
        {
            if (info == null || info.Owner == null || info.Owner != CastInfo.Owner
                || info.SpellSlot != CastInfo.SpellSlot
                || (info.IsAutoAttack && info.SpellSlot < 64 && (info.SpellSlot < 45 || info.SpellSlot > 60))
                || !IsFinite(start.X) || !IsFinite(start.Y) || !IsFinite(end.X) || !IsFinite(end.Y)
                || info.SpellLevel >= SpellData.ManaCost.Length || info.SpellLevel >= SpellData.ChannelDuration.Length
                || info.SpellLevel >= SpellData.Cooldown.Length || info.SpellLevel >= SpellData.CastRange.Length)
            {
                return false;
            }

            // fireWithoutCasting is a trusted script-emission path (for example,
            // an auxiliary missile launched while its parent ability is casting).
            // It deliberately bypasses orders, learned-rank and resource checks.
            if (!cast)
            {
                return true;
            }

            var owner = info.Owner;
            if (owner is Champion && info.SpellSlot < (byte)SpellSlotType.SummonerSpellSlots
                && info.SpellLevel == 0)
            {
                return false;
            }
            if ((owner.IsDead && SpellData.IsDisabledWhileDead && !SpellData.CanOnlyCastWhileDead)
                || (!owner.IsDead && SpellData.CanOnlyCastWhileDead)
                || (owner.MovementParameters != null && !SpellData.CanCastWhileDisabled)
                || (SpellData.CantCastWhileRooted && owner.Status.HasFlag(StatusFlags.Rooted))
                || (info.IsAutoAttack ? !owner.CanAttack() : !owner.CanCast(this)))
            {
                return false;
            }
            if (Script is ISpellCastValidator validator && !validator.CanCast(this, unit, start, end)) return false;
            if (State != SpellState.STATE_READY || CurrentAmmo <= 0)
            {
                return false;
            }
            var cost = GetCastManaCost(info);
            if (!IsFinite(cost) || cost < 0 || !IsFinite(owner.Stats.CurrentMana)
                || (_game.Config.GameFeatures.HasFlag(FeatureFlags.EnableManaCosts)
                    && !info.IsAutoAttack && cost > owner.Stats.CurrentMana))
            {
                return false;
            }

            // For location/self abilities these flags describe their future hit
            // victims, not a cast target (notably a charging ability's self recast).
            bool targeted = SpellData.TargetingType == TargetingType.Target
                || (SpellData.TargetingType == TargetingType.TargetOrLocation && unit != null);
            if (targeted)
            {
                if (unit == null || !SpellData.IsValidTarget(owner, unit, 0, info.IsAutoAttack)
                    || (unit == owner && SpellData.Flags.HasFlag(SpellDataFlags.NotAffectSelf))
                    || (unit != owner && SpellData.Flags.HasFlag(SpellDataFlags.AlwaysSelf)))
                {
                    return false;
                }
            }
            return true;
        }

        public bool Cast(Vector2 start, Vector2 end, AttackableUnit unit = null)
        {
            if (!ValidateCastInput(CastInfo, start, end, unit, false)) return false;
            var recastResult = TryScriptRecast(start, end, unit, out var handledRecast);
            if (handledRecast) return recastResult;
            // Reject invalid casts before allocating network IDs, queuing movement,
            // calling scripts, or spending mana/ammunition. Main champion abilities
            // require a learned rank; rank-zero attacks, items and auxiliary spells
            // are valid engine objects and must not be rejected indiscriminately.
            if (!ValidateCastInput(CastInfo, start, end, unit, true))
            {
                return false;
            }

            if ((unit == null && SpellData.TargetingType == TargetingType.Target)
                || (CastInfo.Owner.MovementParameters != null && !SpellData.CanCastWhileDisabled))
            {
                return false;
            }

            if (unit == null
                && (SpellData.TargetingType == TargetingType.Self
                || SpellData.TargetingType == TargetingType.SelfAOE
                || SpellData.TargetingType == TargetingType.TargetOrLocation))
            {
                unit = CastInfo.Owner;
            }

            _attackType = AttackType.ATTACK_TYPE_RADIAL;
            var stats = CastInfo.Owner.Stats;
            var manaCost = GetCastManaCost(CastInfo);

            if (State != SpellState.STATE_READY || CurrentAmmo <= 0)
            {
                return false;
            }

            CastInfo.SpellNetID = _networkIdManager.GetNewNetId();

            CastInfo.AttackSpeedModifier = stats.AttackSpeedMultiplier.Total;

            CastInfo.MissileNetID = _networkIdManager.GetNewNetId();

            CastInfo.TargetPosition = new Vector3(start.X, _game.Map.NavigationGrid.GetHeightAtLocation(start), start.Y);
            CastInfo.TargetPositionEnd = new Vector3(end.X, _game.Map.NavigationGrid.GetHeightAtLocation(end), end.Y);

            CastInfo.Targets.Clear();

            // TODO: Unhardcode (wind down? If so, make it cancelable via casting a different spell and via changing move order to AttackTo or MoveTo.)
            CastInfo.ExtraCastTime = 0.0f;
            CastInfo.Cooldown = GetCooldown();
            // TODO: Unhardcode (extra windup?)
            CastInfo.StartCastTime = 0.0f;

            var trueChannel = SpellData.ChannelDuration[CastInfo.SpellLevel];
            if (Script.ScriptMetadata.ChannelDuration > 0)
            {
                trueChannel = Script.ScriptMetadata.ChannelDuration;
            }

            // For things like Garen Q, Leona Q, and TF W (and probably more)
            if (SpellData.ConsideredAsAutoAttack || SpellData.UseAutoattackCastTime || CastInfo.UseAttackCastDelay) // TODO: Verify
            {
                CastInfo.IsAutoAttack = false;
                CastInfo.DesignerCastTime = SpellData.GetCharacterAttackCastDelay(CastInfo.AttackSpeedModifier, CastInfo.Owner.CharData.BasicAttacks[0].AttackDelayOffsetPercent, CastInfo.Owner.CharData.BasicAttacks[0].AttackDelayCastOffsetPercent, CastInfo.Owner.CharData.BasicAttacks[0].AttackDelayCastOffsetPercentAttackSpeedRatio);
                CastInfo.DesignerTotalTime = SpellData.GetCharacterAttackDelay(CastInfo.AttackSpeedModifier, CastInfo.Owner.CharData.BasicAttacks[0].AttackDelayOffsetPercent);
                CastInfo.UseAttackCastDelay = true;
            }
            else
            {
                CastInfo.DesignerCastTime = SpellData.GetCastTime();
                CastInfo.DesignerTotalTime = CastInfo.DesignerCastTime + trueChannel;
            }

            if (SpellData.OverrideCastTime > 0)
            {
                CastInfo.DesignerCastTime = SpellData.OverrideCastTime;
                CastInfo.DesignerTotalTime = SpellData.OverrideCastTime + trueChannel;
            }

            if (Script.ScriptMetadata.CastTime > 0)
            {
                CastInfo.DesignerCastTime = Script.ScriptMetadata.CastTime;
                CastInfo.DesignerTotalTime = Script.ScriptMetadata.CastTime + trueChannel;
            }

            // Otherwise, use the normal auto attack setup
            if (CastInfo.IsAutoAttack)
            {
                _attackType = AttackType.ATTACK_TYPE_TARGETED;
                CastInfo.UseAttackCastTime = true;
                CastInfo.AmmoUsed = 0; // TODO: Verify
                CastInfo.AmmoRechargeTime = 0; // TODO: Verify
                CastInfo.IsSecondAutoAttack = CastInfo.Owner.HasMadeInitialAttack;
            }
            else
            {
                CastInfo.AmmoUsed = 1; // TODO: Verify
                CastInfo.AmmoRechargeTime = CurrentAmmoCooldown; // TODO: Verify
            }

            // TODO: Account for multiple targets
            CastInfo.Targets.Add(new CastTarget(unit, CastTarget.GetHitResult(unit, CastInfo.IsAutoAttack, CastInfo.Owner.IsNextAutoCrit)));

            // TODO: implement check for IsForceCastingOrChannel and IsOverrideCastPosition
            if (SpellData.CastType == (int)CastType.CAST_TargetMissile
             || SpellData.CastType == (int)CastType.CAST_ChainMissile)
            {
                // TODO: Verify
                CastInfo.IsClickCasted = true;
            }

            // TODO: Verify
            CastInfo.SpellCastLaunchPosition = CastInfo.Owner.GetPosition3D();

            var targetingType = SpellData.TargetingType;
            if (!CastInfo.IsAutoAttack
             && (targetingType == TargetingType.Target
             || targetingType == TargetingType.Area
             || targetingType == TargetingType.Location
             || targetingType == TargetingType.DragDirection))
            {
                var distance = Vector2.DistanceSquared(CastInfo.Owner.Position, start);
                var castRange = GetCurrentCastRange();

                if (targetingType == TargetingType.Target)
                {
                    _attackType = AttackType.ATTACK_TYPE_TARGETED;
                    distance = Vector2.DistanceSquared(CastInfo.Owner.Position, unit.Position);

                    if (distance > castRange * castRange)
                    {
                        CastInfo.Owner.SetSpellToCast(this, Vector2.Zero, unit);
                        return false;
                    }
                }

                if (distance > castRange * castRange)
                {
                    CastInfo.Owner.SetSpellToCast(this, end);
                    return false;
                }
            }

            // All spell checks and steps passed, set the casting spell on the owner.
            // TODO: Verify if we should also do this for manual SpellCasts
            if (!CastInfo.IsAutoAttack)
            {
                if (!SpellData.DoesntBreakChannels)
                {
                    CastInfo.Owner.StopChanneling(ChannelingStopCondition.Cancel, ChannelingStopSource.Casting);
                }

                if (!SpellData.Flags.HasFlag(SpellDataFlags.InstantCast))
                {
                    CastInfo.Owner.SetCastSpell(this);
                }
                CastInfo.Owner.AutoAttackSpell.CastCancelCheck();
            }
            // Prevents overriding current auto attack target
            else if (unit != null)
            {
                CastInfo.Owner.SetTargetUnit(unit, true);
            }

            try
            {
                Script.OnSpellPreCast(CastInfo.Owner, this, unit, start, end);
            }
            catch(Exception e)
            {
                _logger.Error(null, e);
            }

            if (_game.Config.GameFeatures.HasFlag(FeatureFlags.EnableManaCosts))
            {
                stats.CurrentMana -= manaCost;
            }

            if (!CastInfo.IsAutoAttack && !SpellData.IsToggleSpell
                        || (!SpellData.NoWinddownIfCancelled
                        && !SpellData.Flags.HasFlag(SpellDataFlags.InstantCast)
                        && SpellData.CantCancelWhileWindingUp))
            {
                if (!SpellData.Flags.HasFlag(SpellDataFlags.InstantCast))
                {
                    CastInfo.Owner.StopMovement();

                    // TODO: Verify if we should move this outside of this TriggersSpellCasts if statement.
                    CastInfo.Owner.UpdateMoveOrder(OrderType.CastSpell, true);

                    if (Script.ScriptMetadata.AutoFaceDirection)
                    {
                        var goingTo = end - CastInfo.Owner.Position;

                        if (unit != null)
                        {
                            goingTo = unit.Position - CastInfo.Owner.Position;
                        }

                        var dirTemp = Vector2.Normalize(goingTo);
                        CastInfo.Owner.FaceDirection(new Vector3(dirTemp.X, 0, dirTemp.Y), false);
                    }
                }
            }

            // If we are supposed to automatically cast a skillshot for this spell, then calculate the proper end position before casting.
            if (Script.ScriptMetadata.MissileParameters != null && Script.ScriptMetadata.MissileParameters.Type == MissileType.Circle)
            {
                var targetPos = ApiFunctionManager.GetPointFromUnit(CastInfo.Owner, GetCurrentCastRange());
                CastInfo.TargetPosition = new Vector3(targetPos.X, _game.Map.NavigationGrid.GetHeightAtLocation(targetPos), targetPos.Y);
                // TODO: Verify if we should also override TargetPositionEnd (probably not due to things like Viktor E).
            }

            if (CastInfo.IsAutoAttack && CastInfo.Owner.IsMelee)
            {
                _attackType = AttackType.ATTACK_TYPE_MELEE;
            }

            if (CastInfo.Targets.Count > 0 && CastInfo.Targets[0].Unit != null && CastInfo.Targets[0].Unit != CastInfo.Owner)
            {
                if (Script.ScriptMetadata.AutoFaceDirection)
                {
                    ApiFunctionManager.FaceDirection(CastInfo.Targets[0].Unit.Position, CastInfo.Owner);
                }
            }

            if (CastInfo.IsAutoAttack || CastInfo.UseAttackCastTime)
            {
                // We assume it is already an attack.
                int index = CastInfo.SpellSlot - 64;
                if (CastInfo.SpellSlot >= 45 && CastInfo.SpellSlot <= 60)
                {
                    // Extra Spells which UseAttackCastTime just use the base auto attack's cast time.
                    index = 0;
                }

                float autoAttackTotalTime = GlobalData.GlobalCharacterDataConstants.AttackDelay * (1.0f + CastInfo.Owner.CharData.BasicAttacks[0].AttackDelayOffsetPercent);
                CastInfo.DesignerCastTime = autoAttackTotalTime * (GlobalData.GlobalCharacterDataConstants.AttackDelayCastPercent + CastInfo.Owner.CharData.BasicAttacks[index].AttackDelayCastOffsetPercent);

                if (CastInfo.IsAutoAttack)
                {
                    if (!CastInfo.IsSecondAutoAttack)
                    {
                        _game.PacketNotifier.NotifyBasic_Attack_Pos(CastInfo.Owner, CastInfo.Targets[0].Unit, CastInfo.MissileNetID, CastInfo.Owner.IsNextAutoCrit);
                    }
                    else
                    {
                        _game.PacketNotifier.NotifyBasic_Attack(CastInfo.Owner, CastInfo.Targets[0].Unit, CastInfo.MissileNetID, CastInfo.Owner.IsNextAutoCrit, CastInfo.Owner.HasMadeInitialAttack);
                    }
                }

                if (CastInfo.UseAttackCastTime)
                {
                    // TODO: Verify
                    CastInfo.DesignerTotalTime = CastInfo.DesignerCastTime + trueChannel;
                }
            }

            if (CastInfo.Targets.Count > 0 && CastInfo.Targets[0].Unit != null && CastInfo.Targets[0].Unit != CastInfo.Owner)
            {
                _game.PacketNotifier.NotifyS2C_UnitSetLookAt(CastInfo.Owner, CastInfo.Targets[0].Unit, _attackType);
            }

            if (!CastInfo.IsAutoAttack)
            {
                if(SpellData.MaxAmmo > 1)
                {
                    CurrentAmmo--;
                }

                _game.PacketNotifier.NotifyNPC_CastSpellAns(this);
            }

            if (CastInfo.DesignerCastTime > 0)
            {
                if (Script.ScriptMetadata.TriggersSpellCasts)
                {
                    ApiEventManager.OnSpellCast.Publish(this);
                }

                if (CastInfo.IsAutoAttack)
                {
                    ApiEventManager.OnPreAttack.Publish(CastInfo.Owner, this);
                }

                if (!CastInfo.UseAttackCastDelay)
                {
                    if (!SpellData.Flags.HasFlag(SpellDataFlags.InstantCast))
                    {
                        State = SpellState.STATE_CASTING;
                    }
                    else
                    {
                        FinishCasting();
                    }
                }
                else
                {
                    State = SpellState.STATE_CASTING;
                }
                CurrentCastTime = CastInfo.DesignerCastTime;
            }
            else
            {
                FinishCasting();
            }

            return true;
        }

        public bool Cast(CastInfo castInfo, bool cast)
        {
            if (castInfo == null || castInfo.Targets == null || castInfo.Targets.Count == 0 || castInfo.Targets[0] == null)
            {
                return false;
            }
            var start = new Vector2(castInfo.TargetPosition.X, castInfo.TargetPosition.Z);
            var end = new Vector2(castInfo.TargetPositionEnd.X, castInfo.TargetPositionEnd.Z);
            if (!ValidateCastInput(castInfo, start, end, castInfo.Targets[0].Unit, false)
                || !IsFinite(castInfo.TargetPosition.Y) || !IsFinite(castInfo.TargetPositionEnd.Y))
            {
                return false;
            }
            if (cast)
            {
                var recastResult = TryScriptRecast(start, end, castInfo.Targets[0].Unit, out var handledRecast);
                if (handledRecast) return recastResult;
                if (!ValidateCastInput(castInfo, start, end, castInfo.Targets[0].Unit, true)) return false;
            }
            CastInfo = castInfo;
            var manaCost = GetCastManaCost(CastInfo);

            try
            {
                Script.OnSpellPreCast(CastInfo.Owner, this, castInfo.Targets[0].Unit, start, end);
            }
            catch(Exception e)
            {
                _logger.Error(null, e);
            }

            var stats = CastInfo.Owner.Stats;

            if (cast)
            {
                if (State != SpellState.STATE_READY)
                {
                    return false;
                }

                if (_game.Config.GameFeatures.HasFlag(FeatureFlags.EnableManaCosts))
                {
                    stats.CurrentMana -= manaCost;
                }
            }

            CastInfo.MissileNetID = _networkIdManager.GetNewNetId();

            CastInfo.ExtraCastTime = 0.0f; // TODO: Unhardcode
            CastInfo.Cooldown = GetCooldown();
            CastInfo.StartCastTime = 0.0f; // TODO: Unhardcode

            var trueChannel = SpellData.ChannelDuration[CastInfo.SpellLevel];
            if (Script.ScriptMetadata.ChannelDuration > 0)
            {
                trueChannel = Script.ScriptMetadata.ChannelDuration;
            }

            // For things like Garen Q, Leona Q, and TF W (and probably more)
            if (SpellData.ConsideredAsAutoAttack || SpellData.UseAutoattackCastTime || CastInfo.UseAttackCastDelay) // TODO: Verify
            {
                CastInfo.IsAutoAttack = false;
                CastInfo.DesignerCastTime = SpellData.GetCharacterAttackCastDelay(CastInfo.AttackSpeedModifier, CastInfo.Owner.CharData.BasicAttacks[0].AttackDelayOffsetPercent, CastInfo.Owner.CharData.BasicAttacks[0].AttackDelayCastOffsetPercent, CastInfo.Owner.CharData.BasicAttacks[0].AttackDelayCastOffsetPercentAttackSpeedRatio);
                CastInfo.DesignerTotalTime = SpellData.GetCharacterAttackDelay(CastInfo.AttackSpeedModifier, CastInfo.Owner.CharData.BasicAttacks[0].AttackDelayOffsetPercent);
                CastInfo.UseAttackCastDelay = true;
            }
            else
            {
                CastInfo.DesignerCastTime = SpellData.GetCastTime();
                CastInfo.DesignerTotalTime = CastInfo.DesignerCastTime + trueChannel;
            }

            if (SpellData.OverrideCastTime > 0)
            {
                CastInfo.DesignerCastTime = SpellData.OverrideCastTime;
                CastInfo.DesignerTotalTime = SpellData.OverrideCastTime + trueChannel;
            }

            if (Script.ScriptMetadata.CastTime > 0)
            {
                CastInfo.DesignerCastTime = Script.ScriptMetadata.CastTime;
                CastInfo.DesignerTotalTime = Script.ScriptMetadata.CastTime + trueChannel;
            }

            // Otherwise, use the normal auto attack setup
            if (CastInfo.IsAutoAttack)
            {
                CastInfo.UseAttackCastTime = true;
                CastInfo.AmmoUsed = 0; // TODO: Verify
                CastInfo.AmmoRechargeTime = 0; // TODO: Verify
                CastInfo.IsSecondAutoAttack = CastInfo.Owner.HasMadeInitialAttack;
            }
            else
            {
                CastInfo.AmmoUsed = 1; // TODO: Verify
                CastInfo.AmmoRechargeTime = CurrentCooldown; // TODO: Verify
            }

            // TODO: implement check for IsForceCastingOrChannel and IsOverrideCastPosition
            if (SpellData.CastType == (int)CastType.CAST_TargetMissile
             || SpellData.CastType == (int)CastType.CAST_ChainMissile)
            {
                // TODO: Verify
                CastInfo.IsClickCasted = true;
            }

            // TODO: Verify
            _attackType = AttackType.ATTACK_TYPE_RADIAL;

            if (cast && (!CastInfo.IsAutoAttack && !SpellData.IsToggleSpell
                        || (!SpellData.NoWinddownIfCancelled
                        && !SpellData.Flags.HasFlag(SpellDataFlags.InstantCast)
                        && SpellData.CantCancelWhileWindingUp)))
            {
                if (Script.ScriptMetadata.TriggersSpellCasts || SpellData.ChannelDuration[CastInfo.SpellLevel] > 0 || Script.ScriptMetadata.ChannelDuration > 0)
                {
                    if (!SpellData.Flags.HasFlag(SpellDataFlags.InstantCast))
                    {
                        CastInfo.Owner.StopMovement();

                        // TODO: Verify if we should move this outside of this TriggersSpellCasts if statement.
                        CastInfo.Owner.UpdateMoveOrder(OrderType.CastSpell, true);
                    }

                    if (Script.ScriptMetadata.AutoFaceDirection)
                    {
                        var goingTo = end - CastInfo.Owner.Position;

                        if (CastInfo.Targets[0].Unit != null)
                        {
                            goingTo = CastInfo.Targets[0].Unit.Position - CastInfo.Owner.Position;
                        }

                        var dirTemp = Vector2.Normalize(goingTo);
                        CastInfo.Owner.FaceDirection(new Vector3(dirTemp.X, 0, dirTemp.Y), false);
                    }
                }
            }

            if (CastInfo.IsAutoAttack && CastInfo.Owner.IsMelee)
            {
                _attackType = AttackType.ATTACK_TYPE_MELEE;
            }

            if (cast && CastInfo.Targets[0].Unit != null && CastInfo.Targets[0].Unit != CastInfo.Owner)
            {
                if (Script.ScriptMetadata.AutoFaceDirection)
                {
                    ApiFunctionManager.FaceDirection(CastInfo.Targets[0].Unit.Position, CastInfo.Owner);
                }
            }

            if (CastInfo.IsAutoAttack || CastInfo.UseAttackCastTime)
            {
                // We assume it is already an attack.
                int index = CastInfo.SpellSlot - 64;
                if (CastInfo.SpellSlot >= 45 && CastInfo.SpellSlot <= 60)
                {
                    // Extra Spells which UseAttackCastTime just use the base auto attack's cast time.
                    index = 0;
                }

                float autoAttackTotalTime = GlobalData.GlobalCharacterDataConstants.AttackDelay * (1.0f + CastInfo.Owner.CharData.BasicAttacks[0].AttackDelayOffsetPercent);
                CastInfo.DesignerCastTime = autoAttackTotalTime * (GlobalData.GlobalCharacterDataConstants.AttackDelayCastPercent + CastInfo.Owner.CharData.BasicAttacks[index].AttackDelayCastOffsetPercent);

                // TODO: Verify if this should be affected by cast variable.
                if (CastInfo.IsAutoAttack)
                {
                    if (!CastInfo.IsSecondAutoAttack)
                    {
                        _game.PacketNotifier.NotifyBasic_Attack_Pos(CastInfo.Owner, CastInfo.Targets[0].Unit, CastInfo.MissileNetID, CastInfo.Owner.IsNextAutoCrit);
                    }
                    else
                    {
                        _game.PacketNotifier.NotifyBasic_Attack(CastInfo.Owner, CastInfo.Targets[0].Unit, CastInfo.MissileNetID, CastInfo.Owner.IsNextAutoCrit, CastInfo.Owner.HasMadeInitialAttack);
                    }
                }

                if (CastInfo.UseAttackCastTime)
                {
                    // TODO: Verify
                    CastInfo.DesignerTotalTime = CastInfo.DesignerCastTime + trueChannel;
                }
            }

            if (cast && CastInfo.Targets[0].Unit != null && CastInfo.Targets[0].Unit != CastInfo.Owner)
            {
                _game.PacketNotifier.NotifyS2C_UnitSetLookAt(CastInfo.Owner, CastInfo.Targets[0].Unit, _attackType);
            }

            if (cast)
            {
                if (!CastInfo.IsAutoAttack)
                {
                    _game.PacketNotifier.NotifyNPC_CastSpellAns(this);
                }

                if (CastInfo.DesignerCastTime > 0)
                {
                    if (Script.ScriptMetadata.TriggersSpellCasts)
                    {
                        ApiEventManager.OnSpellCast.Publish(this);
                    }

                    if (CastInfo.IsAutoAttack)
                    {
                        ApiEventManager.OnPreAttack.Publish(CastInfo.Owner, this);
                    }

                    if (!CastInfo.UseAttackCastDelay)
                    {
                        if (!SpellData.Flags.HasFlag(SpellDataFlags.InstantCast))
                        {
                            State = SpellState.STATE_CASTING;
                        }
                        else
                        {
                            FinishCasting();
                        }
                    }
                    else
                    {
                        State = SpellState.STATE_CASTING;
                    }
                    CurrentCastTime = CastInfo.DesignerCastTime;
                }
                else
                {
                    FinishCasting();
                }
            }
            else
            {
                if (Script.ScriptMetadata.MissileParameters != null)
                {
                    CreateSpellMissile();
                }

                if (Script.ScriptMetadata.SectorParameters != null)
                {
                    CreateSpellSector();
                }
            }

            return true;
        }

        public void Channel()
        {
            State = SpellState.STATE_CHANNELING;
            CurrentChannelDuration = SpellData.ChannelDuration[CastInfo.SpellLevel];

            if (Script.ScriptMetadata.ChannelDuration > 0)
            {
                CurrentChannelDuration = Script.ScriptMetadata.ChannelDuration;
            }
            if (CastInfo.SpellSlot == (byte)SpellSlotType.BluePillSlot)
                CurrentChannelDuration = Math.Max(0, CurrentChannelDuration - CastInfo.Owner.Stats.RecallChannelReduction);

            if (CurrentChannelDuration > 0)
            {
                CastInfo.Owner.SetChannelSpell(this);
            }

            if (!SpellData.CanMoveWhileChanneling)
            {
                CastInfo.Owner.StopMovement();
            }

            ApiEventManager.OnSpellChannel.Publish(this);
        }

        public void ChannelCancelCheck()
        {
            if (CastInfo.Owner.IsDead)
            {
                CastInfo.Owner.StopChanneling(ChannelingStopCondition.Cancel, ChannelingStopSource.Die);
                return;
            }

            // TODO: Verify if this should only be checked at the start of channeling.
            if (CastInfo.Owner.MovementParameters != null)
            {
                CastInfo.Owner.StopChanneling(ChannelingStopCondition.Cancel, ChannelingStopSource.Move);
            }

            // TODO: Verify if Taunted should be handled by the Taunt buff script instead.
            var status = CastInfo.Owner.Status;
            if (status.HasFlag(StatusFlags.Charmed)
            || status.HasFlag(StatusFlags.Feared)
            || status.HasFlag(StatusFlags.Silenced)
            || status.HasFlag(StatusFlags.Stunned)
            || status.HasFlag(StatusFlags.Suppressed)
            || status.HasFlag(StatusFlags.Taunted))
            {
                CastInfo.Owner.StopChanneling(ChannelingStopCondition.Cancel, ChannelingStopSource.StunnedOrSilencedOrTaunted);
            }

            if (CastInfo.Targets.Count <= 0 || CastInfo.Targets[0].Unit == null)
            {
                CastInfo.Owner.StopChanneling(ChannelingStopCondition.Cancel, ChannelingStopSource.LostTarget);
                return;
            }

            // Uncancellable
            if (SpellData.CantCancelWhileChanneling)
            {
                return;
            }

            if (CastInfo.Targets[0].Unit != null)
            {
                var spellTarget = CastInfo.Targets[0].Unit;

                if (!CanKeepCastTarget(spellTarget))
                {
                    CastInfo.Owner.StopChanneling(ChannelingStopCondition.Cancel, ChannelingStopSource.LostTarget);
                    return;
                }
            }

            // TODO: ChannelingStopSource.HeroReincarnate

            var order = CastInfo.Owner.MoveOrder;
            if (!SpellData.CanMoveWhileChanneling
            && (order == OrderType.MoveTo
                || order == OrderType.AttackMove
                || order == OrderType.PetHardMove))
            {
                if (order == OrderType.MoveTo
                || order == OrderType.AttackMove
                || order == OrderType.PetHardMove)
                {
                    CastInfo.Owner.StopChanneling(ChannelingStopCondition.Cancel, ChannelingStopSource.Move);
                    return;
                }
            }

            if (order == OrderType.AttackTo
            || order == OrderType.AttackTerrainOnce
            || order == OrderType.AttackTerrainSustained
            || order == OrderType.PetHardAttack)
            {
                CastInfo.Owner.StopChanneling(ChannelingStopCondition.Cancel, ChannelingStopSource.Attack);
                return;
            }

            var castSpell = CastInfo.Owner.GetCastSpell();
            if (castSpell != null
            && !castSpell.SpellData.DoesntBreakChannels
            && order == OrderType.CastSpell)
            {
                CastInfo.Owner.StopChanneling(ChannelingStopCondition.Cancel, ChannelingStopSource.Casting);
                return;
            }

            // TODO: ChannelingStopSource.Unknown
        }

        public void StopChanneling(ChannelingStopCondition condition, ChannelingStopSource reason)
        {
            if (State != SpellState.STATE_CHANNELING && CastInfo.Owner.ChannelSpell != this)
            {
                return;
            }
            if (condition == ChannelingStopCondition.Cancel)
            {
                if (CastInfo.Owner.ChannelSpell == this)
                {
                    CastInfo.Owner.SetChannelSpell(null);
                }
                CurrentChannelDuration = 0;
                State = SpellState.STATE_COOLDOWN;
                CurrentCooldown = GetCooldown();
                CastInfo.Owner.UpdateMoveOrder(OrderType.Hold, true);
                _game.PacketNotifier.NotifyNPC_InstantStop_Attack(CastInfo.Owner, false);
                if (CastInfo.SpellSlot < (byte)SpellSlotType.SummonerSpellSlots)
                {
                    _game.PacketNotifier.NotifyCHAR_SetCooldown(CastInfo.Owner, CastInfo.SpellSlot, CurrentCooldown, GetCooldown());
                }
                // Settle the state first so cancellation callbacks cannot re-enter
                // the same active channel. An explicit script refund can override
                // this default cooldown through SetCooldown.
                ApiEventManager.OnSpellChannelCancel.Publish(this, reason);
                return;
            }

            FinishChanneling();
        }

        public void FinishCasting()
        {
            if (CastInfo.IsAutoAttack)
            {
                ApiEventManager.OnLaunchAttack.Publish(CastInfo.Owner, this);
            }

            if (CastInfo.IsAutoAttack || CastInfo.UseAttackCastTime)
            {
                CastInfo.Owner.HasAutoAttacked = true;
                if (!CastInfo.Owner.HasMadeInitialAttack)
                {
                    CastInfo.Owner.HasMadeInitialAttack = true;
                }
                if (!CastInfo.Owner.IsMelee)
                {
                    if (HasEmptyScript)
                    {
                        CreateSpellMissile(new MissileParameters
                        {
                            Type = MissileType.Target
                        });
                    }
                }
                else
                {
                    ApplyEffects(CastInfo.Targets[0].Unit);
                    CastInfo.Owner.AutoAttackHit(CastInfo.Targets[0].Unit, CastInfo.Targets[0].HitResult == HitResult.HIT_Critical);
                }

                State = SpellState.STATE_READY;
            }
            else
            {
                if (SpellData.ChannelDuration[CastInfo.SpellLevel] <= 0)
                {
                    State = SpellState.STATE_COOLDOWN;

                    CurrentCooldown = GetCooldown();

                    if (CastInfo.SpellSlot < 4)
                    {
                        _game.PacketNotifier.NotifyCHAR_SetCooldown(CastInfo.Owner, CastInfo.SpellSlot, CurrentCooldown, GetCooldown());
                    }
                }
            }

            if (Script.ScriptMetadata.MissileParameters != null)
            {
                CreateSpellMissile();
            }

            if (Script.ScriptMetadata.SectorParameters != null)
            {
                CreateSpellSector();
            }

            if (CastInfo.Owner.GetCastSpell() == this)
            {
                CastInfo.Owner.SetCastSpell(null);
            }

            if (CastInfo.Owner.SpellToCast != null && CastInfo.Owner.SpellToCast == this)
            {
                CastInfo.Owner.SetSpellToCast(null, Vector2.Zero);
            }

            // Updates move order before script PostCast so teleports are sent to clients correctly (not sent if MoveOrder == CastSpell).
            if (SpellData.Flags.HasFlag(SpellDataFlags.InstantCast))
            {
                if (!CastInfo.Owner.IsPathEnded())
                {
                    CastInfo.Owner.UpdateMoveOrder(OrderType.MoveTo, true);
                }
                if (CastInfo.Owner.TargetUnit != null)
                {
                    CastInfo.Owner.UpdateMoveOrder(OrderType.AttackTo, true);
                }
            }
            else
            {
                // TODO: Verify
                CastInfo.Owner.UpdateMoveOrder(OrderType.Hold, true);
            }

            if (Script.ScriptMetadata.TriggersSpellCasts)
            {
                ApiEventManager.OnSpellPostCast.Publish(this);
            }
        }

        public void FinishChanneling()
        {
            State = SpellState.STATE_COOLDOWN;

            if (CastInfo.Owner.ChannelSpell == this)
            {
                CastInfo.Owner.SetChannelSpell(null);
            }

            CastInfo.Owner.UpdateMoveOrder(OrderType.Hold, true);

            ApiEventManager.OnSpellPostChannel.Publish(this);

            CurrentCooldown = GetCooldown();

            if (CastInfo.SpellSlot < 4)
            {
                _game.PacketNotifier.NotifyCHAR_SetCooldown(CastInfo.Owner, CastInfo.SpellSlot, CurrentCooldown, GetCooldown());
            }
        }

        public void Deactivate()
        {
            CastInfo.Targets.Clear();
            ResetSpellCast();
            SetSpellToggle(false);
            if (CastInfo.Owner.GetCastSpell() == this)
            {
                CastInfo.Owner.SetCastSpell(null);
            }
            if (CastInfo.Owner.ChannelSpell == this)
            {
                CastInfo.Owner.SetChannelSpell(null);
            }
            if (CastInfo.Owner.SpellToCast == this)
            {
                CastInfo.Owner.SetSpellToCast(null, Vector2.Zero);
            }

            try
            {
                Script.OnDeactivate(CastInfo.Owner, this);
            }
            catch(Exception e)
            {
                _logger.Error(null, e);
            }
        }

        /// <summary>
        /// Creates a spell missile with the given parameters.
        /// </summary>
        /// <param name="parameters">Parameters of the missile.</param>
        public SpellMissile CreateSpellMissile(MissileParameters parameters)
        {
            // A target can die during an uncancellable windup. Complete the
            // cast's normal resource/cooldown path without a targetless homing
            // missile. Circle/line missiles still use their location endpoint.
            if (parameters.Type == MissileType.Target && (CastInfo.Targets == null
                || CastInfo.Targets.Count == 0 || CastInfo.Targets[0].Unit == null
                || CastInfo.Targets[0].Unit.IsDead || CastInfo.Targets[0].Unit.IsToRemove()))
            {
                return null;
            }
            if (CastInfo.MissileNetID == 0)
            {
                return null;
            }

            var netId = CastInfo.MissileNetID;

            if (_game.ObjectManager.GetObjectById(netId) != null)
            {
                netId = _game.NetworkIdManager.GetNewNetId();
            }

            bool isServerOnly = SpellData.MissileEffect != "";

            SpellMissile p = null;

            switch (parameters.Type)
            {
                case MissileType.Target:
                {
                    p = new SpellMissile(
                        _game,
                        (int)SpellData.LineWidth,
                        this,
                        CastInfo,
                        SpellData.MissileSpeed,
                        SpellData.Flags,
                        netId,
                        isServerOnly
                    );
                    break;
                }
                case MissileType.Chained:
                {
                    p = new SpellChainMissile(
                        _game,
                        (int)SpellData.LineWidth,
                        this,
                        CastInfo,
                        parameters,
                        SpellData.MissileSpeed,
                        SpellData.Flags,
                        netId,
                        isServerOnly
                    );
                    break;
                }
                case MissileType.Circle:
                {
                    p = new SpellCircleMissile(
                        _game,
                        (int)SpellData.LineWidth,
                        this,
                        CastInfo,
                        SpellData.MissileSpeed,
                        parameters.OverrideEndPosition,
                        SpellData.Flags,
                        netId,
                        isServerOnly
                    );
                    break;
                }
                case MissileType.Arc:
                {
                    p = new SpellLineMissile(
                        _game,
                        (int)SpellData.LineWidth,
                        this,
                        CastInfo,
                        SpellData.MissileSpeed,
                        parameters.OverrideEndPosition,
                        SpellData.Flags,
                        netId,
                        isServerOnly
                    );
                    break;
                }
            }

            // If the position is the same as the destination, the server will have destroyed the missile before notifying of creation, causing the client to crash.
            // TODO: Make a better check.
            if (p == null || (p is SpellCircleMissile c && c.Position == c.Destination)
                || p.Position == p.GetTargetPosition())
            {
                return null;
            }

            _game.ObjectManager.AddObject(p);

            ApiEventManager.OnLaunchMissile.Publish(this, p);

            //_game.PacketNotifier.NotifyMissileReplication(p);

            // TODO: Verify when NotifyForceCreateMissile should be used instead.

            return p;
        }

        /// <summary>
        /// Creates a spell missile using this spell's script for the parameters.
        /// </summary>
        public SpellMissile CreateSpellMissile()
        {
            return CreateSpellMissile(Script.ScriptMetadata.MissileParameters);
        }

        /// <summary>
        /// Creates a spell sector with the given parameters.
        /// </summary>
        /// <param name="parameters">Parameters of the sector.</param>
        public SpellSector CreateSpellSector(SectorParameters parameters)
        {
            if (CastInfo.MissileNetID == 0)
            {
                return null;
            }

            var netId = CastInfo.MissileNetID;

            if (_game.ObjectManager.GetObjectById(netId) != null)
            {
                netId = _game.NetworkIdManager.GetNewNetId();
            }

            SpellSector s = null;

            switch (parameters.Type)
            {
                case SectorType.Area:
                {
                    s = new SpellSector(
                        _game,
                        parameters,
                        this,
                        CastInfo,
                        netId
                    );
                    break;
                }
                case SectorType.Cone:
                {
                    s = new SpellSectorCone(
                        _game,
                        parameters,
                        this,
                        CastInfo,
                        netId
                    );
                    break;
                }
                case SectorType.Polygon:
                {
                    s = new SpellSectorPolygon(
                        _game,
                        parameters,
                        this,
                        CastInfo,
                        netId
                    );
                    break;
                }
                case SectorType.Ring:
                {
                    // TODO
                    break;
                }
            }

            _game.ObjectManager.AddObject(s);

            ApiEventManager.OnCreateSector.Publish(this, s);

            // TODO: Verify when NotifyForceCreateMissile should be used instead.

            return s;
        }

        /// <summary>
        /// Creates a spell sector using this spell's script for the parameters.
        /// </summary>
        public SpellSector CreateSpellSector()
        {
            return CreateSpellSector(Script.ScriptMetadata.SectorParameters);
        }

        public float GetCooldown()
        {
            if (_game.Config.GameFeatures.HasFlag(FeatureFlags.EnableCooldowns))
            {
                var cd = SpellData.Cooldown[CastInfo.SpellLevel];
                cd *= GetCooldownMultiplier();
                return cd;
            }

            return 0.0f;
        }

        public float GetAmmoRechageTime()
        {
            var cd = SpellData.AmmoRechargeTime[CastInfo.SpellLevel - 1];

            cd *= GetCooldownMultiplier();

            return cd;
        }

        // Cooldown reduction is stored as a positive fraction. Summoners and
        // activated inventory items have their own reduction, not ability CDR.
        private float GetCooldownMultiplier()
        {
            var slot = CastInfo.SpellSlot;
            var stats = CastInfo.Owner.Stats;
            if (slot == 4 || slot == 5) return 1 - Math.Clamp(stats.SummonerCooldownReduction, 0, 1);
            if (slot >= 6 && slot <= 12) return 1 - Math.Clamp(stats.ItemCooldownReduction, 0, 1);
            return Script.ScriptMetadata.CooldownIsAffectedByCDR ? 1 - stats.EffectiveCooldownReduction : 1;
        }

        public void AddAmmo(int ammount = 1)
        {
            CurrentAmmo = Math.Min(CurrentAmmo + ammount, SpellData.MaxAmmo);
            CurrentAmmoCooldown = GetAmmoRechageTime();


            _game.PacketNotifier.NotifyS2C_AmmoUpdate(this);
        }

        public float GetCurrentCastRange()
        {
            if (_overrrideCastRange > 0)
            {
                return _overrrideCastRange * (CastInfo.SpellSlot == 12 ? 1 + CastInfo.Owner.Stats.TrinketCastRangeBonus : 1);
            }

            float castRange = SpellData.CastRange[0];

            if (CastInfo.SpellLevel == 0)
            {
                return castRange * (CastInfo.SpellSlot == 12 ? 1 + CastInfo.Owner.Stats.TrinketCastRangeBonus : 1);
            }

            if (CastInfo.SpellLevel > 0)
            {
                for (int i = 1; i < SpellData.CastRange.Length - 1; i++)
                {
                    if (SpellData.CastRange[i] > castRange && CastInfo.SpellLevel == i)
                    {
                        castRange = SpellData.CastRange[i];
                    }
                }
            }

            return castRange * (CastInfo.SpellSlot == 12 ? 1 + CastInfo.Owner.Stats.TrinketCastRangeBonus : 1);
        }

        public string GetStringForSlot()
        {
            return CastInfo.SpellSlot switch
            {
                0 => "Q",
                1 => "W",
                2 => "E",
                3 => "R",
                62 => "Passive",
                var n when (n <= 81 && n >= 64) => "Attack",
                _ => "undefined"
            };
        }

        public void LevelUp()
        {
            if (CastInfo.SpellLevel <= 5)
            {
                ++CastInfo.SpellLevel;
            }

            if (CastInfo.SpellSlot < 4)
            {
                CastInfo.Owner.Stats.ManaCost[CastInfo.SpellSlot] = SpellData.ManaCost[CastInfo.SpellLevel];
            }
        }

        public void LowerCooldown(float lowerValue)
        {
            SetCooldown(CurrentCooldown - lowerValue, true);
        }

        public void ResetSpellCast()
        {
            State = SpellState.STATE_READY;
            CurrentCastTime = 0;
            CurrentChannelDuration = 0;
            CurrentDelayTime = 0;
        }

        /// <summary>
        /// Adds the specified unit to the list of targets for this spell.
        /// </summary>
        /// <param name="target">Unit to remove.</param>
        public void AddTarget(AttackableUnit target)
        {
            CastInfo.AddTarget(target);

            if ((State == SpellState.STATE_CASTING || State == SpellState.STATE_CHANNELING)
                && CastInfo.Targets.Count == 0)
            {
                RefreshCurrentTarget();
            }
        }

        /// <summary>
        /// Removes the specified unit from the list of targets for this spell.
        /// </summary>
        /// <param name="target">Unit to remove.</param>
        public void RemoveTarget(AttackableUnit target)
        {
            if (!CastInfo.RemoveTarget(target))
            {
                return;
            }

            if ((State == SpellState.STATE_CASTING || State == SpellState.STATE_CHANNELING)
                && CastInfo.Targets.Count > 0
                && CastInfo.Targets[0].Unit != null)
            {
                RefreshCurrentTarget();
            }
            else
            {
                if (State == SpellState.STATE_CASTING)
                {
                    CastCancelCheck();
                }
                if (State == SpellState.STATE_CHANNELING)
                {
                    ChannelCancelCheck();
                }
            }
        }

        /// <summary>
        /// Sets the current target of this spell to the given unit.
        /// </summary>
        /// <param name="target">Unit to target.</param>
        public void SetCurrentTarget(AttackableUnit target)
        {
            if (target != null && target != CastInfo.Owner)
            {
                CastInfo.SetTarget(target, 0);
                RefreshCurrentTarget();
            }
        }

        private void RefreshCurrentTarget()
        {
            if (CastInfo.IsAutoAttack)
            {
                CastInfo.Owner.SetTargetUnit(CastInfo.Targets[0].Unit, true);

                ApiEventManager.OnPreAttack.Publish(CastInfo.Owner, this);

                if (!CastInfo.IsSecondAutoAttack)
                {
                    _game.PacketNotifier.NotifyBasic_Attack_Pos(CastInfo.Owner, CastInfo.Targets[0].Unit, CastInfo.MissileNetID, CastInfo.Owner.IsNextAutoCrit);
                }
                else
                {
                    _game.PacketNotifier.NotifyBasic_Attack(CastInfo.Owner, CastInfo.Targets[0].Unit, CastInfo.MissileNetID, CastInfo.Owner.IsNextAutoCrit, CastInfo.Owner.HasMadeInitialAttack);
                }
            }

            _game.PacketNotifier.NotifyS2C_UnitSetLookAt(CastInfo.Owner, CastInfo.Targets[0].Unit, _attackType);
        }

        /// <summary>
        /// Toggles the auto cast state for this spell.
        /// </summary>
        public void SetAutocast()
        {
            _game.PacketNotifier.NotifyNPC_SetAutocast(CastInfo.Owner, this);
        }

        /// <summary>
        /// Overrides the normal cast range for this spell. Set to 0 to revert.
        /// </summary>
        /// <param name="newCastRange">Cast range to set.</param>
        public void SetOverrideCastRange(float newCastRange)
        {
            _overrrideCastRange = newCastRange;

            if (CastInfo.Owner is Champion champion)
            {
                var peer = _game.PlayerManager?.GetClientInfoByChampion(champion);
                // OnActivate runs during Champion construction, before the
                // player manager attaches that exact champion to its peer.
                if (peer == null || peer.Champion != champion) return;
                _game.PacketNotifier.NotifyChangeSlotSpellData
                (
                    peer.ClientId,
                    champion,
                    (byte)CastInfo.SpellSlot,
                    ChangeSlotSpellDataType.Range,
                    newRange: newCastRange
                );
            }
        }

        /// <summary>
        /// Sets the cooldown of this spell.
        /// </summary>
        /// <param name="newCd">Cooldown to set.</param>
        /// <param name="ignoreCDR">Whether or not to ignore cooldown reduction.</param>
        public void SetCooldown(float newCd, bool ignoreCDR = false)
        {
            if (newCd <= 0)
            {
                _game.PacketNotifier.NotifyCHAR_SetCooldown(CastInfo.Owner, CastInfo.SpellSlot, 0, 0);
                // Changing the state of the spell to READY during casting prevents the spell from finishing casting, thus locking the player in the move order CastSpell.
                if (State != SpellState.STATE_CASTING && State != SpellState.STATE_CHANNELING)
                {
                    State = SpellState.STATE_READY;
                    CurrentCooldown = 0;
                }
            }
            else
            {
                if (!ignoreCDR)
                {
                    newCd *= GetCooldownMultiplier();
                }

                _game.PacketNotifier.NotifyCHAR_SetCooldown(CastInfo.Owner, CastInfo.SpellSlot, newCd, GetCooldown());
                State = SpellState.STATE_COOLDOWN;
                CurrentCooldown = newCd;
            }
        }

        public void SetLevel(byte toLevel)
        {
            if (toLevel <= 5)
            {
                CastInfo.SpellLevel = toLevel;
            }

            if (CastInfo.SpellSlot < 4)
            {
                CastInfo.Owner.Stats.ManaCost[CastInfo.SpellSlot] = SpellData.ManaCost[CastInfo.SpellLevel];
            }

            if (CastInfo.Owner is Champion champion)
            {
                _game.PacketNotifier.NotifyS2C_SetSpellLevel(_game.PlayerManager.GetClientInfoByChampion(champion).ClientId, champion.NetId, CastInfo.SpellSlot, toLevel);
            }
        }

        public void SetSpellState(SpellState state)
        {
            State = state;
        }


        public void SetSpellToggle(bool toggle)
        {
            Toggle = toggle;

            if (CastInfo.Owner is Champion ch)
            {
                var clientInfo = _game.PlayerManager.GetClientInfoByChampion(ch);
                _game.PacketNotifier.NotifyS2C_UpdateSpellToggle(clientInfo.ClientId, this);
            }
        }

        public void SetToolTipVar<T>(int tipIndex, T value) where T : struct
        {
            ToolTipData.Update(tipIndex, value);

            if (CastInfo.Owner is Champion champ)
            {
                champ.AddToolTipChange(ToolTipData);
            }
        }

        /// <summary>
        /// Called every diff milliseconds to update the spell
        /// </summary>
        public void Update(float diff)
        {
            if (!HasEmptyScript)
            {
                try
                {
                    Script.OnUpdate(diff);
                }
                catch(Exception e)
                {
                    _logger.Error(null, e);
                }
            }

            switch (State)
            {
                case SpellState.STATE_READY:
                    {
                        break;
                    }
                case SpellState.STATE_CASTING:
                    {
                        if (CastCancelCheck())
                        {
                            break;
                        }
                        if (!CastInfo.IsAutoAttack && !CastInfo.UseAttackCastTime)
                        {
                            CurrentCastTime -= diff / 1000.0f;
                            if (CurrentCastTime <= 0)
                            {
                                FinishCasting();
                                if (SpellData.ChannelDuration[CastInfo.SpellLevel] > 0 || Script.ScriptMetadata.ChannelDuration > 0)
                                {
                                    Channel();
                                }
                            }
                        }
                        else
                        {
                            CurrentDelayTime += diff / 1000.0f;
                            if (CurrentDelayTime >= CastInfo.DesignerCastTime / CastInfo.AttackSpeedModifier)
                            {
                                FinishCasting();
                            }
                        }
                        break;
                    }
                case SpellState.STATE_COOLDOWN:
                    {
                        CurrentCooldown -= diff / 1000.0f;
                        if (CurrentCooldown < 0)
                        {
                            State = SpellState.STATE_READY;
                        }
                        break;
                    }
                case SpellState.STATE_CHANNELING:
                    {
                        CurrentChannelDuration -= diff / 1000.0f;
                        ChannelCancelCheck();
                        if (State == SpellState.STATE_CHANNELING && CurrentChannelDuration <= 0)
                        {
                            FinishChanneling();
                        }
                        break;
                    }
            }
            if (CurrentAmmo < SpellData.MaxAmmo && CastInfo.SpellLevel > 0)
            {
                CurrentAmmoCooldown -= diff / 1000.0f;

                if (CurrentAmmoCooldown <= 0)
                {
                    AddAmmo(Script.ScriptMetadata.AmmoPerCharge);
                }
            }
        }
    }
}
