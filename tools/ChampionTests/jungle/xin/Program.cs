using System.Globalization;
using System.Numerics;
using System.Text.Json;
using System.Text.Json.Nodes;
using GameServerCore.Enums;
using LeagueSandbox.GameServer;
using LeagueSandbox.GameServer.API;
using LeagueSandbox.GameServer.GameObjects.AttackableUnits;
using LeagueSandbox.GameServer.GameObjects.AttackableUnits.AI;
using LeagueSandbox.GameServer.GameObjects.SpellNS;

CultureInfo.DefaultThreadCurrentCulture = CultureInfo.InvariantCulture;
CultureInfo.DefaultThreadCurrentUICulture = CultureInfo.InvariantCulture;
if (args.Length < 3) { Console.Error.WriteLine("XinTests <config> <results> <port> [core|dash|ultimate|expiry|instances|rank5|structures|negative]"); return 2; }
var errors = new XinErrorCounter();
_ = LeagueSandbox.GameServer.Logging.LoggerProvider.GetLogger();
foreach (var repository in log4net.LogManager.GetAllRepositories())
    if (repository is log4net.Repository.Hierarchy.Hierarchy hierarchy) { hierarchy.Root.AddAppender(errors); hierarchy.Configured = true; }
var checks = new Dictionary<string, object>();
var failed = new List<string>();
void Check(string name, bool ok, object observed) { checks[name] = new { passed = ok, observed }; if (!ok) failed.Add(name); Console.WriteLine($"XIN {name} {(ok ? "PASS" : "FAIL")} {JsonSerializer.Serialize(observed)}"); }
try
{
    // Each invocation owns one fresh world. Force a reproducible two-Xin roster.
    var config = JsonNode.Parse(File.ReadAllText(args[0]))!.AsObject();
    var roster = config["players"]!.AsArray();
    while (roster.Count > 2) roster.RemoveAt(roster.Count - 1);
    if (roster.Count != 2) throw new Exception("Provide a two-or-more-player profile.");
    foreach (var player in roster) player!["champion"] = "XinZhao";
    roster[0]!["team"] = "blue"; roster[1]!["team"] = "purple";
    var launcher = new GameServerLauncher(ushort.Parse(args[2]), config.ToJsonString(), 420);
    var game = launcher.game;
    game.Start();
    game.Map.MapScript.MapScriptMetadata.MinionSpawnEnabled = false;
    var players = game.PlayerManager.GetPlayers();
    var xin = players[0].Champion;
    var enemy = players[1].Champion;
    if (xin.Model != "XinZhao" || enemy.Model != "XinZhao" || xin.Team == enemy.Team) throw new Exception("Require two Xin Zhao on opposing teams (player field is champion).");
    void Fixture(ObjAIBase unit)
    {
        unit.PauseAI(true); unit.SetTargetUnit(null, true); unit.UpdateMoveOrder(OrderType.Hold, false);
        unit.SetPosition(new Vector2(7000, 7000));
        unit.Stats.HealthPoints.BaseValue = 10000; unit.Stats.CurrentHealth = 10000;
        unit.Stats.ManaPoints.BaseValue = 10000; unit.Stats.CurrentMana = 10000;
        unit.Stats.HealthRegeneration.BaseValue = 0; unit.Stats.ManaRegeneration.BaseValue = 0;
        unit.Stats.Armor.BaseValue = 0; unit.Stats.MagicResist.BaseValue = 0;
        unit.Stats.AttackDamage.BaseValue = 100; unit.Stats.AttackDamage.FlatBonus = 20;
        unit.Stats.AbilityPower.BaseValue = 100; unit.Stats.CriticalChance.BaseValue = 0;
        for (short i = 0; i < 4; i++) if (unit.Spells.TryGetValue(i, out var spell)) spell.SetLevel(1);
    }
    Fixture(xin); Fixture(enemy);
    enemy.SetPosition(xin.Position + new Vector2(150, 0));
    void Advance(float ms) { var end = game.GameTime + ms; while (game.GameTime < end) game.Update(Math.Min(25, end - game.GameTime)); }
    void Hold(ObjAIBase unit) { unit.SetTargetUnit(null, true); unit.UpdateMoveOrder(OrderType.Hold, false); unit.CancelAutoAttack(true, true); }
    bool Cast(ObjAIBase owner, short slot, AttackableUnit? target = null)
    {
        var s = owner.Spells[slot];
        var accepted = owner.CanCast(s) && s.Cast(target?.Position ?? owner.Position, target?.Position ?? owner.Position, target);
        if (accepted) for (int i = 0; i < 200 && s.State == SpellState.STATE_CASTING; i++) game.Update(5);
        return accepted;
    }
    float Attack(ObjAIBase owner, AttackableUnit target, bool crit = false)
    {
        Hold(owner);
        var chance = owner.Stats.CriticalChance.BaseValue;
        owner.Stats.CriticalChance.BaseValue = crit ? 1 : 0;
        owner.SetTargetUnit(target, true);
        owner.UpdateMoveOrder(OrderType.AttackTo, false);
        var before = target.Stats.CurrentHealth;
        // Drive the ordinary server attack orders; 100% crit is an explicit fixture.
        for (int i = 0; i < 200 && target.Stats.CurrentHealth == before; i++) game.Update(10);
        Hold(owner);
        owner.Stats.CriticalChance.BaseValue = chance;
        Advance(25);
        var damage = before - target.Stats.CurrentHealth;
        if (damage <= 0) throw new Exception($"Attack fixture did not land: {owner.Model} against {target.Model}; visible={target.IsVisibleByTeam(owner.Team)} state={owner.AutoAttackSpell.State}");
        return damage;
    }
    Advance(500); // Refresh collision/vision after relocating the fixtures.
    var scenario = args.Length > 3 ? args[3] : "core";
    if (scenario is "core" or "rank5")
    {
        var rank = scenario == "rank5" ? (byte)5 : (byte)1;
        xin.Spells[0].SetLevel(rank); xin.Spells[1].SetLevel(rank);
        xin.Stats.CurrentHealth = 9000;
        xin.Stats.CooldownReduction.FlatBonus = .2f;
        xin.Spells[1].SetCooldown(12, true); xin.Spells[2].SetCooldown(12, true); xin.Spells[3].SetCooldown(12, true);
        var mana = xin.Stats.CurrentMana;
        Check("q_cast", Cast(xin, 0), new { rank }); Advance(50);
        Check("q_cost", Math.Abs(mana - xin.Stats.CurrentMana - 30) < .01, new { delta = mana - xin.Stats.CurrentMana });
        var cd = xin.Spells[1].CurrentCooldown;
        var t = game.GameTime;
        var first = Attack(xin, enemy);
        var expected = 120 + 15 * rank + 24;
        Check("q_first_damage_totalAD_scaling", Math.Abs(first - expected) < .1, new { first, expected });
        var cdDelta = cd - xin.Spells[1].CurrentCooldown - (game.GameTime - t) / 1000;
        Check("q_cooldown_reduction_no_double_CDR", Math.Abs(cdDelta - 1) < .03, new { cdDelta });
        Check("w_does_not_heal_first_hit", Math.Abs(xin.Stats.CurrentHealth - 9000) < .1, xin.Stats.CurrentHealth);
        var second = Attack(xin, enemy, true);
        Check("q_bonus_cannot_crit", Math.Abs(second - (240 + 15 * rank + 24)) < .1, second);
        var third = Attack(xin, enemy);
        Check("q_third_damage", Math.Abs(third - expected) < .1, third);
        Check("q_consumed_and_knockup", !xin.HasBuff("XenZhaoComboAutoFinish") && enemy.IsAirborne, new { combo = xin.HasBuff("XenZhaoComboAutoFinish"), knockup = enemy.IsAirborne });
        Check("w_third_hit_heal", Math.Abs(xin.Stats.CurrentHealth - (9000 + 20 + 6 * rank + 70)) < .1, xin.Stats.CurrentHealth);
        Advance(1100); enemy.SetPosition(xin.Position + new Vector2(150, 0));
        Check("knockup_expired", !enemy.IsAirborne && !enemy.Status.HasFlag(StatusFlags.Stunned), new { enemy.Status });
        var fourth = Attack(xin, enemy);
        Check("q_fourth_attack_normal", Math.Abs(fourth - 120) < .1, fourth);
        xin.Spells[1].SetCooldown(0, true);
        xin.Stats.AttackSpeedMultiplier.PercentBaseBonus = .5f;
        xin.Stats.AttackSpeedMultiplier.FlatBonus = .25f;
        var speed = xin.Stats.AttackSpeedMultiplier.Total;
        Check("w_active_cast", Cast(xin, 1), new { speed }); Advance(50);
        var buff = xin.GetBuffWithName("XenZhaoBattleCry");
        Check("w_active_rank_value", buff != null && Math.Abs(buff.GetStatsModifier().AttackSpeed.PercentBaseBonus - (.3f + .1f * rank)) < .001, new { actual = buff?.GetStatsModifier().AttackSpeed.PercentBaseBonus });
        Check("w_AS_adds_to_growth_and_items", Math.Abs(xin.Stats.AttackSpeedMultiplier.Total - speed - (.3f + .1f * rank)) < .001, new { speed, actual = xin.Stats.AttackSpeedMultiplier.Total });
        Advance(5100);
        Check("w_active_expires", !xin.HasBuff("XenZhaoBattleCry") && Math.Abs(xin.Stats.AttackSpeedMultiplier.Total - speed) < .001, xin.Stats.AttackSpeedMultiplier.Total);
    }
    else if (scenario == "q_coefficient")
    {
        // Literal outcomes separate total-AD20% from bonus-AD20% and total-AD25%.
        // Official Riot7.19 explicitly records the pre-update ratio as0.2 total AD;
        // source-chain limits for applying it to4.20 are in historical-evidence.json.
        Cast(xin, 0);
        xin.Stats.AttackDamage.BaseValue = 100; xin.Stats.AttackDamage.FlatBonus = 0;
        var first = Attack(xin, enemy);
        Check("q_ratio_base100_bonus0", Math.Abs(first - 135) < .1f, new { first, expected = 135 });
        xin.Stats.AttackDamage.FlatBonus = 100;
        var second = Attack(xin, enemy);
        Check("q_ratio_base100_bonus100", Math.Abs(second - 255) < .1f, new { second, expected = 255 });
        xin.Stats.AttackDamage.BaseValue = 50; xin.Stats.AttackDamage.FlatBonus = 150;
        var third = Attack(xin, enemy);
        Check("q_ratio_base50_bonus150", Math.Abs(third - 255) < .1f, new { third, expected = 255 });
    }
    else if (scenario is "q_timing1" or "q_timing5" or "q_timing_cdr" or "q_timeout_cdr")
    {
        // Independent expected values: Riot4.20 rank1/rank5 cooldowns are9/5s;
        // the historical server donors begin that timer only at combo end.
        // These observations verify the donor-reconciled decision, not a4.20 client trace.
        var q = xin.Spells[0];
        q.SetLevel(scenario == "q_timing5" ? (byte)5 : (byte)1);
        var cdr = scenario.EndsWith("cdr") ? .2f : 0;
        xin.Stats.CooldownReduction.FlatBonus = cdr;
        var expectedCooldown = scenario == "q_timing5" ? 5f : cdr > 0 ? 7.2f : 9f;
        var mana = xin.Stats.CurrentMana;
        Check("q_timing_cast", Cast(xin, 0), new { scenario });
        Check("q_timing_no_activation_countdown", Math.Abs(q.CurrentCooldown) < .01f && xin.HasBuff("XenZhaoComboAutoFinish"), q.CurrentCooldown);
        Advance(2500);
        Check("q_timing_still_sealed_without_countdown", Math.Abs(q.CurrentCooldown) < .01f && !Cast(xin, 0) && Math.Abs(mana - xin.Stats.CurrentMana - 30) < .01f,
            new { q.CurrentCooldown, spent = mana - xin.Stats.CurrentMana });
        if (scenario == "q_timeout_cdr")
        {
            Advance(2600);
            Check("q_timeout_begins_full_cooldown", !xin.HasBuff("XenZhaoComboAutoFinish") && q.CurrentCooldown > 7.0f && q.CurrentCooldown <= 7.2f,
                new { q.CurrentCooldown, expectedCooldown });
        }
        else
        {
            Attack(xin, enemy);
            Advance(1000);
            Check("q_first_hit_refresh_keeps_timer_sealed", xin.HasBuff("XenZhaoComboAutoFinish") && Math.Abs(q.CurrentCooldown) < .01f, q.CurrentCooldown);
            Attack(xin, enemy); Attack(xin, enemy);
            Check("q_third_hit_begins_full_cooldown", !xin.HasBuff("XenZhaoComboAutoFinish") && q.CurrentCooldown > expectedCooldown - .10f && q.CurrentCooldown <= expectedCooldown,
                new { q.CurrentCooldown, expectedCooldown });
        }
        var elapsed = q.CurrentCooldown;
        Advance((elapsed - .1f) * 1000);
        Check("q_timing_rejects_before_end", !Cast(xin, 0), q.CurrentCooldown);
        Advance(150);
        Check("q_timing_accepts_after_end", Cast(xin, 0), q.CurrentCooldown);
        Check("q_timing_second_activation_cost", Math.Abs(mana - xin.Stats.CurrentMana - 60) < .01f, mana - xin.Stats.CurrentMana);
    }
    else if (scenario == "dash")
    {
        enemy.SetPosition(xin.Position + new Vector2(550, 0));
        var minion = new Minion(game, xin, enemy.Position + new Vector2(0, 120), "Blue_Minion_Basic", "XinAoETest", team: TeamId.TEAM_NEUTRAL);
        game.ObjectManager.AddObject(minion); Fixture(minion); minion.SetPosition(enemy.Position + new Vector2(0, 120));
        var hp = enemy.Stats.CurrentHealth; var mhp = minion.Stats.CurrentHealth; var mana = xin.Stats.CurrentMana;
        var damageObserver = new object(); float eDamage = 0; int eHits = 0;
        ApiEventManager.OnTakeDamage.AddListener(damageObserver, enemy, hit => { if (hit.Attacker == xin && hit.DamageType == DamageType.DAMAGE_TYPE_MAGICAL) { eDamage += hit.HealthDamage; eHits++; } });
        Check("e_cast", Cast(xin, 2, enemy), new { distance = Vector2.Distance(xin.Position, enemy.Position) }); Advance(50);
        Check("e_damage_waits_for_arrival", enemy.Stats.CurrentHealth == hp, new { hp = enemy.Stats.CurrentHealth });
        enemy.SetPosition(enemy.Position + new Vector2(70, 0));
        Advance(700); Hold(xin);
        Check("e_followed_moving_target", Vector2.Distance(xin.Position, enemy.Position) <= 160, new { distance = Vector2.Distance(xin.Position, enemy.Position) });
        Check("e_target_magic_damage", Math.Abs(eDamage - 130) < .1 && eHits == 1, new { damage = eDamage, hits = eHits, totalHealthDamage = hp - enemy.Stats.CurrentHealth });
        Check("e_AoE_damage", Math.Abs(mhp - minion.Stats.CurrentHealth - 130) < .1, new { damage = mhp - minion.Stats.CurrentHealth });
        Check("e_challenge_slow_cost", enemy.HasBuff("XenZhaoPuncture") && enemy.HasBuff("XinEDebuff") && Math.Abs(mana - xin.Stats.CurrentMana - 60) < .1, new { challenge = enemy.HasBuff("XenZhaoPuncture"), slow = enemy.GetBuffWithName("XinEDebuff")?.GetStatsModifier().MoveSpeed.PercentBonus, spent = mana - xin.Stats.CurrentMana });
        Advance(2300);
        Check("e_slow_expires_no_repeat", !enemy.HasBuff("XinEDebuff") && Math.Abs(eDamage - 130) < .1 && eHits == 1, new { enemy.Stats.CurrentHealth, eDamage, eHits });
    }
    else if (scenario == "e_range")
    {
        enemy.SetPosition(xin.Position + new Vector2(651, 0)); var mana = xin.Stats.CurrentMana;
        Check("e_outside650_defers_without_cost", !Cast(xin, 2, enemy) && xin.Stats.CurrentMana == mana && xin.SpellToCast == xin.Spells[2],
            new { distance = Vector2.Distance(xin.Position, enemy.Position), xin.Stats.CurrentMana, queued = xin.SpellToCast != null });
        // Cancel the legitimate approach-and-cast order before arranging a separate boundary cast.
        xin.SetSpellToCast(null, Vector2.Zero); Hold(xin); xin.StopMovement();
        enemy.SetPosition(xin.Position + new Vector2(650, 0));
        float magic = 0; var observer = new object();
        ApiEventManager.OnTakeDamage.AddListener(observer, enemy, hit => { if (hit.Attacker == xin && hit.DamageType == DamageType.DAMAGE_TYPE_MAGICAL) magic += hit.HealthDamage; });
        Check("e_at650_accepted", Cast(xin, 2, enemy), new { distance = Vector2.Distance(xin.Position, enemy.Position) });
        Check("e_at650_cost", Math.Abs(mana - xin.Stats.CurrentMana - 60) < .01f, xin.Stats.CurrentMana);
        Advance(500); Hold(xin);
        Check("e_at650_impacts", Math.Abs(magic - 130) < .1f, magic);
    }
    else if (scenario is "e_timeout" or "e_ownerdeath" or "e_targetdeath")
    {
        enemy.SetPosition(xin.Position + new Vector2(600, 0));
        float magic = 0; var observer = new object();
        ApiEventManager.OnTakeDamage.AddListener(observer, enemy, hit => { if (hit.Attacker == xin && hit.DamageType == DamageType.DAMAGE_TYPE_MAGICAL) magic += hit.HealthDamage; });
        Check("e_cast", Cast(xin, 2, enemy), new { distance = Vector2.Distance(xin.Position, enemy.Position) });
        Check("e_follow_timeout_is_seconds", xin.MovementParameters != null && Math.Abs(xin.MovementParameters.FollowTravelTime - 1.5f) < .001f,
            new { duration = xin.MovementParameters?.FollowTravelTime });
        if (scenario == "e_timeout")
        {
            // A moving target stays ahead at 2800 units/s; the real dash retains its 2200 speed.
            for (int i = 0; i < 58; i++) { enemy.SetPosition(enemy.Position + new Vector2(70, 0)); Advance(25); }
            Check("e_still_follows_at_1450ms", xin.MovementParameters != null, new { elapsed = xin.MovementParameters?.ElapsedTime, magic });
            for (int i = 0; i < 2; i++) { enemy.SetPosition(enemy.Position + new Vector2(70, 0)); Advance(25); }
            Hold(xin);
            Check("e_follow_expires_at_1500ms", xin.MovementParameters == null && magic == 0 && !enemy.HasBuff("XinEDebuff"), new { moving = xin.MovementParameters != null, magic });
            Advance(500); Check("e_expired_no_late_impact", magic == 0, magic);
        }
        else
        {
            var victim = scenario == "e_ownerdeath" ? xin : enemy;
            victim.TakeDamage(victim == xin ? enemy : xin, 20000, DamageType.DAMAGE_TYPE_TRUE, DamageSource.DAMAGE_SOURCE_SPELL, false);
            Advance(100); Hold(xin);
            Check("e_death_stops_follow", victim.IsDead && xin.MovementParameters == null, new { victim.IsDead, moving = xin.MovementParameters != null });
            Advance(2000);
            Check("e_death_no_late_damage_or_slow", magic == 0 && !enemy.HasBuff("XinEDebuff"), new { magic, slow = enemy.HasBuff("XinEDebuff") });
        }
    }
    else if (scenario == "ultimate")
    {
        var minion = new Minion(game, xin, xin.Position + new Vector2(0, 200), "Blue_Minion_Basic", "XinCapTest", team: TeamId.TEAM_NEUTRAL);
        game.ObjectManager.AddObject(minion); Fixture(minion); minion.SetPosition(xin.Position + new Vector2(0, 200));
        var hp = enemy.Stats.CurrentHealth; var mhp = minion.Stats.CurrentHealth;
        var armor = xin.Stats.Armor.Total; var mr = xin.Stats.MagicResist.Total;
        Check("r_cast", Cast(xin, 3), new { hp }); Advance(50);
        Check("r_currentHP_plus_bonusAD", Math.Abs(hp - enemy.Stats.CurrentHealth - 1595) < .1, new { damage = hp - enemy.Stats.CurrentHealth });
        Check("r_nonchamp_cap600", Math.Abs(mhp - minion.Stats.CurrentHealth - 600) < .1, new { damage = mhp - minion.Stats.CurrentHealth });
        Check("r_resists_per_champion", Math.Abs(xin.Stats.Armor.Total - armor - 15) < .01 && Math.Abs(xin.Stats.MagicResist.Total - mr - 15) < .01, new { xin.Stats.Armor.Total, mr = xin.Stats.MagicResist.Total });
        Check("r_unchallenged_knockback", enemy.MovementParameters != null, new { moving = enemy.MovementParameters != null });
        Advance(6500); Hold(xin); Hold(enemy); enemy.SetPosition(xin.Position + new Vector2(150, 0));
        Check("r_resists_expire", Math.Abs(xin.Stats.Armor.Total - armor) < .01 && Math.Abs(xin.Stats.MagicResist.Total - mr) < .01, new { armor = xin.Stats.Armor.Total, mr = xin.Stats.MagicResist.Total });
        Attack(xin, enemy); xin.Spells[3].SetCooldown(0, true);
        Check("r_recast", Cast(xin, 3), new { mark = enemy.HasBuff("XenZhaoPuncture") }); Advance(50);
        Check("r_challenged_target_stays", enemy.MovementParameters == null, new { moving = enemy.MovementParameters != null });
    }
    else if (scenario == "expiry")
    {
        Cast(xin, 0); Advance(5200);
        Check("q_timeout_no_empowerment", !xin.HasBuff("XenZhaoComboAutoFinish") && Math.Abs(Attack(xin, enemy) - 120) < .1, new { combo = xin.HasBuff("XenZhaoComboAutoFinish") });
        Check("challenge_applied", enemy.HasBuff("XenZhaoPuncture"), new { mark = enemy.HasBuff("XenZhaoPuncture") });
        Advance(3200); Check("challenge_expires", !enemy.HasBuff("XenZhaoPuncture"), new { mark = enemy.HasBuff("XenZhaoPuncture") });
        xin.Spells[0].SetCooldown(0, true); Cast(xin, 0); Advance(50); Attack(xin, enemy); Attack(xin, enemy); Attack(xin, enemy);
        Advance(1200); enemy.SetPosition(xin.Position + new Vector2(150, 0)); xin.Spells[0].SetCooldown(0, true); Cast(xin, 0); Advance(50);
        var damage = Attack(xin, enemy);
        Check("q_repeated_cast_no_listener_multiplication", Math.Abs(damage - 159) < .1 && xin.HasBuff("XenZhaoComboAutoFinish"), new { damage, combo = xin.HasBuff("XenZhaoComboAutoFinish") });
    }
    else if (scenario == "instances")
    {
        xin.Stats.CurrentHealth = 9000; enemy.Stats.CurrentHealth = 9000;
        Attack(xin, enemy); Attack(xin, enemy); var eHp = enemy.Stats.CurrentHealth;
        Attack(enemy, xin); Check("w_instance_counter_independent", Math.Abs(enemy.Stats.CurrentHealth - eHp) < .1, new { before = eHp, after = enemy.Stats.CurrentHealth });
        var before = xin.Stats.CurrentHealth; Attack(xin, enemy);
        Check("w_first_instance_third_hit", Math.Abs(xin.Stats.CurrentHealth - before - 96) < .1, new { before, after = xin.Stats.CurrentHealth });
        Cast(xin, 0); Advance(50);
        var plain = Attack(enemy, xin);
        Check("q_instance_independent", Math.Abs(plain - 120) < .1, plain);
        enemy.Stats.Armor.BaseValue = 100; Attack(xin, enemy);
        Check("challenge_armor_reduction", Math.Abs(enemy.Stats.Armor.Total - 85) < .1, enemy.Stats.Armor.Total);
        Advance(3200); Check("challenge_armor_restored", Math.Abs(enemy.Stats.Armor.Total - 100) < .1, enemy.Stats.Armor.Total);
    }
    else if (scenario == "structures")
    {
        var tower = game.ObjectManager.GetObjects().Values.OfType<LaneTurret>().First(t => t.Team != xin.Team && t.Type == TurretType.OUTER_TURRET);
        Fixture(tower); tower.SetPosition(xin.Position + new Vector2(150, 0)); enemy.SetPosition(xin.Position + new Vector2(1500, 0)); Advance(500);
        var mana = xin.Stats.CurrentMana;
        Check("e_tower_rejected_without_cost", !Cast(xin, 2, tower) && Math.Abs(xin.Stats.CurrentMana - mana) < .01, new { mana = xin.Stats.CurrentMana });
        var hp = tower.Stats.CurrentHealth; Cast(xin, 3); Advance(100);
        Check("r_tower_unaffected", tower.Stats.CurrentHealth == hp && tower.MovementParameters == null && !tower.HasBuff("XenZhaoPuncture"), new { tower.Stats.CurrentHealth, moving = tower.MovementParameters != null });
        Cast(xin, 0); Advance(25);
        float raw = 0; var observer = new object();
        ApiEventManager.OnTakeDamage.AddListener(observer, tower, hit => { if (hit.Attacker == xin) raw = hit.Damage; });
        var towerDamage = Attack(xin, tower);
        Check("tower_attack_no_challenge_or_Q_bonus", Math.Abs(raw - 120) < .01 && !tower.HasBuff("XenZhaoPuncture"), new { raw, towerDamage, mark = tower.HasBuff("XenZhaoPuncture") });
        Check("tower_attack_does_not_consume_Q", xin.HasBuff("XenZhaoComboAutoFinish"), new { combo = xin.HasBuff("XenZhaoComboAutoFinish") });
    }
    else if (scenario == "negative")
    {
        xin.Spells[0].SetLevel(0); Check("untrained_q_rejected", !Cast(xin, 0), new { rank = xin.Spells[0].CastInfo.SpellLevel }); xin.Spells[0].SetLevel(1);
        xin.Stats.CurrentMana = 0; Check("q_without_mana_rejected", !Cast(xin, 0), xin.Stats.CurrentMana); xin.Stats.CurrentMana = 10000;
        Check("e_ally_rejected", !Cast(xin, 2, xin), new { xin.Spells[2].State });
        xin.Spells[2].SetCooldown(0, true); Check("e_null_rejected", !Cast(xin, 2), new { xin.Spells[2].State });
        Cast(xin, 0); Advance(50); Check("q_on_cooldown_rejected", !Cast(xin, 0), new { xin.Spells[0].CurrentCooldown });
        xin.SetStatus(StatusFlags.Silenced, true); Check("silenced_w_rejected", !Cast(xin, 1), new { xin.Status }); xin.SetStatus(StatusFlags.Silenced, false);
        xin.SetTargetUnit(enemy, true); xin.UpdateMoveOrder(OrderType.AttackTo, false); Advance(10); Hold(xin); Advance(500);
        Check("cancelled_attack_does_not_consume_Q", xin.HasBuff("XenZhaoComboAutoFinish") && Math.Abs(enemy.Stats.CurrentHealth - 10000) < .1, new { enemy.Stats.CurrentHealth });
        enemy.TakeDamage(xin, 20000, DamageType.DAMAGE_TYPE_TRUE, DamageSource.DAMAGE_SOURCE_SPELL, false); Advance(50);
        Check("e_dead_target_rejected", !Cast(xin, 2, enemy), new { enemy.IsDead });
        xin.TakeDamage(enemy, 20000, DamageType.DAMAGE_TYPE_TRUE, DamageSource.DAMAGE_SOURCE_SPELL, false); Advance(50);
        Check("death_cleans_empowerment", !xin.HasBuff("XenZhaoComboAutoFinish"), new { xin.IsDead, combo = xin.HasBuff("XenZhaoComboAutoFinish") });
        Check("dead_caster_rejected", !Cast(xin, 1), new { xin.IsDead });
    }
    else throw new Exception("Unknown case " + scenario);
}
catch (Exception e) { failed.Add("exception"); checks["exception"] = new { passed = false, error = e.ToString() }; }
Check("no_script_runtime_errors", errors.Messages.Count == 0, errors.Messages);
Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(args[1]))!);
File.WriteAllText(args[1], JsonSerializer.Serialize(new { passed_all = failed.Count == 0, failures = failed, checks }, new JsonSerializerOptions { WriteIndented = true }));
return failed.Count == 0 ? 0 : 1;



sealed class XinErrorCounter : log4net.Appender.AppenderSkeleton
{
    public List<string> Messages { get; } = new();
    protected override void Append(log4net.Core.LoggingEvent log)
    {
        if (log.Level >= log4net.Core.Level.Error) Messages.Add(log.RenderedMessage + " " + log.GetExceptionString());
    }
}





