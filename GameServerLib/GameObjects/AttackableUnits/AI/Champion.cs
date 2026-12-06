using System.Collections.Generic;
using System.Numerics;
using GameServerCore.NetInfo;
using GameServerCore.Enums;
using LeagueSandbox.GameServer.GameObjects.StatsNS;
using LeagueSandbox.GameServer.GameObjects.SpellNS;
using LeagueSandbox.GameServer.Inventory;
using LeagueSandbox.GameServer.API;
using LeaguePackets.Game.Events;
using System;
using System.Linq;
using GameServerLib.GameObjects.AttackableUnits;
using GameServerCore.Scripting.CSharp;
using LeagueSandbox.GameServer.Logging;
using log4net;
using LeagueSandbox.GameServer.Content;

namespace LeagueSandbox.GameServer.GameObjects.AttackableUnits.AI
{
    public class Champion : ObjAIBase
    {
        private float _lastChampionHitTime = float.NegativeInfinity;
        private static ILog _logger = LoggerProvider.GetLogger();
        /// <summary>
        /// Player number ordered by the config file.
        /// </summary>
        public int ClientId { get; private set; }
        private uint _playerHitId;
        private readonly Dictionary<Champion, float> _assistContributors = new Dictionary<Champion, float>();
        private readonly Dictionary<Champion, float> _supportContributors = new Dictionary<Champion, float>();
        private bool _deathProcessed;
        private List<ToolTipData> _tipsChanged;
        public Shop Shop { get; protected set; }
        public float RespawnTimer { get; private set; }
        public int DeathSpree { get; set; } = 0;
        public int KillSpree { get; set; } = 0;
        public float GoldFromMinions { get; set; }
        public RuneCollection RuneList { get; }
        public TalentInventory TalentInventory { get; set; }
        public ChampionStats ChampStats { get; private set; } = new ChampionStats();

        public byte SkillPoints { get; set; }

        public override bool SpawnShouldBeHidden => false;

        public List<EventHistoryEntry> EventHistory { get; } = new List<EventHistoryEntry>();

        public Champion(Game game,
                        string model,
                        RuneCollection runeList,
                        TalentInventory talentInventory,
                        ClientInfo clientInfo,
                        uint netId = 0,
                        TeamId team = TeamId.TEAM_BLUE,
                        Stats stats = null)
            : base(game, model, clientInfo.Name, 30, new Vector2(), 1200, clientInfo.SkinNo, netId, team, stats)
        {
            //TODO: Champion.ClientInfo?
            ClientId = clientInfo.ClientId;
            RuneList = runeList;

            TalentInventory = talentInventory;
            Shop = Shop.CreateShop(this, game);

            AddGold(null, GlobalData.ObjAIBaseVariables.StartingGold, false);
            Stats.GoldPerGoldTick.BaseValue = GlobalData.ChampionVariables.AmbientGoldAmount;
            Stats.IsGeneratingGold = false;

            //TODO: automaticaly rise spell levels with CharData.SpellLevelsUp

            Spells[(int)SpellSlotType.SummonerSpellSlots] = new Spell(game, this, clientInfo.SummonerSkills[0], (int)SpellSlotType.SummonerSpellSlots);
            Spells[(int)SpellSlotType.SummonerSpellSlots].LevelUp();
            Spells[(int)SpellSlotType.SummonerSpellSlots + 1] = new Spell(game, this, clientInfo.SummonerSkills[1], (int)SpellSlotType.SummonerSpellSlots + 1);
            Spells[(int)SpellSlotType.SummonerSpellSlots + 1].LevelUp();

            Spells[(int)SpellSlotType.BluePillSlot] = new Spell(game, this,
            _game.ItemManager.GetItemType(_game.Map.MapScript.MapScriptMetadata.RecallSpellItemId).SpellName, (int)SpellSlotType.BluePillSlot);
            Stats.SetSpellEnabled((byte)SpellSlotType.BluePillSlot, true);
            SkillPoints++;

            Replication = new ReplicationHero(this);

            _tipsChanged = new List<ToolTipData>();

            if (clientInfo.PlayerId == -1)
            {
                IsBot = true;
            }
        }

        public void AddGold(AttackableUnit source, float gold, bool notify = true)
        {
            Stats.Gold += gold;
            if (gold > 0 && ChampStats != null) ChampStats.GoldEarned += gold;
            if (notify && source != null)
            {
                _game.PacketNotifier.NotifyUnitAddGold(this, source, gold);
            }
        }

        public override void OnAdded()
        {
            _game.ObjectManager.AddChampion(this);
            base.OnAdded();
            TalentInventory.Initialize(this);

            var bluePill = _itemManager.GetItemType(_game.Map.MapScript.MapScriptMetadata.RecallSpellItemId);
            Inventory.SetExtraItem(7, bluePill);

            // Runes
            RuneList.Initialize(this, _itemManager);
            Stats.SetSummonerSpellEnabled(0, true);
            Stats.SetSummonerSpellEnabled(1, true);

            //Change this to send only a single LevelUp call in case of multiple levels.
            while (Stats.Level < _game.Map.MapScript.MapScriptMetadata.InitialLevel)
            {
                LevelUp(true);
            }
        }

        protected override void OnSpawn(int userId, TeamId team, bool doVision)
        {
            var peerInfo = _game.PlayerManager.GetClientInfoByChampion(this);
            _game.PacketNotifier.NotifyS2C_CreateHero(peerInfo, userId, doVision);
            _game.PacketNotifier.NotifyAvatarInfo(peerInfo, userId);

            bool ownChamp = peerInfo.ClientId == userId;
            if (ownChamp)
            {
                // Buy blue pill
                var itemInstance = Inventory.GetItem(7);
                _game.PacketNotifier.NotifyBuyItem(this, itemInstance);

                // Set spell levels
                foreach (var spell in Spells)
                {
                    var castInfo = spell.Value.CastInfo;
                    if (castInfo.SpellLevel > 0)
                    {
                        // NotifyNPC_UpgradeSpellAns has no effect here
                        _game.PacketNotifier.NotifyS2C_SetSpellLevel(userId, NetId, castInfo.SpellSlot, castInfo.SpellLevel);

                        float currentCD = spell.Value.CurrentCooldown;
                        float totalCD = spell.Value.GetCooldown();
                        if (currentCD > 0)
                        {
                            _game.PacketNotifier.NotifyCHAR_SetCooldown(this, castInfo.SpellSlot, currentCD, totalCD, userId);
                        }
                    }
                }
            }
        }

        public override void OnRemoved()
        {
            base.OnRemoved();
            _game.ObjectManager.RemoveChampion(this);
        }

        public int GetTeamSize()
        {
            var teamSize = 0;
            foreach (var player in _game.Config.Players)
            {
                if (player.Team == Team)
                {
                    teamSize++;
                }
            }
            return teamSize;
        }

        public Vector2 GetSpawnPosition(int index)
        {
            var teamSize = GetTeamSize();

            if (_game.Map.PlayerSpawnPoints[Team].ContainsKey(teamSize))
            {
                return _game.Map.PlayerSpawnPoints[Team][teamSize][index];
            }

            if (_game.Map.PlayerSpawnPoints[Team].ContainsKey(1) && _game.Map.PlayerSpawnPoints[Team][1].ContainsKey(1))
            {
                return _game.Map.PlayerSpawnPoints[Team][1][1];
            }
            //TODO: wrap in try {} catch
            return _game.Map.MapScript.GetFountainPosition(Team);
        }

        public Vector2 GetRespawnPosition()
        {
            //TODO: wrap in try {} catch
            return _game.Map.MapScript.GetFountainPosition(Team);
        }

        public override Spell LevelUpSpell(byte slot)
        {
            if (SkillPoints == 0 || slot >= (byte)SpellSlotType.SummonerSpellSlots
                || !Spells.TryGetValue(slot, out var spell) || spell == null)
            {
                return null;
            }

            // Validate before spending the point, including the configured rank cap.
            if (spell.CastInfo == null || spell.CastInfo.SpellSlot != slot || !CanLevelUpSpell(spell))
            {
                return null;
            }

            SkillPoints--;

            return base.LevelUpSpell(slot);
        }

        public void AddToolTipChange(ToolTipData data)
        {
            if (!_tipsChanged.Contains(data))
            {
                _tipsChanged.Add(data);
            }
        }

        public void ClearToolTipsChanged()
        {
            _tipsChanged.Clear();
        }

        float _goldTimer;
        float _EXPTimer;
        public override void Update(float diff)
        {
            var respawnCountdownWasActive = IsDead && RespawnTimer > 0;
            base.Update(diff);

            if (Stats.IsGeneratingGold && Stats.GoldPerGoldTick.Total > 0)
            {
                _goldTimer -= diff;

                if (_goldTimer <= 0)
                {
                    AddGold(null, Stats.GoldPerGoldTick.Total, false);
                    _goldTimer = GlobalData.ChampionVariables.AmbientGoldInterval;
                }
            }
            else if (!Stats.IsGeneratingGold && _game.GameTime >= GlobalData.ObjAIBaseVariables.AmbientGoldDelay)
            {
                Stats.IsGeneratingGold = true;
                _logger.Debug("Generating Gold!");
            }

            if (_game.GameTime >= GlobalData.ChampionVariables.AmbientXPDelay)
            {
                _EXPTimer -= diff;
                if (_EXPTimer <= 0)
                {
                    AddExperience(GlobalData.ChampionVariables.AmbientXPAmount, false);
                    _EXPTimer = GlobalData.ChampionVariables.AmbientXPInterval;
                }
            }



            if (respawnCountdownWasActive && RespawnTimer > 0)
            {
                RespawnTimer -= diff;
                if (RespawnTimer <= 0)
                {
                    Respawn();
                }
            }

            // TODO: Find out the best way to bulk send these for all champions (tool tip handler?).
            // League sends a single packet detailing every champion's tool tip changes.
            if (_tipsChanged.Count > 0)
            {
                _game.PacketNotifier.NotifyS2C_ToolTipVars(_tipsChanged);
                ClearToolTipsChanged();
            }
        }

        public void Respawn()
        {
            var spawnPos = GetRespawnPosition();
            SetPosition(spawnPos);
            float parToRestore = 0;
            // TODO: Find a better way to do this, perhaps through scripts. Otherwise, make sure all types are accounted for.
            if (Stats.ParType == PrimaryAbilityResourceType.MANA || Stats.ParType == PrimaryAbilityResourceType.Energy || Stats.ParType == PrimaryAbilityResourceType.Wind)
            {
                parToRestore = Stats.ManaPoints.Total;
            }
            Stats.CurrentMana = parToRestore;
            Stats.CurrentHealth = Stats.HealthPoints.Total;
            IsDead = false;
            _deathProcessed = false;
            _assistContributors.Clear();
            _supportContributors.Clear();
            _lastChampionHitTime = float.NegativeInfinity;
            _playerHitId = 0;
            RespawnTimer = -1;
            SetDashingState(false, MoveStopReason.HeroReincarnate);
            _game.PacketNotifier.NotifyHeroReincarnateAlive(this, parToRestore);
            ApiEventManager.OnResurrect.Publish(this);
        }

        /// <summary>Records an enemy's actual damage or successfully applied hostile CC in simulation time.</summary>
        public void RecordAssistContribution(Champion contributor)
        {
            if (_deathProcessed || contributor == null || contributor == this || contributor.Team == Team
                || (contributor.Team != TeamId.TEAM_BLUE && contributor.Team != TeamId.TEAM_PURPLE)) return;
            _assistContributors[contributor] = _game.GameTime;
            var cutoff = _game.GameTime - GlobalData.ChampionVariables.TimerForAssist * 1000f;
            foreach (var support in contributor._supportContributors)
                if (support.Value >= cutoff) _assistContributors[support.Key] = support.Value;
        }

        /// <summary>Records an allied heal/shield/buff. Shield and utility scripts must call this on their beneficiary.</summary>
        public void RecordSupportContribution(Champion contributor)
        {
            if (IsDead || contributor == null || contributor == this || contributor.Team != Team) return;
            _supportContributors[contributor] = _game.GameTime;
        }

        private List<Champion> GetAssistContributors(Champion killer)
        {
            var cutoff = _game.GameTime - GlobalData.ChampionVariables.TimerForAssist * 1000f;
            var contributors = new HashSet<Champion>();
            void Include(Champion participant)
            {
                if (participant == null || participant.Team != killer.Team || !contributors.Add(participant)) return;
                foreach (var support in participant._supportContributors)
                    if (support.Value >= cutoff) Include(support.Key);
            }
            Include(killer);
            foreach (var contribution in _assistContributors)
                if (contribution.Value >= cutoff) Include(contribution.Key);
            contributors.Remove(killer);
            return contributors.OrderBy(c => c.NetId).ToList();
        }

        public bool OnDisconnect()
        {
            this.StopMovement();
            this.SetWaypoints(_game.Map.PathingHandler.GetPath(Position, GetRespawnPosition(), PathfindingRadius));
            this.UpdateMoveOrder(OrderType.MoveTo, true);

            return true;
        }

        public void Recall()
        {
            var spawnPos = GetRespawnPosition();
            TeleportTo(spawnPos.X, spawnPos.Y);
        }

        public void AddExperience(float experience, bool notify = true)
        {
            if (float.IsFinite(experience) && experience > 0)
            {
                Stats.Experience += experience;

                if (notify)
                {
                    _game.PacketNotifier.NotifyUnitAddEXP(this, experience);
                }

                while (Stats.Experience >= _game.Map.MapData.ExpCurve[Stats.Level - 1] && LevelUp()) ;
            }
        }

        public override bool LevelUp(bool force = false)
        {
            var stats = Stats;
            var expMap = _game.Map.MapData.ExpCurve;

            if (force && stats.Level > 0)
            {
                Stats.Experience = expMap[Stats.Level - 1];
            }

            if (stats.Level < _game.Map.MapScript.MapScriptMetadata.MaxLevel && (stats.Level < 1 || (stats.Experience >= expMap[stats.Level - 1])))
            {
                if (stats.Level <= 18)
                {
                    SkillPoints++;
                }
                base.LevelUp(force);
                _logger.Debug($"Player {Name} leveled up to {stats.Level}");

                return true;
            }

            return false;
        }

        public void OnKill(DeathData deathData)
        {
            ApiEventManager.OnKillUnit.Publish(deathData.Killer, deathData);

            if (deathData.Unit is Minion)
            {
                ChampStats.MinionsKilled += 1;
                if (deathData.Unit.Team == TeamId.TEAM_NEUTRAL)
                {
                    ChampStats.NeutralMinionsKilled += 1;
                }

                var gold = deathData.Unit.Stats.GoldGivenOnDeath.Total;
                if (gold <= 0)
                {
                    return;
                }

                AddGold(deathData.Unit, gold);

                if (DeathSpree > 0)
                {
                    GoldFromMinions += gold;
                }

                if (GoldFromMinions >= 1000)
                {
                    GoldFromMinions -= 1000;
                    DeathSpree -= 1;
                }
            }
        }

        public float GetRespawnDelayMilliseconds()
        {
            var mapData = _game.Map.MapData;
            var index = Math.Max(0, Math.Min(Stats.Level - 1, mapData.DeathTimes.Count - 1));
            var seconds = mapData.DeathTimes[index];
            var multiplier = 1f;
            if (mapData.DeathScalingIncrementSeconds > 0)
            {
                var increments = Math.Max(0, Math.Floor((_game.GameTime / 1000f - mapData.DeathScalingStartSeconds)
                    / mapData.DeathScalingIncrementSeconds));
                multiplier = (float)Math.Min(mapData.DeathScalingPercentCap,
                    1 + increments * mapData.DeathScalingPercentIncrease);
            }
            return seconds * multiplier * 1000f;
        }

        private float GetKillExperienceFor(Champion recipient)
        {
            var map = _game.Map.MapData;
            var experience = map.ExpCurve[Stats.Level - 1] * map.BaseExpMultiple;
            var difference = Math.Abs(recipient.Stats.Level - Stats.Level);
            var adjustment = experience * Math.Min(map.LevelDifferenceExpMultiple * difference, map.MinimumExpMultiple);
            return experience + (recipient.Stats.Level > Stats.Level ? -adjustment : adjustment);
        }

        private float GetAssistGoldRatio()
        {
            var seconds = _game.GameTime / 1000f;
            if (seconds < 300f)
                return 0.25f + 0.25f * Math.Clamp((seconds - 90f) / 210f, 0f, 1f);
            return 0.5f + 0.3f * Math.Clamp((seconds - 1200f) / 900f, 0f, 1f);
        }

        public override void Die(DeathData data)
        {
            if (_deathProcessed) return;
            _deathProcessed = true;
            var mapScript = _game.Map.MapScript;
            var metadata = mapScript.MapScriptMetadata;
            var deathTimeReduction = float.IsFinite(Stats.DeathTimeReduction) ? Math.Clamp(Stats.DeathTimeReduction, 0, 1) : 0;
            RespawnTimer = Math.Max(1, GetRespawnDelayMilliseconds() * (1 - deathTimeReduction));
            data.DeathDuration = RespawnTimer / 1000f;
            ChampStats.Deaths++;
            IsDead = true;
            Stats.CurrentHealth = 0;

            ApiEventManager.PublishDeath(_game, this, data);
            // Deactivate each instance, including overlapping stacks, without creating
            // replacement stacks through RemoveBuff. Normal update removes dead entries.
            foreach (var buff in GetBuffs().ToArray())
                if (!buff.BuffScript.BuffMetaData.PersistsThroughDeath) buff.DeactivateBuff();
            ClearShields();
            StopMovement();
            SetTargetUnit(null, true);
            SetDashingState(false, MoveStopReason.Death);
            _game.ObjectManager.StopTargeting(this);

            var killer = data.Killer as Champion;
            if (killer != null && (killer == this || killer.Team == Team)) killer = null;
            if (killer == null && _game.GameTime - _lastChampionHitTime <= 15000f)
                killer = _game.ObjectManager.GetObjectById(_playerHitId) as Champion;
            if (killer != null && (killer == this || killer.Team == Team)) killer = null;
            if (killer == null)
            {
                KillSpree = 0;
                DeathSpree++;
                _assistContributors.Clear();
                _supportContributors.Clear();
                EventHistory.Clear();
                _game.PacketNotifier.NotifyNPC_Hero_Die(data);
                return;
            }

            // The attributed champion must be used by events as well as rewards.
            data.Killer = killer;
            var assists = GetAssistContributors(killer);
            var bountyGold = metadata.ChampionBaseGoldValue;
            if (KillSpree > 1)
                bountyGold = Math.Min(bountyGold * (float)Math.Pow(7f / 6f, KillSpree - 1), metadata.ChampionMaxGoldValue);
            else if (KillSpree == 0 && DeathSpree >= 1)
            {
                bountyGold *= 11f / 12f;
                if (DeathSpree > 1)
                    bountyGold = Math.Max(bountyGold * (float)Math.Pow(0.8f, DeathSpree / 2), metadata.ChampionMinGoldValue);
            }
            var gold = bountyGold;
            if (!mapScript.HasFirstBloodHappened)
            {
                gold += metadata.FirstBloodExtraGold;
                mapScript.HasFirstBloodHappened = true;
            }
            var dieEvent = new OnChampionDie
            {
                OtherNetID = killer.NetId, GoldGiven = gold, AssistCount = assists.Count
            };
            for (var i = 0; i < assists.Count && i < dieEvent.Assists.Length; i++)
                dieEvent.Assists[i] = assists[i].NetId;
            _game.PacketNotifier.NotifyOnEvent(dieEvent, this);
            _game.PacketNotifier.NotifyOnEvent(new OnChampionKill { OtherNetID = NetId }, killer);

            killer.AddExperience(GetKillExperienceFor(killer) / (assists.Count + 1));
            killer.AddGold(this, gold);
            killer.GoldFromMinions = 0;
            killer.ChampStats.Kills++;
            killer.KillSpree++;
            killer.DeathSpree = 0;
            killer.OnKill(data);
            ApiEventManager.OnKill.Publish(killer, data);

            foreach (var assistant in assists)
            {
                assistant.ChampStats.Assists++;
                var difference = assistant.ChampStats.Assists - assistant.ChampStats.Kills;
                var bonus = difference >= 2 ? 15f * Math.Min(difference, 4) : 0f;
                var assistGold = Math.Min(bountyGold,
                    bountyGold * GetAssistGoldRatio() / assists.Count + bonus);
                assistant.AddGold(this, assistGold);
                assistant.AddExperience(GetKillExperienceFor(assistant) / (assists.Count + 1));
                _game.PacketNotifier.NotifyOnEvent(new OnDeathAssist
                {
                    AtTime = _game.GameTime, PercentageOfAssist = 1f / assists.Count,
                    OrginalGoldReward = bountyGold, KillerNetID = killer.NetId, OtherNetID = NetId
                }, assistant);
                ApiEventManager.OnAssist.Publish(assistant, data);
            }

            KillSpree = 0;
            DeathSpree++;
            _assistContributors.Clear();
            _supportContributors.Clear();
            EventHistory.Clear();
            _game.PacketNotifier.NotifyNPC_Hero_Die(data);
        }

        private T CreateEventForHistory<T>(AttackableUnit source, IEventSource sourceScript) where T: ArgsForClient, new()
        {
            if(source == null || sourceScript == null)
            {
                return null;
            }

            var entry = new EventHistoryEntry();
            entry.Timestamp = _game.GameTime / 1000f; // ?
            entry.Count = 1; //TODO: stack?
            entry.Source = source.NetId;
            var e = new T();
            entry.Event = (IEvent)e;

            e.ParentCasterNetID = entry.Source;
            e.OtherNetID = this.NetId;

            e.ScriptNameHash = 1;
            e.ParentScriptNameHash = sourceScript.ScriptNameHash;
            if(sourceScript.ParentScript != null)
            {
                e.ScriptNameHash = sourceScript.ScriptNameHash;
                e.ParentScriptNameHash = sourceScript.ParentScript.ScriptNameHash;
            }
            else if(sourceScript is Buff b && b.OriginSpell != null)
            {
                e.ScriptNameHash = sourceScript.ScriptNameHash;
                e.ParentScriptNameHash = (uint)b.OriginSpell.GetId();
            }

            e.EventSource = 0; // ?
            e.Unknown = 0; // ?
            e.SourceObjectNetID = 0;
            e.Bitfield = 0; // ?

            EventHistory.Add(entry);

            return e;
        }

        public override bool AddBuff(Buff b)
        {
            if(base.AddBuff(b))
            {
                CreateEventForHistory<OnBuff>(b.SourceUnit, b);
                return true;
            }
            return false;
        }

        public override void TakeHeal(AttackableUnit caster, float amount, IEventSource sourceScript = null)
        {
            var healthBefore = Stats.CurrentHealth;
            base.TakeHeal(caster, amount, sourceScript);
            if (Stats.CurrentHealth > healthBefore && caster is Champion supporter)
                RecordSupportContribution(supporter);

            var e = CreateEventForHistory<OnCastHeal>(caster, sourceScript);
            if(e != null)
            {
                e.HealAmmount = Math.Max(0, Stats.CurrentHealth - healthBefore);
            }
        }

        public override void TakeDamage(DamageData damageData, DamageResultType damageText, IEventSource sourceScript = null)
        {
            var wasDead = IsDead;
            base.TakeDamage(damageData, damageText, sourceScript);

            if (!wasDead && damageData.HealthDamage + damageData.AbsorbedDamage > 0
                && damageData.Attacker is Champion attacker && attacker.Team != Team)
            {
                RecordAssistContribution(attacker);
                _lastChampionHitTime = _game.GameTime;
                _playerHitId = attacker.NetId;
            }
            //CORE_INFO("15 second execution timer on you. Do not get killed by a minion, turret or monster!");

            var e = CreateEventForHistory<OnDamageGiven>(damageData.Attacker, sourceScript);
            if(e != null)
            {
                if(damageData.DamageType == DamageType.DAMAGE_TYPE_MAGICAL)
                {
                    e.MagicalDamage = damageData.Damage;
                }
                else if(damageData.DamageType == DamageType.DAMAGE_TYPE_PHYSICAL)
                {
                    e.PhysicalDamage = damageData.Damage;
                }
                else if(damageData.DamageType == DamageType.DAMAGE_TYPE_TRUE)
                {
                    e.TrueDamage = damageData.Damage;
                }
                //TODO: handle mixed damage?
            }
        }

        public void UpdateSkin(int skinNo)
        {
            SkinID = skinNo;
        }

        public void IncrementScore(float points, ScoreCategory scoreCategory, ScoreEvent scoreEvent, bool doCallOut, bool notifyText = true)
        {
            Stats.Points += points;
            var scoreData = new ScoreData(this, points, scoreCategory, scoreEvent, doCallOut);
            _game.PacketNotifier.NotifyS2C_IncrementPlayerScore(scoreData);

            if (notifyText)
            {
                //TODO: Figure out what "Params" is exactly
                _game.PacketNotifier.NotifyDisplayFloatingText(new FloatingTextData(this, $"+{(int)points} Points", FloatTextType.Score, 1073741833), Team);
            }

            ApiEventManager.OnIncrementChampionScore.Publish(scoreData.Owner, scoreData);
        }
    }
}
