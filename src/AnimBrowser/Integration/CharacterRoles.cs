using System.Collections.Generic;
using Studio;

namespace HS2SandboxPlugin.AnimBrowserNext.Integration
{
    /// <summary>The selected characters by gender, in the order of the character priority list (v1 behaviour, spec §7.2):
    /// with a priority list its order decides; without one the Studio selection order does.</summary>
    internal static class CharacterRoles
    {
        public static List<OCIChar> Of(StudioCharacterPriorityList config, IList<OCIChar> selection, bool? female)
        {
            var result = new List<OCIChar>();
            if (female == null)
            {
                result.AddRange(StudioCharacterPriorityResolver.ResolveForApply(config, selection, StudioCharacterGenderFilter.Any, appendUnlistedSelected: true));
                return result;
            }
            bool wantFemale = female.Value;
            if (config.Priority != null && config.Priority.Count > 0)
                result.AddRange(StudioCharacterPriorityResolver.ResolveForApply(config, selection,
                    wantFemale ? StudioCharacterGenderFilter.Female : StudioCharacterGenderFilter.Male, appendUnlistedSelected: false));
            if (result.Count == 0)
                foreach (var c in selection)
                    if (StudioCharacterSelection.IsFemaleCharacter(c) == wantFemale) result.Add(c);
            return result;
        }
    }
}
