using Newtonsoft.Json.Linq;
using System.Collections.Generic;
using System.Linq;

namespace InventoryKamera
{
    internal static class LookupService
    {
        internal static bool IsValidSetName(string setName, Dictionary<string, JObject> artifacts)
        {
            if (artifacts.TryGetValue(setName, out _) || artifacts.TryGetValue(setName.ToLower(), out _)) return true;
            foreach (var artifactSet in artifacts.Values)
                foreach (var field in artifactSet)
                    if (field.ToString() == setName) return true;

            return false;
        }

        internal static bool IsValidMaterial(string name, Dictionary<string, string> materials)
        {
            return materials.ContainsValue(name) || materials.ContainsKey(name.ToLower());
        }

        internal static bool IsValidStat(string stat, Dictionary<string, string> stats)
        {
            return stats.ContainsValue(stat);
        }

        internal static bool IsValidSlot(string gearSlot, ICollection<string> gearSlots)
        {
            return gearSlots.Contains(gearSlot);
        }

        internal static bool IsValidCharacter(string character, Dictionary<string, JObject> characters)
        {
            return character.Contains("Traveler") || character == "Wanderer" || character == "Manequin1" || character == "Manequin2" || characters.ContainsKey(character.ToLower());
        }

        internal static bool IsValidElement(string element, Dictionary<string, string> elements)
        {
            return elements.ContainsValue(element) || elements.ContainsKey(element.ToLower());
        }

        internal static bool IsEnhancementMaterial(string material, ICollection<string> enhancementMaterials, Dictionary<string, string> materials)
        {
            return enhancementMaterials.Contains(material.ToLower()) || materials.ContainsValue(material) || materials.ContainsKey(material.ToLower());
        }

        internal static string FindNameConflict(string traveler, string wanderer, string manequin1, string manequin2, ICollection<string> characterKeys)
        {
            var names = new[]
            {
                (key: "traveler", label: "Traveler", name: traveler),
                (key: "wanderer", label: "Wanderer", name: wanderer),
                (key: "manequin1", label: "female Manekin", name: manequin1),
                (key: "manequin2", label: "male Manekin", name: manequin2),
            }.Select(character =>
            {
                string name = (character.name ?? "").ConvertToGood().ToLower();
                return (character.key, character.label, name: name == "" ? character.key : name);
            }).ToList();

            var shared = names.GroupBy(character => character.name).FirstOrDefault(group => group.Count() > 1);
            if (shared != null)
                return $"Your {string.Join(" and ", shared.Select(character => character.label))} have the same name. " +
                    "Kamera can't tell them apart, so rename one in the game, update it under Options, then scan again.";

            foreach (var character in names)
            {
                if (characterKeys.Contains(character.name) && !names.Any(other => other.key == character.name))
                    return $"Your {character.label} has the same name as another character in the game. " +
                        "Kamera can't tell them apart, so rename yours in the game, update it under Options, then scan again.";
            }
            return null;
        }

        internal static bool IsValidWeapon(string weapon, Dictionary<string, string> weapons)
        {
            return weapons.ContainsValue(weapon) || weapons.ContainsKey(weapon.ToLower());
        }
    }
}
