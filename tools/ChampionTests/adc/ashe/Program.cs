using System.Globalization;
using System.Numerics;
using System.Text.Json;
using GameServerCore.Enums;
using LeagueSandbox.GameServer;
using LeagueSandbox.GameServer.API;
using LeagueSandbox.GameServer.GameObjects;
using LeagueSandbox.GameServer.GameObjects.AttackableUnits.AI;
using LeagueSandbox.GameServer.GameObjects.SpellNS;
using LeagueSandbox.GameServer.GameObjects.SpellNS.Missile;
using static LeagueSandbox.GameServer.API.ApiFunctionManager;

// Real Game/Spell.Cast/missile/buff tests. Each case runs in a fresh process; no substitute kit model.
CultureInfo.CurrentCulture = CultureInfo.InvariantCulture;
CultureInfo.CurrentUICulture = CultureInfo.InvariantCulture;
if (args.Length < 3) { Console.Error.WriteLine("AsheTests <config> <results> <port> [case]"); return 2; }
var test = args.Length > 3 ? args[3] : "w1";
var checks = new Dictionary<string, object>();
var failures = new List<string>();
void Check(string name, bool ok, object observed) { checks[name] = new { passed = ok, observed }; if (!ok) failures.Add(name); Console.WriteLine($"ASHE {name} {(ok ? "PASS" : "FAIL")} {JsonSerializer.Serialize(observed)}"); }
bool Near(float actual, float expected, float tolerance = .2f) => Math.Abs(actual - expected) <= tolerance;
try
{
    var launcher = new GameServerLauncher(ushort.Parse(args[2]), File.ReadAllText(args[0]));
    var game = launcher.game; game.Start();
    var players = game.PlayerManager.GetPlayers().ToArray();
    if (players.Length < 4 || players[0].Champion.Model != "Ashe" || players[1].Champion.Model != "Ashe") throw new InvalidOperationException("Requires two allied Ashe then two enemies (see config.json).");
    var ashe = players[0].Champion; var other = players[1].Champion; var enemy = players[2].Champion; var splash = players[3].Champion;
    foreach (var p in players)
    {
        var c = p.Champion; c.PauseAI(true); c.SetTargetUnit(null); c.UpdateMoveOrder(OrderType.Stop);
        c.Stats.HealthPoints.BaseValue = 10000; c.Stats.CurrentHealth = 10000; c.Stats.HealthRegeneration.BaseValue = 0;
        c.Stats.ManaPoints.BaseValue = 10000; c.Stats.CurrentMana = 10000; c.Stats.ManaRegeneration.BaseValue = 0;
        c.Stats.Armor.BaseValue = 0; c.Stats.MagicResist.BaseValue = 0; c.Stats.CriticalChance.BaseValue = 0;
        c.Stats.AttackDamage.BaseValue = 100; c.Stats.AbilityPower.BaseValue = 100;
    }
    ashe.SetPosition(new Vector2(7000, 7000)); other.SetPosition(new Vector2(5000, 5000));
    enemy.SetPosition(new Vector2(7350, 7000)); splash.SetPosition(new Vector2(7350, 7300));
    void Advance(float ms) { while (ms > 0) { var step = Math.Min(25, ms); game.Update(step); ms -= step; } }
    bool Until(Func<bool> predicate, float ms) { while (!predicate() && ms > 0) { Advance(25); ms -= 25; } return predicate(); }
    Spell Rank(int slot, int rank) { var spell = ashe.Spells[(short)slot]; spell.SetLevel((byte)rank); spell.SetCooldown(0, true); return spell; }
    bool Cast(Spell spell, Vector2? pos = null) { var p = pos ?? ashe.Position; return spell.Cast(p, p); }
    float ScriptValue(Champion champ, string property) => Convert.ToSingle(champ.CharScript.GetType().GetProperty(property)!.GetValue(champ.CharScript));
    void Stop(Champion c) { c.SetTargetUnit(null); c.UpdateMoveOrder(OrderType.Stop); c.PauseAI(true); }
    bool AttackOnce(Champion attacker, Champion victim, bool waitImpact = true)
    {
        float hp = victim.Stats.CurrentHealth;
        attacker.SetTargetUnit(victim); attacker.UpdateMoveOrder(OrderType.AttackTo); attacker.PauseAI(false);
        bool launch = Until(() => game.ObjectManager.GetObjects().Values.OfType<SpellMissile>().Any(m => m.CastInfo.Owner == attacker && m.IsAutoAttack), 2000);
        Stop(attacker);
        if (waitImpact) Until(() => victim.Stats.CurrentHealth < hp, 1500);
        return launch;
    }
    Advance(100);
    Check("normal_resources", game.Config.GameFeatures.HasFlag(FeatureFlags.EnableManaCosts) && game.Config.GameFeatures.HasFlag(FeatureFlags.EnableCooldowns), game.Config.GameFeatures.ToString());

    if ((test.StartsWith("w") && int.TryParse(test[1..], out _)) || test == "wq0")
    {
        int wr = test == "wq0" ? 1 : int.Parse(test[1..]);
        // At150 units multiple fan rays intersect Ashe's hitbox, exercising cross-arrow de-duplication.
        enemy.SetPosition(new Vector2(7150, 7000));
        Rank(0, test == "wq0" ? 0 : 1); var w = Rank(1, wr);
        float mana = ashe.Stats.CurrentMana, hp = enemy.Stats.CurrentHealth, speedBefore = enemy.Stats.GetTrueMoveSpeed();
        int missiles = 0, hits = 0; var token = new object();
        ApiEventManager.OnLaunchMissile.AddListener(token, ashe.Spells[(short)SpellSlotType.ExtraSlots], (s, m) => missiles++, false);
        ApiEventManager.OnDealDamage.AddListener(token, ashe, d => { if (d.Target == enemy) hits++; }, false);
        Check("w_cast", Cast(w, ashe.Position + new Vector2(500, 0)), new { rank = wr });
        Advance(1200);
        float damage = hp - enemy.Stats.CurrentHealth, expected = 30 + 10 * wr + 100;
        Check("w_seven_arrows", missiles == 7, new { missiles });
        Check("w_single_damage_per_victim", hits == 1 && Near(damage, expected), new { hits, damage, expected });
        Check("w_cost", Near(mana - ashe.Stats.CurrentMana, 60), new { spent = mana - ashe.Stats.CurrentMana });
        Check("w_cooldown", Near(w.GetCooldown(), 19 - 3 * wr), new { expected = 19 - 3 * wr, actual = w.GetCooldown() });
        Check("w_q_slow", enemy.HasBuff("AsheFrostSlow") == (test != "wq0") && Near(enemy.Stats.GetTrueMoveSpeed(), speedBefore * (test == "wq0" ? 1 : .85f)), new { speedBefore, speed = enemy.Stats.GetTrueMoveSpeed(), qRank = ashe.Spells[0].CastInfo.SpellLevel });
        Check("w_cd_reject", !Cast(w, ashe.Position + new Vector2(500, 0)), w.CurrentCooldown);
        Advance(2200); Check("w_slow_expires", !enemy.HasBuff("AsheFrostSlow"), enemy.Stats.MoveSpeed.Total);
    }
    else if (test.StartsWith("q") && int.TryParse(test[1..], out var qr))
    {
        enemy.SetPosition(new Vector2(7550, 7000)); var q = Rank(0, qr);
        var mana = ashe.Stats.CurrentMana; var speed = enemy.Stats.GetTrueMoveSpeed(); var hp = enemy.Stats.CurrentHealth;
        Check("q_toggle_on", Cast(q), new { rank = qr }); Advance(100);
        Check("q_toggle_free", q.Toggle && Near(ashe.Stats.CurrentMana, mana), new { q.Toggle, ashe.Stats.CurrentMana });
        Check("q_attack_launch", AttackOnce(ashe, enemy, false), "real basic missile");
        Check("q_attack_cost", Near(mana - ashe.Stats.CurrentMana, 8), new { spent = mana - ashe.Stats.CurrentMana });
        // Exercise paid-flight attribution, not the toggle state at impact.
        Check("q_toggle_off_in_flight", Cast(q), q.Toggle); Advance(800);
        Check("q_no_bonus_damage", Near(hp - enemy.Stats.CurrentHealth, 100), new { actual = hp - enemy.Stats.CurrentHealth });
        var fraction = (.10f + .05f * qr);
        Check("q_paid_flight_slow", enemy.HasBuff("AsheFrostSlow") && Near(enemy.Stats.GetTrueMoveSpeed(), speed * (1 - fraction)), new { speed, actual = enemy.Stats.GetTrueMoveSpeed(), fraction });
        Advance(2100); Check("q_slow_expiry", Near(enemy.Stats.GetTrueMoveSpeed(), speed), enemy.Stats.GetTrueMoveSpeed());
        q.SetCooldown(0, true); Cast(q); Advance(100); ashe.Stats.CurrentMana = 7;
        Check("q_low_mana_attack", AttackOnce(ashe, enemy), "normal attack remains legal");
        Check("q_low_mana_disables", !q.Toggle && Near(ashe.Stats.CurrentMana, 7) && !enemy.HasBuff("AsheFrostSlow"), new { q.Toggle, ashe.Stats.CurrentMana });
    }
    else if (test.StartsWith("e") && int.TryParse(test[1..], out var er))
    {
        var e = Rank(2, er); var endpoint = new Vector2(8000, 8000); enemy.SetPosition(endpoint + new Vector2(150, 0));
        var mana = ashe.Stats.CurrentMana;
        Check("e_cast", Cast(e, endpoint), new { rank = er }); Advance(2300);
        var regions = game.ObjectManager.GetObjects().Values.OfType<Region>().Where(r => r.Team == ashe.Team && r.GrantVision).ToArray();
        Check("e_terminal_vision_region", regions.Any(r => Near(r.Lifetime, 5) && Near(r.VisionRadius, 1000)), regions.Select(r => new { r.Lifetime, r.VisionRadius }).ToArray());
        var terminal = regions.FirstOrDefault(r => Near(r.Lifetime, 5) && Near(r.VisionRadius, 1000));
        Check("e_actual_team_vision", TeamHasVision(ashe.Team, enemy), new { targetPos = enemy.Position.ToString(), regionPos = terminal?.Position.ToString(), blocked = terminal != null && game.Map.NavigationGrid.IsAnythingBetween(terminal, enemy, true) });
        Check("e_cost_cooldown_range", Near(mana, ashe.Stats.CurrentMana) && Near(e.GetCooldown(), 65 - er * 5) && Near(e.GetCurrentCastRange(), 1750 + er * 750), new { cost = mana - ashe.Stats.CurrentMana, cooldown = e.GetCooldown(), range = e.GetCurrentCastRange() });
        var gold = ScriptValue(ashe, "HawkshotGold"); enemy.TakeDamage(ashe, 20000, DamageType.DAMAGE_TYPE_TRUE, DamageSource.DAMAGE_SOURCE_SPELL, false);
        Advance(50);
        Check("e_kill_bonus", Near(ScriptValue(ashe, "HawkshotGold") - gold, 3), new { gold = ScriptValue(ashe, "HawkshotGold"), enemy.IsDead, enemy.Stats.CurrentHealth });
        Advance(5500); Check("e_vision_expires", !game.ObjectManager.GetObjects().Values.OfType<Region>().Any(r => r.Team == ashe.Team && r.GrantVision && Near(r.Lifetime, 5) && Vector2.DistanceSquared(r.Position, endpoint) < 1), "terminal region removed");
    }
    else if ((test.StartsWith("r") && int.TryParse(test[1..], out _)) || test == "overlap")
    {
        int rr = test == "overlap" ? 1 : int.Parse(test[1..]); var r = Rank(3, rr);
        var hp = enemy.Stats.CurrentHealth; var splashHp = splash.Stats.CurrentHealth; var mana = ashe.Stats.CurrentMana;
        Check("r_cast", Cast(r, enemy.Position), new { rank = rr });
        Check("r_hit", Until(() => enemy.HasBuff("AsheArrowStun"), 2000), "real missile hit");
        float expected = 75 + 175 * rr + 100;
        Check("r_ap_magic_damage", Near(hp - enemy.Stats.CurrentHealth, expected) && Near(splashHp - splash.Stats.CurrentHealth, expected / 2), new { damage = hp - enemy.Stats.CurrentHealth, splash = splashHp - splash.Stats.CurrentHealth, expected });
        Check("r_cost_cooldown", Near(mana - ashe.Stats.CurrentMana, 100) && Near(r.GetCooldown(), 110 - rr * 10), new { spent = mana - ashe.Stats.CurrentMana, cooldown = r.GetCooldown() });
        Check("r_splash_slow", splash.HasBuff("AsheArrowSlow"), splash.Stats.MoveSpeed.Total);
        if (test == "overlap") AddBuff("AsheArrowStun", 3, 1, r, enemy, other);
        Advance(1100);
        Check("r_stun_duration_and_overlap", enemy.Status.HasFlag(StatusFlags.Stunned) == (test == "overlap"), new { status = enemy.Status.ToString(), test });
        Advance(2200); Check("r_effects_expire", !enemy.Status.HasFlag(StatusFlags.Stunned) && !splash.HasBuff("AsheArrowSlow"), enemy.Status.ToString());
    }
    else if (test == "multicast")
    {
        other.SetPosition(new Vector2(7000, 7100));
        Rank(0, 1); var w = Rank(1, 1);
        other.Spells[0].SetLevel(1); other.Spells[1].SetLevel(1);
        var hp = enemy.Stats.CurrentHealth; var mana = ashe.Stats.CurrentMana; var otherMana = other.Stats.CurrentMana;
        Check("two_ashe_w_casts", Cast(w, enemy.Position) && other.Spells[1].Cast(enemy.Position, enemy.Position), "both normal casts accepted");
        Advance(1200);
        Check("w_contexts_per_instance", Near(hp - enemy.Stats.CurrentHealth, 280), new { damage = hp - enemy.Stats.CurrentHealth, expected = 280 });
        Check("w_costs_per_instance", Near(mana - ashe.Stats.CurrentMana, 60) && Near(otherMana - other.Stats.CurrentMana, 60), new { first = mana - ashe.Stats.CurrentMana, second = otherMana - other.Stats.CurrentMana });
    }
    else if (test == "death")
    {
        var r = Rank(3, 1); Check("death_precast", Cast(r, enemy.Position), "normal R cast");
        Check("death_stun_applied", Until(() => enemy.HasBuff("AsheArrowStun"), 2000), enemy.Status.ToString());
        enemy.TakeDamage(other, 20000, DamageType.DAMAGE_TYPE_TRUE, DamageSource.DAMAGE_SOURCE_SPELL, false);
        Advance(50);
        Check("death_cleans_temporary_stun", enemy.IsDead && !enemy.HasBuff("AsheArrowStun") && !enemy.Status.HasFlag(StatusFlags.Stunned), new { enemy.IsDead, status = enemy.Status.ToString() });
        ashe.TakeDamage(other, 20000, DamageType.DAMAGE_TYPE_TRUE, DamageSource.DAMAGE_SOURCE_SPELL, false);
        Advance(50);
        r.SetCooldown(0, true);
        Check("real_dead_caster_reject", ashe.IsDead && !Cast(r, splash.Position), ashe.IsDead);
    }
    else if (test is "focus_endpoint1" or "focus_endpoint18")
    {
        // Riot3.10's original notes establish rates4/5/6/7/8. Only the endpoint
        // rates are asserted here: intermediate level breakpoints remain unverified.
        ashe.Stats.Level = test == "focus_endpoint18" ? (byte)18 : (byte)1;
        Advance(5000);
        var before = ScriptValue(ashe, "FocusStacks");
        Advance(1000);
        var delta = ScriptValue(ashe, "FocusStacks") - before;
        var expected = test == "focus_endpoint18" ? 8 : 4;
        Check("focus_primary_rate_endpoint", Near(delta, expected, .01f), new { ashe.Stats.Level, before, delta, expected });
    }
    else if (test == "focus")
    {
        Advance(2900); Check("focus_wait_three_seconds", Near(ScriptValue(ashe, "FocusStacks"), 0), ScriptValue(ashe, "FocusStacks"));
        Advance(25000); Check("focus_reaches100", Near(ScriptValue(ashe, "FocusStacks"), 100), ScriptValue(ashe, "FocusStacks"));
        var hp = enemy.Stats.CurrentHealth;
        Check("focus_attack_launch", AttackOnce(ashe, enemy), "normal engine attack");
        Check("focus_guaranteed_crit", Near(hp - enemy.Stats.CurrentHealth, 200), hp - enemy.Stats.CurrentHealth);
        Check("focus_consumes_once", Near(ScriptValue(ashe, "FocusStacks"), 0), ScriptValue(ashe, "FocusStacks"));
        Check("focus_instance_isolation", Near(ScriptValue(other, "FocusStacks"), 100), ScriptValue(other, "FocusStacks"));
    }
    else if (test == "flight")
    {
        enemy.SetPosition(new Vector2(9500, 7000)); splash.SetPosition(new Vector2(9500, 7500));
        var r = Rank(3, 1); var hp = enemy.Stats.CurrentHealth;
        Check("flight_first_cast", Cast(r, enemy.Position), "rank1 AP100"); Advance(400);
        Rank(3, 3); ashe.Stats.AbilityPower.BaseValue = 500;
        Check("flight_recast", Cast(r, splash.Position), "rank3 AP500");
        Check("flight_first_hit", Until(() => enemy.HasBuff("AsheArrowStun"), 3000), "first hit");
        Check("flight_damage_snapshot", Near(hp - enemy.Stats.CurrentHealth, 350), hp - enemy.Stats.CurrentHealth);
        Advance(1600); Check("flight_long_stun", enemy.Status.HasFlag(StatusFlags.Stunned), enemy.Status.ToString());
        Advance(1900); Check("flight_stun_expires", !enemy.Status.HasFlag(StatusFlags.Stunned), enemy.Status.ToString());
    }
    else if (test == "negative")
    {
        var w = ashe.Spells[1]; var mana = ashe.Stats.CurrentMana;
        Check("rank0_rejected", !Cast(w, enemy.Position) && Near(ashe.Stats.CurrentMana, mana), w.CastInfo.SpellLevel);
        Rank(1, 1); ashe.Stats.CurrentMana = 0;
        Check("mana_rejected", !Cast(w, enemy.Position), ashe.Stats.CurrentMana); ashe.Stats.CurrentMana = 10000;
        var e = Rank(2, 1); mana = ashe.Stats.CurrentMana;
        Check("e_out_of_range_rejected", !Cast(e, ashe.Position + new Vector2(3000, 0)) && Near(mana, ashe.Stats.CurrentMana), e.GetCurrentCastRange());
        ashe.SetSpellToCast(null, Vector2.Zero); Stop(ashe);
        var invalidR = Rank(3, 4);
        Check("r_invalid_rank_rejected", !Cast(invalidR, enemy.Position) && Near(mana, ashe.Stats.CurrentMana), invalidR.CastInfo.SpellLevel);
        var stun = AddBuff("AsheArrowStun", 1, 1, ashe.Spells[3], ashe, other);
        Advance(25);
        Check("stunned_rejected", !Cast(w, enemy.Position), ashe.Status.ToString()); Advance(1100);
        enemy.Stats.IsTargetable = false; enemy.SetStatus(StatusFlags.Targetable, false);
        var r = Rank(3, 1); var hp = enemy.Stats.CurrentHealth; Cast(r, enemy.Position); Advance(1500);
        Check("untargetable_ignored", Near(enemy.Stats.CurrentHealth, hp), enemy.Stats.CurrentHealth);
        other.SetPosition(new Vector2(7200, 7000)); var allyHp = other.Stats.CurrentHealth;
        Rank(1, 1); Cast(w, other.Position); Advance(1000);
        Check("ally_ignored", Near(allyHp, other.Stats.CurrentHealth), other.Stats.CurrentHealth);
        ashe.TakeDamage(enemy, 20000, DamageType.DAMAGE_TYPE_TRUE, DamageSource.DAMAGE_SOURCE_SPELL, false); Advance(50); w.SetCooldown(0, true);
        Check("dead_rejected", !Cast(w, enemy.Position), ashe.IsDead);
    }
    else throw new ArgumentException($"Unknown case {test}");
}
catch (Exception e) { failures.Add("exception"); checks["exception"] = e.ToString(); Console.Error.WriteLine(e); }
File.WriteAllText(args[1], JsonSerializer.Serialize(new { champion = "Ashe", test_case = test, checks, failed_checks = failures, passed_all = failures.Count == 0 }, new JsonSerializerOptions { WriteIndented = true }));
return failures.Count == 0 ? 0 : 1;
