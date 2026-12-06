using System.Collections;
using System.Numerics;
using GameServerCore.Enums;
using LeagueSandbox.GameServer;
using LeagueSandbox.GameServer.API;
using GameServerLib.GameObjects;
using LeagueSandbox.GameServer.GameObjects;
using LeagueSandbox.GameServer.GameObjects.AttackableUnits.AI;
using LeagueSandbox.GameServer.GameObjects.AttackableUnits;
using GameServerLib.GameObjects.AttackableUnits;
using LeagueSandbox.GameServer.GameObjects.SpellNS;
using LeagueSandbox.GameServer.GameObjects.SpellNS.Missile;

internal static class ObjectiveRulesProbe
{
    public static void Run(Game game, Action<string, bool, object> check)
    {
        var blue = game.PlayerManager.GetPlayers().First(x => x.Team == TeamId.TEAM_BLUE).Champion;
        var allies = game.PlayerManager.GetPlayers().Where(x => x.Team == TeamId.TEAM_BLUE).Select(x => x.Champion).ToArray();
        var purple = game.PlayerManager.GetPlayers().First(x => x.Team == TeamId.TEAM_PURPLE).Champion;
        game.Map.MapScript.MapScriptMetadata.MinionSpawnEnabled = false;
        var scripts = game.Map.MapScript.GetType().Assembly;
        var neutral = scripts.GetType("MapScripts.Map11.NeutralMinionSpawn", true)!;
        var rewards = scripts.GetType("MapScripts.Map11.ObjectiveRewards", true)!;
        var camps = ((IDictionary)neutral.GetField("MonsterCamps")!.GetValue(null)!).Keys.Cast<MonsterCamp>().ToArray();
        var dragonCamp = camps.Single(x => x.CampIndex == 6);
        var baronCamp = camps.Single(x => x.CampIndex == 12);
        void Spawn(MonsterCamp camp) => neutral.GetMethod("SpawnCamp")!.Invoke(null, new object[] { camp });
        void Step(float milliseconds) => game.Update(milliseconds);
        void Kill(Monster monster, Champion killer)
        {
            monster.TakeDamage(killer, 1000000, DamageType.DAMAGE_TYPE_TRUE, DamageSource.DAMAGE_SOURCE_SPELL, false);
            Step(100);
        }
        bool Active(AttackableUnit target, string name) => target.GetBuffWithName(name) is Buff buff && !buff.Elapsed();
        var baseAD = blue.Stats.AttackDamage.Total;
        blue.Stats.AbilityPower.BaseValue = 100f;
        var baseSpeed = blue.Stats.MoveSpeed.Total;
        var opposingAD = purple.Stats.AttackDamage.Total;
        var deadAlly = allies.Last();
        deadAlly.Die(new DeathData { Unit = deadAlly, Killer = purple });
        Spawn(dragonCamp);
        var goldBefore = allies.ToDictionary(x => x.NetId, x => x.Stats.Gold);
        Kill(dragonCamp.Monsters.Single(), blue);
        check("dragon_first_stack_applies_to_dead_teammates", allies.All(x => Active(x, "S5Test_DragonSlayerBuff"))
            && deadAlly.IsDead && deadAlly.GetBuffWithName("S5Test_DragonSlayerBuff").StackCount == 1,
            new { deadAlly.IsDead, stacks = allies.Select(x => x.GetBuffWithName("S5Test_DragonSlayerBuff")?.StackCount) });
        check("dragon_first_stack_4_20_eight_percent", Math.Abs(blue.Stats.AttackDamage.Total / baseAD - 1.08f) < .001f && purple.Stats.AttackDamage.Total == opposingAD,
            new { baseAD, currentAD = blue.Stats.AttackDamage.Total, opposingAD = purple.Stats.AttackDamage.Total });
        check("dragon_first_stack_increases_total_ability_power", Math.Abs(blue.Stats.AbilityPower.Total - 108f) < .001f,
            new { abilityPower = blue.Stats.AbilityPower.Total });
        check("dragon_gold_only_last_hitter", Math.Abs(blue.Stats.Gold - goldBefore[blue.NetId] - 25f) < .01f
            && allies.Where(x => x != blue).All(x => x.Stats.Gold == goldBefore[x.NetId]), new { gains = allies.Select(x => x.Stats.Gold - goldBefore[x.NetId]) });
        for (int stack = 2; stack <= 5; stack++)
        {
            Spawn(dragonCamp);
            Kill(dragonCamp.Monsters.Single(), blue);
            if (stack == 2 || stack == 4)
            {
                var laneTarget = new Minion(game, null, blue.Position + new Vector2(100, 0), "SRU_ChaosMinionMelee", "DragonBonusTarget", team: TeamId.TEAM_PURPLE);
                laneTarget.Stats.HealthPoints.BaseValue = 10000; laneTarget.Stats.CurrentHealth = 10000;
                game.ObjectManager.AddObject(laneTarget);
                var building = game.ObjectManager.GetObjects().Values.OfType<LaneTurret>().First(x => x.Team == TeamId.TEAM_PURPLE && x.Type == TurretType.OUTER_TURRET);
                var minionDamage = laneTarget.TakeDamage(blue, 100, DamageType.DAMAGE_TYPE_PHYSICAL, DamageSource.DAMAGE_SOURCE_SPELL, false).Damage;
                var buildingDamage = building.TakeDamage(blue, 100, DamageType.DAMAGE_TYPE_PHYSICAL, DamageSource.DAMAGE_SOURCE_SPELL, false).Damage;
                check($"dragon_stack_{stack}_uses_4_20_bonus_order", Math.Abs(minionDamage - 115f) < .01f && Math.Abs(buildingDamage - (stack == 4 ? 115f : 100f)) < .01f,
                    new { minionDamage, buildingDamage });
            }
            if (stack == 3) check("dragon_third_stack_five_percent_speed", Math.Abs(blue.Stats.MoveSpeed.Total / baseSpeed - 1.05f) < .001f,
                new { baseSpeed, current = blue.Stats.MoveSpeed.Total });
        }
        check("dragon_fifth_stack_doubles_4_20_stats", Active(blue, "S5Test_AspectOfTheDragon")
            && Math.Abs(blue.Stats.AttackDamage.Total / baseAD - 1.16f) < .001f && Math.Abs(blue.Stats.MoveSpeed.Total / baseSpeed - 1.10f) < .001f,
            new { adRatio = blue.Stats.AttackDamage.Total / baseAD, speedRatio = blue.Stats.MoveSpeed.Total / baseSpeed, aspect = Active(blue, "S5Test_AspectOfTheDragon") });
        check("dragon_fifth_stack_excludes_dead_champions", !Active(deadAlly, "S5Test_AspectOfTheDragon") && deadAlly.GetBuffWithName("S5Test_DragonSlayerBuff").StackCount == 4,
            new { aspect = Active(deadAlly, "S5Test_AspectOfTheDragon"), stacks = deadAlly.GetBuffWithName("S5Test_DragonSlayerBuff").StackCount });
        Spawn(dragonCamp);
        var dragon = dragonCamp.Monsters.Single();
        var attemptedStun = ApiFunctionManager.AddBuff("Stun", 1f, 1, null, dragon, blue);
        check("dragon_resistant_skin_rejects_crowd_control", !dragon.HasBuff("Stun") && dragon.IsCrowdControlImmune(BuffType.STUN),
            new { hasStun = dragon.HasBuff("Stun"), immune = dragon.IsCrowdControlImmune(BuffType.STUN) });
        var applied = dragon.TakeDamage(blue, 100, DamageType.DAMAGE_TYPE_PHYSICAL, DamageSource.DAMAGE_SOURCE_SPELL, false);
        var expected = dragon.Stats.GetPostMitigationDamage(130, DamageType.DAMAGE_TYPE_PHYSICAL, blue) * .65f;
        check("dragon_ancient_grudge_five_stacks", Math.Abs(applied.PostMitigationDamage - expected) < .01f,
            new { applied.PostMitigationDamage, expected });
        var target = new Minion(game, null, blue.Position, "SRU_ChaosMinionMelee", "ObjectiveBurnTarget", team: TeamId.TEAM_PURPLE);
        game.ObjectManager.AddObject(target);
        target.Stats.HealthPoints.BaseValue = 10000; target.Stats.CurrentHealth = 10000;
        blue.AutoAttackHit(target, false);
        var burn = target.GetBuffWithName("S5Test_DragonBurn");
        var healthBeforeBurn = target.Stats.CurrentHealth;
        burn?.Update(5000);
        check("dragon_aspect_burn_exactly_150_over_five_seconds", burn != null && Math.Abs(healthBeforeBurn - target.Stats.CurrentHealth - 150f) < .01f,
            new { before = healthBeforeBurn, after = target.Stats.CurrentHealth });
        var aspect = blue.GetBuffWithName("S5Test_AspectOfTheDragon");
        aspect.Update(180000);
        check("dragon_aspect_expires_preserving_permanent_four", !Active(blue, "S5Test_AspectOfTheDragon") && Active(blue, "S5Test_DragonSlayerBuff")
            && Math.Abs(blue.Stats.AttackDamage.Total / baseAD - 1.08f) < .001f,
            new { aspect = Active(blue, "S5Test_AspectOfTheDragon"), adRatio = blue.Stats.AttackDamage.Total / baseAD });
        Kill(dragon, blue);
        check("dragon_aspect_repeatable_after_fifth_kill", Active(blue, "S5Test_AspectOfTheDragon") && Math.Abs(blue.Stats.AttackDamage.Total / baseAD - 1.16f) < .001f,
            new { aspect = Active(blue, "S5Test_AspectOfTheDragon"), adRatio = blue.Stats.AttackDamage.Total / baseAD });
        blue.Die(new DeathData { Unit = blue, Killer = purple });
        check("dragon_aspect_lost_on_death", !Active(blue, "S5Test_AspectOfTheDragon"), new { aspect = Active(blue, "S5Test_AspectOfTheDragon") });
        check("dragon_permanent_stacks_persist_on_death", Active(blue, "S5Test_DragonSlayerBuff") && blue.GetBuffWithName("S5Test_DragonSlayerBuff").StackCount == 4,
            new { blue.IsDead, active = Active(blue, "S5Test_DragonSlayerBuff") });
        blue.Respawn();
        check("dragon_permanent_stacks_survive_respawn", Active(blue, "S5Test_DragonSlayerBuff") && !blue.IsDead,
            new { blue.IsDead, ad = blue.Stats.AttackDamage.Total });

        Spawn(baronCamp);
        var baron = baronCamp.Monsters.Single(x => x.Model == "SRU_Baron");
        var statsRules = scripts.GetType("MapScripts.Map11.MonsterDataTable", true)!;
        statsRules.GetMethod("UpdateBaronStats")!.Invoke(null, new object[] { baron, 1200000f });
        check("baron_4_20_twenty_minute_stats", baron.Stats.HealthPoints.Total == 11600f && baron.Stats.AttackDamage.Total == 500f,
            new { hp = baron.Stats.HealthPoints.Total, ad = baron.Stats.AttackDamage.Total });
        baron.Stats.CurrentHealth -= 1000f;
        statsRules.GetMethod("UpdateBaronStats")!.Invoke(null, new object[] { baron, 1260000f });
        check("baron_minute_growth_preserves_damage_taken", baron.Stats.HealthPoints.Total == 11740f && Math.Abs(baron.Stats.HealthPoints.Total - baron.Stats.CurrentHealth - 1000f) < .01f,
            new { maximum = baron.Stats.HealthPoints.Total, current = baron.Stats.CurrentHealth });
        check("baron_resistant_skin_rejects_displacement", baron.IsCrowdControlImmune(BuffType.KNOCKBACK),
            new { immune = baron.IsCrowdControlImmune(BuffType.KNOCKBACK) });
        var beforeBaron = allies.ToDictionary(x => x.NetId, x => (x.Stats.Gold, x.Stats.Experience));
        blue.SetPosition(baron.Position + new Vector2(0, -300));
        var second = allies.First(x => x != blue && x != deadAlly);
        second.SetPosition(baron.Position + new Vector2(100, -300));
        var adBeforeBaron = blue.Stats.AttackDamage.Total;
        var apBeforeBaron = blue.Stats.AbilityPower.Total;
        Kill(baron, blue);
        var baronBuff = blue.GetBuffWithName("ExaltedWithBaronNashor");
        check("baron_buff_implements_stats_without_removed_regeneration", baronBuff.BuffScript.GetType().Name == "ExaltedWithBaronNashor"
            && baronBuff.GetStatsModifier().AttackDamage.FlatBonus == 20f && baronBuff.GetStatsModifier().AbilityPower.FlatBonus == 20f
            && baronBuff.GetStatsModifier().HealthRegeneration.FlatBonus == 0 && baronBuff.GetStatsModifier().ManaRegeneration.FlatBonus == 0,
            new { ad = baronBuff.GetStatsModifier().AttackDamage.FlatBonus, ap = baronBuff.GetStatsModifier().AbilityPower.FlatBonus });
        check("baron_rewards_global_gold_and_experience", allies.All(x => Math.Abs(x.Stats.Gold - beforeBaron[x.NetId].Gold - (x == blue ? 325f : 300f)) < .01f)
            && allies.All(x => x.Stats.Experience >= beforeBaron[x.NetId].Experience + 600f),
            new { gold = allies.Select(x => x.Stats.Gold - beforeBaron[x.NetId].Gold), experience = allies.Select(x => x.Stats.Experience - beforeBaron[x.NetId].Experience) });
        check("baron_buff_living_allies_only", Active(blue, "ExaltedWithBaronNashor") && !Active(deadAlly, "ExaltedWithBaronNashor") && !Active(purple, "ExaltedWithBaronNashor"),
            new { live = Active(blue, "ExaltedWithBaronNashor"), dead = Active(deadAlly, "ExaltedWithBaronNashor"), enemy = Active(purple, "ExaltedWithBaronNashor") });
        var promoted = new Dictionary<MinionSpawnType, LaneMinion>();
        var originals = new Dictionary<MinionSpawnType, (float range, float ad, float speed, float attackSpeed)>();
        foreach (var kind in new[] { MinionSpawnType.MINION_TYPE_MELEE, MinionSpawnType.MINION_TYPE_CASTER, MinionSpawnType.MINION_TYPE_CANNON, MinionSpawnType.MINION_TYPE_SUPER })
        {
            var minion = new LaneMinion(game, kind, blue.Position + new Vector2(50, 0), "ObjectiveBarracks", new List<Vector2> { blue.Position, blue.Position + new Vector2(100, 0) }, game.Map.MapScript.MinionModels[TeamId.TEAM_BLUE][kind], team: TeamId.TEAM_BLUE);
            game.ObjectManager.AddObject(minion);
            promoted[kind] = minion;
            originals[kind] = (minion.Stats.Range.Total, minion.Stats.AttackDamage.Total, minion.Stats.GetTrueMoveSpeed(), minion.Stats.GetTotalAttackSpeed());
        }
        baronBuff.BuffScript.OnUpdate(0);
        check("baron_aura_promotes_all_four_minion_types", promoted.Values.All(x => Active(x, "ExaltedWithBaronNashorMinion")),
            new { types = promoted.Select(x => new { kind = x.Key.ToString(), active = Active(x.Value, "ExaltedWithBaronNashorMinion") }) });
        var melee = promoted[MinionSpawnType.MINION_TYPE_MELEE];
        var caster = promoted[MinionSpawnType.MINION_TYPE_CASTER];
        var siege = promoted[MinionSpawnType.MINION_TYPE_CANNON];
        var super = promoted[MinionSpawnType.MINION_TYPE_SUPER];
        check("baron_4_20_promoted_minion_stats", melee.Stats.Range.Total == originals[MinionSpawnType.MINION_TYPE_MELEE].range + 75f
            && caster.Stats.Range.Total == originals[MinionSpawnType.MINION_TYPE_CASTER].range + 100f && caster.Stats.AttackDamage.Total == originals[MinionSpawnType.MINION_TYPE_CASTER].ad + 20f
            && siege.Stats.Range.Total == originals[MinionSpawnType.MINION_TYPE_CANNON].range + 600f && siege.Stats.AttackDamage.Total == originals[MinionSpawnType.MINION_TYPE_CANNON].ad + 50f
            && Math.Abs(siege.Stats.GetTotalAttackSpeed() / originals[MinionSpawnType.MINION_TYPE_CANNON].attackSpeed - .5f) < .001f
            && Math.Abs(super.Stats.GetTotalAttackSpeed() / originals[MinionSpawnType.MINION_TYPE_SUPER].attackSpeed - 1.25f) < .001f,
            new { meleeRange = melee.Stats.Range.Total, casterRange = caster.Stats.Range.Total, siegeRange = siege.Stats.Range.Total, siegeAD = siege.Stats.AttackDamage.Total, siegeAttackSpeed = siege.Stats.GetTotalAttackSpeed() });
        blue.Stats.MoveSpeed.FlatBonus += 400f; second.Stats.MoveSpeed.FlatBonus += 400f;
        blue.Stats.CalculateTrueMoveSpeed(); second.Stats.CalculateTrueMoveSpeed();
        caster.GetBuffWithName("ExaltedWithBaronNashorMinion").BuffScript.OnUpdate(0);
        check("baron_minion_movement_capped_at_500", Math.Abs(caster.Stats.GetTrueMoveSpeed() - 500f) < .01f,
            new { minionSpeed = caster.Stats.GetTrueMoveSpeed() });
        var slow = new LeagueSandbox.GameServer.GameObjects.StatsNS.StatsModifier(); slow.MoveSpeed.PercentBonus = -.5f;
        caster.AddStatModifier(slow);
        caster.GetBuffWithName("ExaltedWithBaronNashorMinion").BuffScript.OnUpdate(0);
        check("baron_minion_movement_floor_resists_slow", Math.Abs(caster.Stats.GetTrueMoveSpeed() - 500f) < .01f,
            new { slowedSpeed = caster.Stats.GetTrueMoveSpeed() });
        caster.RemoveStatModifier(slow);
        blue.Stats.MoveSpeed.FlatBonus -= 400f; second.Stats.MoveSpeed.FlatBonus -= 400f;
        blue.Stats.CalculateTrueMoveSpeed(); second.Stats.CalculateTrueMoveSpeed();
        melee.Stats.CurrentHealth = melee.Stats.HealthPoints.Total;
        var mitigated = melee.TakeDamage(purple, 100, DamageType.DAMAGE_TYPE_PHYSICAL, DamageSource.DAMAGE_SOURCE_ATTACK, false);
        check("baron_melee_reduces_champion_damage_by_75_percent", Math.Abs(mitigated.PostMitigationDamage - melee.Stats.GetPostMitigationDamage(100, DamageType.DAMAGE_TYPE_PHYSICAL, purple) * .25f) < .01f,
            new { mitigated.PostMitigationDamage });
        var aoe = caster.TakeDamage(purple, 100, DamageType.DAMAGE_TYPE_MAGICAL, DamageSource.DAMAGE_SOURCE_SPELLAOE, false);
        check("baron_non_super_reduces_area_damage_by_75_percent", Math.Abs(aoe.PostMitigationDamage - caster.Stats.GetPostMitigationDamage(100, DamageType.DAMAGE_TYPE_MAGICAL, purple) * .25f) < .01f,
            new { aoe.PostMitigationDamage });
        var siegeTarget = new Minion(game, null, siege.Position + new Vector2(100, 0), "SRU_ChaosMinionMelee", "SiegePrimary", team: TeamId.TEAM_PURPLE);
        var splashTarget = new Minion(game, null, siege.Position + new Vector2(120, 0), "SRU_ChaosMinionMelee", "SiegeSecondary", team: TeamId.TEAM_PURPLE);
        foreach (var victim in new[] { siegeTarget, splashTarget })
        { game.ObjectManager.AddObject(victim); victim.Stats.HealthPoints.BaseValue = 10000; victim.Stats.CurrentHealth = 10000; }
        var beforeSplash = splashTarget.Stats.CurrentHealth;
        siege.AutoAttackHit(siegeTarget, false);
        check("baron_siege_attack_splashes_at_200_units", splashTarget.Stats.CurrentHealth < beforeSplash,
            new { before = beforeSplash, after = splashTarget.Stats.CurrentHealth });
        var turret = game.ObjectManager.GetObjects().Values.OfType<LaneTurret>().First(x => x.Team == TeamId.TEAM_PURPLE && x.Type == TurretType.OUTER_TURRET);
        var turretHealth = turret.Stats.CurrentHealth;
        siege.AutoAttackHit(turret, false);
        var expectedTurretDamage = turret.Stats.GetPostMitigationDamage(siege.Stats.AttackDamage.Total * 2f, DamageType.DAMAGE_TYPE_PHYSICAL, siege);
        check("baron_siege_deals_double_attack_damage_to_turrets", Math.Abs(turretHealth - turret.Stats.CurrentHealth - expectedTurretDamage) < .01f,
            new { actual = turretHealth - turret.Stats.CurrentHealth, expectedTurretDamage });
        var launchedMissiles = new List<SpellMissile>();
        var attackSpell = caster.AutoAttackSpell;
        var normalMissileSpeed = attackSpell.SpellData.MissileSpeed;
        var missileListener = new object();
        ApiEventManager.OnLaunchMissile.AddListener(missileListener, attackSpell, (Spell spell, SpellMissile missile) => launchedMissiles.Add(missile));
        var casterAttackAccepted = attackSpell.Cast(siegeTarget.Position, siegeTarget.Position, siegeTarget);
        for (int i = 0; i < 20 && launchedMissiles.Count == 0; i++) Step(50);
        ApiEventManager.OnLaunchMissile.RemoveListener(missileListener);
        var missileSpeeds = launchedMissiles.Select(x => x.GetSpeed()).ToArray();
        check("baron_caster_missile_speed_increases_per_instance", casterAttackAccepted && missileSpeeds.Any(x => Math.Abs(x - normalMissileSpeed * 1.5f) < .01f)
            && attackSpell.SpellData.MissileSpeed == normalMissileSpeed,
            new { accepted = casterAttackAccepted, normalMissileSpeed, observed = missileSpeeds, dataSpeedAfter = attackSpell.SpellData.MissileSpeed });
        blue.SetPosition(new Vector2(7500, 7500));
        second.SetPosition(new Vector2(7500, 7500));
        foreach (var minion in promoted.Values) minion.GetBuffWithName("ExaltedWithBaronNashorMinion").BuffScript.OnUpdate(0);
        check("baron_minions_lose_promotion_outside_aura", promoted.Values.All(x => !Active(x, "ExaltedWithBaronNashorMinion")),
            new { active = promoted.Values.Select(x => Active(x, "ExaltedWithBaronNashorMinion")) });
        var recall = blue.Spells[(short)SpellSlotType.BluePillSlot];
        check("baron_recall_channel_four_seconds", recall.Script.ScriptMetadata.ChannelDuration == 4f,
            new { recall.Script.ScriptMetadata.ChannelDuration });
        var hpBefore = blue.Stats.HealthPoints.Total * .1f;
        var mpBefore = blue.Stats.ManaPoints.Total * .1f;
        blue.Stats.CurrentHealth = hpBefore; blue.Stats.CurrentMana = mpBefore;
        recall.Script.OnSpellChannel(recall);
        recall.Script.OnSpellPostChannel(recall);
        check("baron_recall_heals_half_max_health_mana", Math.Abs(blue.Stats.CurrentHealth / blue.Stats.HealthPoints.Total - .6f) < .001f
            && Math.Abs(blue.Stats.CurrentMana / blue.Stats.ManaPoints.Total - .6f) < .001f && Active(blue, "BaronEmpoweredRecallSpeed"),
            new { healthRatio = blue.Stats.CurrentHealth / blue.Stats.HealthPoints.Total, manaRatio = blue.Stats.CurrentMana / blue.Stats.ManaPoints.Total });
        blue.GetBuffWithName("BaronEmpoweredRecallSpeed").Update(8000);
        check("baron_recall_speed_expires_after_eight_seconds", !Active(blue, "BaronEmpoweredRecallSpeed"), new { active = Active(blue, "BaronEmpoweredRecallSpeed") });
        blue.SetPosition(new Vector2(7500, 7500));
        var recallOrigin = blue.Position;
        var recallAccepted = recall.Cast(blue.Position, blue.Position, blue);
        for (int i = 0; i < 20 && recall.State != SpellState.STATE_CHANNELING; i++) Step(50);
        var channelStart = game.GameTime;
        var channelStarted = recall.State == SpellState.STATE_CHANNELING;
        while (game.GameTime < channelStart + 3900) Step(50);
        check("baron_real_recall_waits_before_four_seconds", recallAccepted && channelStarted && Vector2.Distance(blue.Position, recallOrigin) < 5f,
            new { recallAccepted, channelStarted, elapsed = game.GameTime - channelStart, displacement = Vector2.Distance(blue.Position, recallOrigin) });
        while (game.GameTime < channelStart + 4200 && Vector2.Distance(blue.Position, recallOrigin) < 5f) Step(50);
        check("baron_real_recall_finishes_at_four_seconds", Vector2.Distance(blue.Position, game.Map.MapScript.GetFountainPosition(blue.Team)) < 200f
            && game.GameTime - channelStart <= 4050,
            new { elapsed = game.GameTime - channelStart, fountainDistance = Vector2.Distance(blue.Position, game.Map.MapScript.GetFountainPosition(blue.Team)) });
        var buff = blue.GetBuffWithName("ExaltedWithBaronNashor");
        buff.ResetTimeElapsed();
        buff.Update(239900);
        check("baron_4_20_buff_lasts_longer_than_180_seconds", Active(blue, "ExaltedWithBaronNashor"), new { buff.Duration, buff.TimeElapsed });
        buff.Update(100);
        check("baron_4_20_buff_expires_at_240_seconds", !Active(blue, "ExaltedWithBaronNashor") && recall.Script.ScriptMetadata.ChannelDuration == 8,
            new { active = Active(blue, "ExaltedWithBaronNashor"), recall.Script.ScriptMetadata.ChannelDuration });
        var another = ApiFunctionManager.AddBuff("ExaltedWithBaronNashor", 240f, 1, null, blue, baron);
        blue.Die(new DeathData { Unit = blue, Killer = purple });
        check("baron_buff_lost_on_death_without_transfer", another.Elapsed() && !Active(purple, "ExaltedWithBaronNashor"),
            new { elapsed = another.Elapsed(), enemy = Active(purple, "ExaltedWithBaronNashor") });
        var at20 = (float)rewards.GetMethod("BaronCombatBonus")!.Invoke(null, new object[] { 1200000f })!;
        var at275 = (float)rewards.GetMethod("BaronCombatBonus")!.Invoke(null, new object[] { 1650000f })!;
        check("baron_combat_bonus_historical_endpoints", at20 == 25f && at275 == 40f, new { at20, at275 });
    }
}
