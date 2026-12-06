using System.Text.Json;
using System.Text.Json.Nodes;
using GameServerCore.Enums;
using GameServerLib.GameObjects.AttackableUnits;
using LeagueSandbox.GameServer;
using LeagueSandbox.GameServer.API;
using LeagueSandbox.GameServer.GameObjects.AttackableUnits.AI;
using LeagueSandbox.GameServer.Inventory;
using LeagueSandbox.GameServer.Logging;
using log4net;
using log4net.Repository.Hierarchy;

if(args.Length < 2 || args.Length > 3) return 2;
var checks = new Dictionary<string, object?>();
var failures = new List<string>();
var errors = new Rune5366Errors();
void Check(string name, bool passed, object observed)
{
    checks[name] = new { passed, observed };
    if(!passed) failures.Add(name);
    Console.WriteLine($"RUNE5366 {name}: {(passed ? "PASS" : "FAIL")} {JsonSerializer.Serialize(observed)}");
}
bool Near(float a,float b,float epsilon=.02f) => Math.Abs(a-b)<epsilon;
float Reduction(Champion champion)
{
    var property = champion.Stats.GetType().GetProperty("DeathTimeReduction") ?? throw new MissingMemberException("Common engine lacks DeathTimeReduction; rebuild common engine before accepting this probe.");
    return Convert.ToSingle(property.GetValue(champion.Stats));
}
string Hash(string path) => Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(File.ReadAllBytes(path))).ToLowerInvariant();
var profilePath=Path.GetFullPath(args[1])+".profile.json";
Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(args[1]))!);
try
{
    _=LoggerProvider.GetLogger(); errors.ActivateOptions();
    foreach(var repository in LogManager.GetAllRepositories())
        if(repository is Hierarchy hierarchy){hierarchy.Root.AddAppender(errors);hierarchy.Configured=true;}
    var profile=JsonNode.Parse(File.ReadAllText(args[0]),documentOptions:new JsonDocumentOptions{CommentHandling=JsonCommentHandling.Skip})!.AsObject();
    var template=profile["players"]![0]!.ToJsonString();
    var players=new JsonArray();
    foreach(var (id,quints) in new[]{(1,0),(2,1),(3,3)})
    {
        var player=JsonNode.Parse(template)!;
        player["playerId"]=id;player["name"]="RevivalQuints"+quints;player["champion"]="Ezreal";player["team"]="BLUE";
        player["summoner1"]="SummonerHeal";player["summoner2"]="SummonerFlash";
        player["talents"]=new JsonObject();
        var runes=new JsonObject();
        for(var slot=1;slot<=27;slot++)runes[slot.ToString()]=slot<=9?5245:slot<=18?5317:5289;
        for(var slot=28;slot<28+quints;slot++)runes[slot.ToString()]=5366;
        player["runes"]=runes;players.Add(player);
    }
    profile["players"]=players;
    File.WriteAllText(profilePath,profile.ToJsonString(new JsonSerializerOptions{WriteIndented=true}));
    var port=args.Length==3?ushort.Parse(args[2]):(ushort)61001;
    var game=new GameServerLauncher(port,profile.ToJsonString(),420).game;
    game.Map.MapScript.MapScriptMetadata.MinionSpawnEnabled=false;
    game.Start();
    var champions=game.PlayerManager.GetPlayers().OrderBy(p=>p.ClientId).Select(p=>p.Champion).ToArray();
    for(var i=0;i<champions.Length;i++)champions[i].TeleportTo(7000+i*100,7000);
    var expected=new[]{0f,.05f,.15f};
    Check("negative_flat_CDR_imported_as_positive",Near(game.ItemManager.GetItemType(5295).CooldownReduction.FlatBonus,.008334f,.000001f),game.ItemManager.GetItemType(5295).CooldownReduction.FlatBonus);
    Check("negative_growth_CDR_imported_as_positive",Near(game.ItemManager.GetItemType(5296).GetRuneLevelModifier(18).CooldownReduction.FlatBonus,.0009278f*18,.000001f),game.ItemManager.GetItemType(5296).GetRuneLevelModifier(18).CooldownReduction.FlatBonus);
    for(var i=0;i<champions.Length;i++)
    {
        var owner=champions[i];
        var runeCount=owner.Inventory.GetAllItems(includeRunes:true).Count(x=>x.ItemData.ItemId>=5000);
        Check("legal_page_"+i,owner.RuneList.Runes.Count==new[]{27,28,30}[i] && runeCount==new[]{27,28,30}[i],new{count=owner.RuneList.Runes.Count,runeCount});
        Check("reduction_initial_"+i,Near(Reduction(owner),expected[i],.00001f),new{expected=expected[i],observed=Reduction(owner)});
    }
    var rejected=false;
    try {var invalid=new RuneCollection();invalid.Add(1,5366);invalid.Initialize(champions[0],game.ItemManager);}catch(InvalidOperationException){rejected=true;}
    Check("quint_cannot_use_mark_slot",rejected && Near(Reduction(champions[0]),0),new{rejected,reduction=Reduction(champions[0])});
    rejected=false;
    try {var invalid=new RuneCollection();invalid.Add(31,5366);}catch(ArgumentOutOfRangeException){rejected=true;}
    Check("fourth_quint_cannot_use_slot31",rejected,rejected);
    var observedDeathDuration=new Dictionary<uint,float>();
    var listener=new object();
    foreach(var champion in champions)ApiEventManager.OnDeath.AddListener(listener,champion,data=>observedDeathDuration[data.Unit.NetId]=data.DeathDuration);
    void KillAll()
    {
        foreach(var owner in champions)owner.TakeDamage(null!,owner.Stats.CurrentHealth+100,DamageType.DAMAGE_TYPE_TRUE,DamageSource.DAMAGE_SOURCE_SPELL,false);
        game.Update(1);
    }
    KillAll();
    var delays=champions.Select(x=>x.RespawnTimer).ToArray();
    var baseline=champions[0].GetRespawnDelayMilliseconds();
    for(var i=0;i<champions.Length;i++)
    {
        Check("death_timer_"+i,champions[i].IsDead && Near(delays[i],baseline*(1-expected[i])),new{baseline,expected=baseline*(1-expected[i]),observed=delays[i]});
        Check("death_packet_seconds_"+i,Near(observedDeathDuration[champions[i].NetId],delays[i]/1000),new{observed=observedDeathDuration[champions[i].NetId],expected=delays[i]/1000});
    }
    var elapsed=0f;
    void AdvanceTo(float target)
    {
        while(elapsed<target){var step=Math.Min(10,target-elapsed);game.Update(step);elapsed+=step;}
    }
    AdvanceTo(delays[2]-1);
    Check("three_quints_still_dead_before_deadline",champions[2].IsDead,new{elapsed,delay=delays[2]});
    AdvanceTo(delays[2]);
    Check("three_quints_respawn_first",!champions[2].IsDead && champions[1].IsDead && champions[0].IsDead,new{elapsed,dead=champions.Select(x=>x.IsDead)});
    AdvanceTo(delays[1]);
    Check("one_quint_respawns_next",!champions[1].IsDead && champions[0].IsDead,new{elapsed,dead=champions.Select(x=>x.IsDead)});
    AdvanceTo(delays[0]);
    Check("baseline_respawns_last",champions.All(x=>!x.IsDead),new{elapsed,dead=champions.Select(x=>x.IsDead)});
    for(var i=0;i<champions.Length;i++)
    {
        var owner=champions[i];
        owner.RuneList.Initialize(owner,game.ItemManager);
        Check("reduction_persists_respawn_"+i,Near(Reduction(owner),expected[i],.00001f),Reduction(owner));
        owner.LevelUp(true);
        Check("reduction_unchanged_levelup_"+i,owner.Stats.Level==2 && Near(Reduction(owner),expected[i],.00001f),new{owner.Stats.Level,reduction=Reduction(owner)});
    }
    KillAll();
    baseline=champions[0].GetRespawnDelayMilliseconds();
    for(var i=0;i<champions.Length;i++)Check("level2_death_timer_"+i,Near(champions[i].RespawnTimer,baseline*(1-expected[i])),new{baseline,expected=baseline*(1-expected[i]),observed=champions[i].RespawnTimer});
    elapsed=0;AdvanceTo(baseline);
    Check("second_respawn_keeps_runes",champions.Select((x,i)=>!x.IsDead && Near(Reduction(x),expected[i],.00001f)).All(x=>x),champions.Select(x=>new{x.IsDead,reduction=Reduction(x)}));
    ApiEventManager.OnDeath.RemoveListener(listener);
    game.Stop();
}
catch(Exception exception){Check("exception",false,exception.ToString());}
Check("no_script_runtime_errors",errors.Messages.Count==0,errors.Messages);
File.WriteAllText(args[1],JsonSerializer.Serialize(new{checks,failures,passed=failures.Count==0,engineSha256=Hash(typeof(Game).Assembly.Location),effectiveProfilePath=profilePath,effectiveProfileSha256=File.Exists(profilePath)?Hash(profilePath):null,source="https://ddragon.leagueoflegends.com/cdn/4.20.1/data/en_US/rune.json",rune=5366,note="Legal 27 baseline runes plus 0,1,3 revival quints; simulated lethal damage, timer packets, actual Game.Update respawn, level-up and repeat death."},new JsonSerializerOptions{WriteIndented=true}));
return failures.Count==0?0:1;

sealed class Rune5366Errors:log4net.Appender.AppenderSkeleton
{
    public List<string> Messages{get;}=new();
    protected override void Append(log4net.Core.LoggingEvent entry){if(entry.Level>=log4net.Core.Level.Error)Messages.Add(entry.RenderedMessage+" "+entry.GetExceptionString());}
}
