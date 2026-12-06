using System;
using System.Collections.Generic;
using System.Linq;
using GameServerCore.Enums;
using GameServerLib.GameObjects.AttackableUnits;
using LeagueSandbox.GameServer.GameObjects;
using LeagueSandbox.GameServer.GameObjects.AttackableUnits;
using LeagueSandbox.GameServer.GameObjects.AttackableUnits.AI;
using static LeagueSandbox.GameServer.API.ApiFunctionManager;

namespace MapScripts.Map11
{
    // Values are pinned in tools/WorldRulesTests/OBJECTIVES_4_20.md. In particular
    // these are the 4.20 rewards, before the 4.21 dragon order/duration changes.
    public static class ObjectiveRewards
    {
        private static readonly Dictionary<TeamId, int> DragonKills = new Dictionary<TeamId, int>();
        public const float BaronDuration = 240f;
        public const float AspectDuration = 180f;

        public static void Initialize() { DragonKills.Clear(); }
        public static bool HasActiveBuff(AttackableUnit unit, string name)
        {
            var buff = unit.GetBuffWithName(name);
            return buff != null && !buff.Elapsed();
        }
        public static int GetDragonKills(TeamId team) => DragonKills.TryGetValue(team, out var kills) ? kills : 0;
        public static Champion GetKillerChampion(AttackableUnit killer)
        {
            if (killer is Champion champion) return champion;
            return (killer as Minion)?.Owner as Champion;
        }

        public static int GetActiveDragonStacks(Champion champion)
        {
            var buff = champion.GetBuffWithName("S5Test_DragonSlayerBuff");
            return buff == null || buff.Elapsed() ? 0 : buff.StackCount + (HasActiveBuff(champion, "S5Test_AspectOfTheDragon") ? 1 : 0);
        }

        public static void OnDragonDeath(DeathData death)
        {
            var killer = GetKillerChampion(death.Killer);
            if (killer == null) return;
            death.Killer = killer;
            var dragon = (Monster)death.Unit;
            var team = GetAllPlayersFromTeam(killer.Team);
            var enemy = GetAllPlayersFromTeam(killer.Team == TeamId.TEAM_BLUE ? TeamId.TEAM_PURPLE : TeamId.TEAM_BLUE);
            var nearby = team.FindAll(champion => !champion.IsDead && System.Numerics.Vector2.DistanceSquared(champion.Position, dragon.Position) <= 2000f * 2000f);
            float teamAverage = team.Count == 0 ? 1 : team.Average(champion => (float)champion.Stats.Level);
            float enemyAverage = enemy.Count == 0 ? teamAverage : enemy.Average(champion => (float)champion.Stats.Level);
            // 3.14 introduced the local level-scaled pool and catch-up rules;
            // 4.20 halves that pool. Never also award the killer the base pool.
            var experience = DragonExperiencePool(dragon.Stats.Level);
            dragon.Stats.ExpGivenOnDeath.BaseValue = 0;
            foreach (var champion in nearby)
                champion.AddExperience(experience / nearby.Count * DragonExperienceMultiplier(dragon.Stats.Level, champion.Stats.Level, teamAverage, enemyAverage));
            int kills = GetDragonKills(killer.Team) + 1;
            DragonKills[killer.Team] = kills;
            foreach (var champion in GetAllPlayersFromTeam(killer.Team))
            {
                AddBuff("S5Test_DragonSlayerBuff", 0, (byte)Math.Min(kills, 4), null, champion, death.Unit as Monster, true);
                if (kills >= 5 && !champion.IsDead)
                    AddBuff("S5Test_AspectOfTheDragon", AspectDuration, 1, null, champion, death.Unit as Monster);
            }
        }

        public static float DragonExperiencePool(int dragonLevel) => 75f + 20f * (Math.Max(6, Math.Min(15, dragonLevel)) - 6);
        public static float DragonExperienceMultiplier(int dragonLevel, int championLevel, float teamAverage, float enemyAverage)
        {
            var deficit = Math.Max(0, dragonLevel - championLevel);
            return 1f + Math.Min(2f, .25f * Math.Max(0, enemyAverage - teamAverage) + .15f * deficit * deficit);
        }

        public static void OnBaronDeath(DeathData death)
        {
            var killer = GetKillerChampion(death.Killer);
            if (killer == null) return;
            death.Killer = killer;
            var baron = (Monster)death.Unit;
            var team = GetAllPlayersFromTeam(killer.Team);
            var nearby = team.FindAll(champion => !champion.IsDead && System.Numerics.Vector2.DistanceSquared(champion.Position, baron.Position) <= 2000f * 2000f);
            var localExperience = baron.Stats.ExpGivenOnDeath.Total;
            // Base monster Die otherwise gives all local XP exclusively to the
            // killer. Baron shares this separate pool between nearby teammates.
            baron.Stats.ExpGivenOnDeath.BaseValue = 0;
            foreach (var champion in team)
            {
                champion.AddGold(baron, baron.CharData.GlobalGoldGivenOnDeath);
                champion.AddExperience(baron.CharData.GlobalExpGivenOnDeath);
                if (nearby.Contains(champion)) champion.AddExperience(localExperience / nearby.Count);
                if (!champion.IsDead) AddBuff("ExaltedWithBaronNashor", BaronDuration, 1, null, champion, baron);
            }
        }

        public static float BaronCombatBonus(float gameTimeMilliseconds)
        {
            // Existing Riot-era formula also matches the pre-8.4 25-at-20:00 /
            // 40-at-27:30 endpoints. No removed regeneration is ported with it.
            return Math.Max(20f, Math.Min(40f, gameTimeMilliseconds / 30000f - 15f));
        }

    }
}
