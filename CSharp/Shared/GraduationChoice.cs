using System;
using System.Collections.Generic;
using System.Linq;
using Barotrauma;
using Barotrauma.Abilities;
using Barotrauma.Extensions;
using HarmonyLib;

namespace GraduationChoice
{
    /// <summary>
    /// Replaces the random tree of the Assistant's Graduation Ceremony with a choice.
    /// The talent tree override has a popup (like Apprenticeship) with one talent per job tree,
    /// named graduation_[job]_[tree number]. Only the options of the apprenticeship job can be
    /// selected (and, on clients with this mod's C#, only those are shown). When one is unlocked,
    /// every talent of that tree is given, the same way vanilla does, just not at random.
    /// Each option also has vanilla's random-tree ability (Talents.xml) as a fallback for when this C# isn't running;
    /// when it is, that ability is skipped on the options.
    /// </summary>
    public sealed partial class GraduationChoicePlugin : IAssemblyPlugin
    {
        private const string LogPrefix = "[Graduation Choice] ";
        private const string TalentPrefix = "graduation_";

        public static readonly Identifier ShowCaseIdentifier = "graduationchoice".ToIdentifier();

        // Same permanent stat vanilla Graduation Ceremony uses, so you can only graduate once
        // per character (also after a mind wipe), and characters that already graduated
        // with the vanilla talent can't do it a second time.
        private static readonly Identifier GraduatedStat = "graduationceremony".ToIdentifier();

        // Vanilla's talent. It stays in the graduation row (TalentTrees.xml) so characters who took it before this mod
        // keep it counted: no refunded point, and the row and the Apprentice tree stay finished. Nobody can pick it now.
        private static readonly Identifier VanillaGraduationTalent = "graduationceremony".ToIdentifier();

        // Fallback if the apprenticeship stat isn't known yet (e.g. picked in the same talent selection).
        private static readonly Dictionary<Identifier, Identifier> ApprenticeshipTalentToJob = new Dictionary<Identifier, Identifier>
        {
            { "apprenticeship_captain".ToIdentifier(), "captain".ToIdentifier() },
            { "apprenticeship_doctor".ToIdentifier(), "medicaldoctor".ToIdentifier() },
            { "apprenticeship_security".ToIdentifier(), "securityofficer".ToIdentifier() },
            { "apprenticeship_mechanic".ToIdentifier(), "mechanic".ToIdentifier() },
            { "apprenticeship_engineer".ToIdentifier(), "engineer".ToIdentifier() },
        };

        private Harmony harmony;

        public void Initialize()
        {
            harmony = new Harmony("com.graduationchoice");

            // All or nothing: half-patched, an option could give two trees or none.
            // If anything here fails, the options keep vanilla's random tree (the fallback in Talents.xml).
            try
            {
                harmony.Patch(
                    AccessTools.Method(typeof(CharacterAbilityUnlockApprenticeshipTalentTree), nameof(CharacterAbilityUnlockApprenticeshipTalentTree.InitializeAbility)),
                    prefix: new HarmonyMethod(AccessTools.Method(typeof(GraduationChoicePlugin), nameof(SkipVanillaGraduationPrefix))));

                harmony.Patch(
                    AccessTools.Method(typeof(Character), nameof(Character.GiveTalent), new[] { typeof(TalentPrefab), typeof(bool) }),
                    postfix: new HarmonyMethod(AccessTools.Method(typeof(GraduationChoicePlugin), nameof(GiveTalentPostfix))));

                harmony.Patch(
                    AccessTools.Method(typeof(TalentTree), nameof(TalentTree.IsViableTalentForCharacter),
                        new[] { typeof(Character), typeof(Identifier), typeof(IReadOnlyCollection<Identifier>) }),
                    postfix: new HarmonyMethod(AccessTools.Method(typeof(GraduationChoicePlugin), nameof(IsViableTalentPostfix))));
            }
            catch (Exception e)
            {
                harmony.UnpatchSelf();
                DebugConsole.ThrowError(LogPrefix + "Failed to patch the game, so Graduation Ceremony gives a random tree like vanilla.", e);
                return;
            }

            // Only hides the other jobs' options in the popup, so a failure here doesn't need the fallback.
            try
            {
                PatchClient(harmony);
            }
            catch (Exception e)
            {
                DebugConsole.ThrowError(LogPrefix + "Failed to patch the talent menu; every job's options stay visible in the popup.", e);
            }
        }

        /// <summary>Implemented in CSharp/Client (hides the other jobs' options in the popup). Not compiled on servers.</summary>
        partial void PatchClient(Harmony harmony);

        public void OnLoadCompleted() { }

        public void PreInitPatching() { }

        public void Dispose()
        {
            harmony?.UnpatchSelf();
            harmony = null;
        }

        /// <summary>Parses graduation_[job]_[number] into the job and a zero-based tree index.</summary>
        public static bool TryParseGraduationTalent(Identifier talent, out Identifier job, out int treeIndex)
        {
            job = Identifier.Empty;
            treeIndex = -1;
            string value = talent.Value;
            if (value == null || !value.StartsWith(TalentPrefix, StringComparison.OrdinalIgnoreCase)) { return false; }

            int separator = value.LastIndexOf('_');
            if (separator <= TalentPrefix.Length) { return false; }
            if (!int.TryParse(value.Substring(separator + 1), out int number) || number < 1) { return false; }

            job = value.Substring(TalentPrefix.Length, separator - TalentPrefix.Length).ToIdentifier();
            treeIndex = number - 1;
            return true;
        }

        /// <summary>
        /// The job the character chose in Apprenticeship, or Empty if none.
        /// pendingTalents: talents selected but not applied yet (so both can be picked in one go).
        /// </summary>
        public static Identifier GetApprenticeJob(CharacterInfo info, IEnumerable<Identifier> pendingTalents = null)
        {
            if (info == null) { return Identifier.Empty; }

            foreach (JobPrefab job in JobPrefab.Prefabs)
            {
                if (info.GetSavedStatValue(StatTypes.Apprenticeship, job.Identifier) > 0) { return job.Identifier; }
            }

            foreach (Identifier talent in info.UnlockedTalents.Concat(pendingTalents ?? Enumerable.Empty<Identifier>()))
            {
                if (ApprenticeshipTalentToJob.TryGetValue(talent, out Identifier job)) { return job; }
            }

            return Identifier.Empty;
        }

        /// <summary>
        /// Only the apprenticeship job's options can be chosen, and vanilla Graduation Ceremony (kept in the row for
        /// characters who already had it) can't be picked. Used by the menu, the server check and bots.
        /// </summary>
        private static void IsViableTalentPostfix(Character character, Identifier talentIdentifier, IReadOnlyCollection<Identifier> selectedTalents, ref bool __result)
        {
            if (!__result) { return; }
            bool isVanillaGraduation = talentIdentifier == VanillaGraduationTalent;
            Identifier talentJob = Identifier.Empty;
            if (!isVanillaGraduation && !TryParseGraduationTalent(talentIdentifier, out talentJob, out _)) { return; }
            if (character?.Info == null || character.HasTalent(talentIdentifier)) { return; }

            if (isVanillaGraduation || GetApprenticeJob(character.Info, selectedTalents) != talentJob)
            {
                __result = false;
            }
        }

        /// <summary>
        /// Each graduation option also has vanilla's random-tree ability (see Talents.xml), so graduating still works
        /// without this C#. When it runs, skip that ability on the options; GiveTalentPostfix gives the chosen tree.
        /// </summary>
        private static bool SkipVanillaGraduationPrefix(CharacterAbilityUnlockApprenticeshipTalentTree __instance)
        {
            Identifier talent = __instance.CharacterTalent?.Prefab?.Identifier ?? Identifier.Empty;
            return !TryParseGraduationTalent(talent, out _, out _);
        }

        private static void GiveTalentPostfix(Character __instance, TalentPrefab talentPrefab, bool addingFirstTime, bool __result)
        {
            // Only when the talent is actually unlocked now (not when a saved character is loaded).
            if (!__result || !addingFirstTime || talentPrefab == null) { return; }
            if (!TryParseGraduationTalent(talentPrefab.Identifier, out _, out int treeIndex)) { return; }

            // The server decides in multiplayer and syncs the talents to clients.
            if (GameMain.NetworkMember is { IsClient: true }) { return; }

            try
            {
                Graduate(__instance, treeIndex);
            }
            catch (Exception e)
            {
                DebugConsole.ThrowError(LogPrefix + $"Failed to graduate {__instance?.Name}.", e);
            }
        }

        private static void Graduate(Character character, int treeIndex)
        {
            CharacterInfo info = character?.Info;
            if (info == null) { return; }

            if (info.GetSavedStatValue(StatTypes.None, GraduatedStat) >= 1)
            {
                DebugConsole.NewMessage(LogPrefix + $"{character.Name} has already graduated once, no talents given.");
                return;
            }

            // Always the apprenticeship job (the talent's own job is only used for showing/choosing).
            Identifier apprenticeJob = GetApprenticeJob(info);
            if (apprenticeJob.IsEmpty)
            {
                DebugConsole.ThrowError(LogPrefix + $"Could not find the apprenticeship job of {character.Name}.");
                return;
            }

            if (!TalentTree.JobTalentTrees.TryGet(apprenticeJob, out TalentTree talentTree)) { return; }

            // Specialization trees in the order they are defined (= the order shown in the talent menu).
            List<TalentSubTree> specializations = talentTree.TalentSubTrees
                .Where(t => t.Type == TalentTreeType.Specialization)
                .ToList();
            if (specializations.Count == 0) { return; }

            // A modded job with fewer trees: fall back to a random one, like vanilla.
            TalentSubTree chosenTree = treeIndex < specializations.Count
                ? specializations[treeIndex]
                : specializations.GetRandomUnsynced();

            foreach (Identifier talent in GetTreeTalents(character, chosenTree))
            {
                if (character.HasTalent(talent)) { continue; }
                character.GiveTalent(talent);
                // Same as vanilla: these are removed again by a mind wipe.
                info.ResettableExtraTalents.Add(talent);
            }

            info.ChangeSavedStatValue(StatTypes.None, 1, GraduatedStat, removeOnDeath: false, setValue: true);

            DebugConsole.NewMessage(LogPrefix + $"{character.Name} graduated into {apprenticeJob}: {chosenTree.DisplayName}.");
        }

        /// <summary>
        /// Every talent of the tree, like vanilla: normal options all, and one random
        /// talent from any popup (ShowCaseTalent) group. Locked talents are skipped.
        /// </summary>
        private static IEnumerable<Identifier> GetTreeTalents(Character character, TalentSubTree subTree)
        {
            var talents = new List<Identifier>();
            foreach (TalentOption option in subTree.TalentOptionStages)
            {
                var showCaseChildren = new HashSet<Identifier>(option.ShowCaseTalents.Values.SelectMany(group => group));

                foreach (Identifier talent in option.TalentIdentifiers)
                {
                    if (showCaseChildren.Contains(talent) || character.IsTalentLocked(talent)) { continue; }
                    talents.Add(talent);
                }

                foreach (var group in option.ShowCaseTalents.Values)
                {
                    List<Identifier> available = group.Where(t => !character.IsTalentLocked(t)).ToList();
                    if (available.Count == 0) { continue; }
                    talents.Add(available.GetRandomUnsynced());
                }
            }
            return talents;
        }
    }
}
