using System.Globalization;
using System.Numerics;
using System.Security.Cryptography;
using System.Text.Json;
using GameServerCore.Enums;
using LeagueSandbox.GameServer;
using LeagueSandbox.GameServer.API;
using LeagueSandbox.GameServer.GameObjects.AttackableUnits.AI;
using LeagueSandbox.GameServer.GameObjects.SpellNS;

CultureInfo.DefaultThreadCurrentCulture = CultureInfo.InvariantCulture;
CultureInfo.DefaultThreadCurrentUICulture = CultureInfo.InvariantCulture;
if (args.Length is < 4 or > 5) { Console.Error.WriteLine("MalphiteUnstoppableTests <Content> <result> <port> <janna|leona> [expected-core-sha256]"); return 2; }
var checks = new Dictionary<string, object>();
var failures = new List<string>();
var errors = new ErrorCapture();
var scenario = args[3];
var expectedCore = args.Length == 5 ? args[4] : "78B4965EBB50DA0EA6535BA7B476849A2553E6122F00583C9205813E1D3A7993";
var actualCore = Convert.ToHexString(SHA256.HashData(File.ReadAllBytes(typeof(Game).Assembly.Location)));
Game? game = null;
void Check(string name, bool pass, object observed) { checks[name] = new { passed = pass, observed }; if (!pass) failures.Add(name); Console.WriteLine($"UNSTOPPABLE {name} {(pass ? "PASS" : "FAIL")} {JsonSerializer.Serialize(observed)}"); }
try
{
    Check("approved_runtime_loaded", actualCore == expectedCore, actualCore);
    if (scenario is not ("janna" or "leona")) throw new ArgumentException("Unknown scenario");
    _ = LeagueSandbox.GameServer.Logging.LoggerProvider.GetLogger();
    foreach (var repository in log4net.LogManager.GetAllRepositories())
        if (repository is log4net.Repository.Hierarchy.Hierarchy hierarchy) { hierarchy.Root.AddAppender(errors); hierarchy.Configured = true; }
    string[] names = { "Malphite", "Malphite", "Janna", "Leona" };
    var config = JsonSerializer.Serialize(new
    {
        players = names.Select((name, i) => new { playerId = i + 1, blowfishKey = "17BLOhi6KZsTtldTsizvHg==", rank = "DIAMOND", name = "Control" + i, champion = name, team = i < 2 ? "BLUE" : "PURPLE", skin = 0, summoner1 = "SummonerHeal", summoner2 = "SummonerFlash", ribbon = 0, icon = 0, runes = new Dictionary<string, int>(), talents = new Dictionary<string, int>() }),
        game = new { map = 11, gameMode = "CLASSIC", dataPackage = "LeagueSandbox-Scripts" },
        gameInfo = new { MANACOSTS_ENABLED = true, COOLDOWNS_ENABLED = true, CHEATS_ENABLED = false, MINION_SPAWNS_ENABLED = false, CONTENT_PATH = Path.GetFullPath(args[0]), IS_DAMAGE_TEXT_GLOBAL = false }, forcedStart = 60
    });
    game = new GameServerLauncher(ushort.Parse(args[2]), config, 420).game;
    game.Start(); game.Map.MapScript.MapScriptMetadata.MinionSpawnEnabled = false;
    var champions = game.PlayerManager.GetPlayers().Select(p => p.Champion).ToArray();
    var mal = champions[0]; var control = champions[1]; var janna = champions[2]; var leona = champions[3];
    foreach (var champion in champions)
    {
        champion.PauseAI(true); champion.SetTargetUnit(null, true); champion.UpdateMoveOrder(OrderType.Hold, false);
        champion.AddExperience(game.Map.MapData.ExpCurve[4] - champion.Stats.Experience, false);
    }
    mal.SetPosition(new Vector2(7000, 7000));
    // Solar Flare resolves 500ms after its cast, while R travels about667units
    // in that time. The uncharged tornado meets R earlier, around x7350.
    var crossing = new Vector2(scenario == "leona" ? 7667 : 7350, 7000);
    control.SetPosition(crossing);
    janna.SetPosition(new Vector2(7350, 7300)); leona.SetPosition(crossing + new Vector2(0, 400));
    mal.Spells[3].SetLevel(1); janna.Spells[0].SetLevel(1); leona.Spells[3].SetLevel(1);
    void Advance(float ms) { while (ms > 0) { var step = Math.Min(5, ms); game.Update(step); ms -= step; } }
    bool Until(Func<bool> predicate, float ms) { while (!predicate() && ms > 0) { Advance(5); ms -= 5; } return predicate(); }
    bool CastWait(Champion caster, short slot, Vector2 position)
    {
        var spell = caster.Spells[slot];
        var accepted = caster.CanCast(spell) && spell.Cast(position, position);
        if (accepted) Until(() => spell.State != SpellState.STATE_CASTING, 1000);
        return accepted;
    }
    bool CastJanna(Vector2 origin, Vector2 aim)
    {
        janna.SetPosition(origin); Advance(5);
        if (!CastWait(janna, 0, aim)) return false;
        return CastWait(janna, 0, aim); // Actual explicit free release of the existing charge.
    }
    Advance(100);
    Check("controlled_level6_fixture", champions.All(c => c.Stats.Level == 6), champions.Select(c => new { c.Model, c.Stats.Level }).ToArray());
    var attacker = scenario == "janna" ? janna : leona;
    var observedHits = new List<object>(); var controlHits = 0; var malHits = 0;
    float firstRawDamage = 0, firstAppliedDamage = 0;
    var hitWhileDashing = false; var hitWithImmunity = false;
    var capture = new object();
    ApiEventManager.OnTakeDamage.AddListener(capture, mal, hit =>
    {
        if (hit.Attacker != attacker || hit.DamageType != DamageType.DAMAGE_TYPE_MAGICAL) return;
        malHits++; hitWhileDashing |= mal.MovementParameters != null;
        if (malHits == 1) { firstRawDamage = hit.Damage; firstAppliedDamage = hit.HealthDamage + hit.AbsorbedDamage; }
        hitWithImmunity |= mal.IsCrowdControlImmune(scenario == "janna" ? BuffType.KNOCKUP : BuffType.STUN);
        observedHits.Add(new { target = "dashing Malphite", time = game.GameTime, hit.Damage, hit.HealthDamage, hit.AbsorbedDamage, dash = mal.MovementParameters != null, position = mal.Position.ToString() });
    });
    ApiEventManager.OnTakeDamage.AddListener(capture, control, hit =>
    {
        if (hit.Attacker != attacker || hit.DamageType != DamageType.DAMAGE_TYPE_MAGICAL) return;
        controlHits++; observedHits.Add(new { target = "stationary control", time = game.GameTime, hit.Damage, hit.HealthDamage, position = control.Position.ToString() });
    });
    var end = new Vector2(8000, 7000); var mana = mal.Stats.CurrentMana;
    if (scenario == "leona") Check("enemy_leona_R_cast", CastWait(leona, 3, control.Position), new { position = control.Position.ToString() });
    Check("malphite_R_cast", CastWait(mal, 3, end), new { start = mal.Position.ToString() });
    var manaSpentOnCast = mana - mal.Stats.CurrentMana;
    Check("dash_and_scoped_immunity_active", Until(() => mal.MovementParameters != null, 600) && mal.IsCrowdControlImmune(BuffType.STUN) && mal.IsCrowdControlImmune(BuffType.KNOCKUP), new { dash = mal.MovementParameters != null, stunImmune = mal.IsCrowdControlImmune(BuffType.STUN), knockupImmune = mal.IsCrowdControlImmune(BuffType.KNOCKUP) });
    if (scenario == "janna") Check("enemy_janna_Q_cast_and_release", CastJanna(new Vector2(7350, 7300), new Vector2(7350, 6500)), new { origin = janna.Position.ToString() });
    var bothHit = Until(() => malHits > 0 && controlHits > 0, 1500);
    Check("real_enemy_spell_hits_both_targets", bothHit, observedHits.ToArray());
    Advance(5); // CC follows the damage callback within the real spell hit path.
    var controlHasCC = scenario == "janna" ? control.IsAirborne : control.Status.HasFlag(StatusFlags.Stunned);
    Check("same_spell_controls_stationary_target", controlHasCC, new { control.IsAirborne, status = control.Status.ToString(), controlHits });
    Check("spell_damage_still_applies_during_R", Math.Abs(firstRawDamage - (scenario == "janna" ? 60 : 150)) < .01f && firstAppliedDamage > 0,
        new { firstRawDamage, firstAppliedDamage, expectedRawDamage = scenario == "janna" ? 60 : 150 });
    Check("hardCC_hit_during_dash_is_rejected", hitWhileDashing && hitWithImmunity && mal.MovementParameters != null && !mal.IsAirborne && !mal.Status.HasFlag(StatusFlags.Stunned) && !mal.Status.HasFlag(StatusFlags.Rooted), new { hitWhileDashing, hitWithImmunity, dash = mal.MovementParameters != null, mal.IsAirborne, status = mal.Status.ToString(), malHits });
    Check("R_reaches_original_destination", Until(() => mal.MovementParameters == null, 1500) && Vector2.Distance(mal.Position, end) < 10, new { position = mal.Position.ToString(), distance = Vector2.Distance(mal.Position, end) });
    Check("R_cost_and_immunity_release", Math.Abs(manaSpentOnCast - 100) < .1f && !mal.IsCrowdControlImmune(BuffType.STUN) && !mal.IsCrowdControlImmune(BuffType.KNOCKUP), new { spentAtCast = manaSpentOnCast, stunImmune = mal.IsCrowdControlImmune(BuffType.STUN), knockupImmune = mal.IsCrowdControlImmune(BuffType.KNOCKUP) });
    // Controlled second phase resets only the enemy cooldown to prove the same
    // real CC is effective after R. This is explicitly not a continuous match.
    var beforeHits = malHits;
    if (scenario == "janna")
    {
        janna.Spells[0].SetCooldown(0, true);
        Check("postdash_janna_Q_cast", CastJanna(end + new Vector2(0, 300), end - new Vector2(0, 300)), new { position = mal.Position.ToString() });
    }
    else
    {
        leona.Spells[3].SetCooldown(0, true);
        Check("postdash_leona_R_cast", CastWait(leona, 3, mal.Position), new { position = mal.Position.ToString() });
    }
    var postCC = Until(() => malHits > beforeHits && (scenario == "janna" ? mal.IsAirborne : mal.Status.HasFlag(StatusFlags.Stunned)), 1800);
    Check("same_hardCC_effective_after_dash", postCC, new { malHits, beforeHits, mal.IsAirborne, status = mal.Status.ToString() });
    ApiEventManager.RemoveAllListenersForOwner(capture);
}
catch (Exception error) { failures.Add("exception"); checks["exception"] = error.ToString(); Console.Error.WriteLine(error); }
finally { game?.Stop(); }
Check("no_script_errors", errors.Errors.Count == 0, errors.Errors);
Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(args[1]))!);
File.WriteAllText(args[1], JsonSerializer.Serialize(new { scenario, fixture = "Controlled level6, normal stats/items/pages. Direct rank1 learning, positions, paused AI, and enemy second-phase cooldown reset. Not a complete match.", engineSha256 = actualCore, passed_all = failures.Count == 0, failures, checks }, new JsonSerializerOptions { WriteIndented = true }));
return failures.Count == 0 ? 0 : 1;

sealed class ErrorCapture : log4net.Appender.AppenderSkeleton
{
    public List<string> Errors { get; } = new();
    protected override void Append(log4net.Core.LoggingEvent item) { if (item.Level >= log4net.Core.Level.Error) Errors.Add(item.RenderedMessage + " " + item.GetExceptionString()); }
}
