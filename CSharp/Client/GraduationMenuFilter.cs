using System.Collections.Generic;
using System.Linq;
using System.Runtime.CompilerServices;
using Barotrauma;
using HarmonyLib;
using Microsoft.Xna.Framework;

namespace GraduationChoice
{
    public sealed partial class GraduationChoicePlugin
    {
        // The width the game gave each graduation popup (for all its options), so it can be resized again on later updates.
        private static readonly ConditionalWeakTable<GUIComponent, StrongBox<int>> builtPopupWidths = new ConditionalWeakTable<GUIComponent, StrongBox<int>>();

        partial void PatchClient(Harmony harmony)
        {
            // Runs when the menu is built and after every click in it, so the popup follows the current selection.
            harmony.Patch(
                AccessTools.Method(typeof(TalentMenu), nameof(TalentMenu.UpdateTalentInfo)),
                postfix: new HarmonyMethod(AccessTools.Method(typeof(GraduationChoicePlugin), nameof(UpdateTalentInfoPostfix))));
        }

        /// <summary>
        /// Runs when the talent menu is built and after every click. In the Graduation Ceremony popup, shows only the
        /// apprenticeship job's options (counting an apprenticeship that is selected but not applied yet), and vanilla
        /// Graduation Ceremony only to characters who have it, then sizes the popup for the options shown like the game does.
        /// </summary>
        private static void UpdateTalentInfoPostfix(TalentMenu __instance)
        {
            Traverse menu = Traverse.Create(__instance);
            CharacterInfo info = menu.Field("characterInfo").GetValue<CharacterInfo>();
            var frames = menu.Field("showCaseTalentFrames").GetValue<HashSet<GUIComponent>>();
            if (info == null || frames == null) { return; }

            // No apprenticeship selected yet: every job's options stay visible (greyed out until one is picked).
            Identifier apprenticeJob = GetApprenticeJob(info, menu.Field("selectedTalents").GetValue<HashSet<Identifier>>());

            foreach (GUIComponent frame in frames)
            {
                if (!(frame.UserData is Identifier id) || id != ShowCaseIdentifier) { continue; }

                // popup frame > center group > row of talent frames
                GUILayoutGroup row = frame.GetChild<GUILayoutGroup>()?.GetChild<GUILayoutGroup>();
                if (row == null) { continue; }

                // Hidden, not removed, so the options can come back when the selection changes.
                int total = 0, shown = 0;
                foreach (GUIComponent option in row.Children)
                {
                    bool show = !(option.GetAllChildren<GUIButton>().FirstOrDefault()?.UserData is Identifier talent
                        && IsHiddenOption(talent, apprenticeJob, info));
                    option.Visible = show;
                    option.IgnoreLayoutGroups = !show;
                    total++;
                    if (show) { shown++; }
                }

                // The game sizes the popup as (option count - 1) thirds of the row; do the same for the options shown.
                if (total < 2 || shown == 0) { continue; }
                int builtWidth = builtPopupWidths.GetValue(frame, f => new StrongBox<int>(f.RectTransform.NonScaledSize.X)).Value;
                Point size = frame.RectTransform.NonScaledSize;
                int width = builtWidth * System.Math.Max(shown - 1, 1) / (total - 1);
                if (width == size.X) { continue; }
                frame.RectTransform.NonScaledSize = new Point(width, size.Y);
                // Keep an open popup centred on its button.
                if (frame.Visible) { frame.RectTransform.ScreenSpaceOffset += new Point((size.X - width) / 2, 0); }
            }
        }

        private static bool IsHiddenOption(Identifier talent, Identifier apprenticeJob, CharacterInfo info)
        {
            if (talent == VanillaGraduationTalent) { return info?.UnlockedTalents.Contains(talent) != true; }
            return !apprenticeJob.IsEmpty && TryParseGraduationTalent(talent, out Identifier talentJob, out _) && talentJob != apprenticeJob;
        }
    }
}
