using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;
using Newtonsoft.Json;

namespace InventoryKamera
{
    internal sealed record NameProfile
    {
        public string Name { get; init; } = "";
        public string Traveler { get; init; } = "";
        public string Wanderer { get; init; } = "Wanderer";
        public string Manequin1 { get; init; } = "Manequin1";
        public string Manequin2 { get; init; } = "Manequin2";
    }

    internal sealed class NameProfiles
    {
        internal const int MaxNameLength = 40;
        private const string FirstName = "Default";

        private readonly List<NameProfile> profiles;

        internal NameProfiles(string json, string currentName, NameProfile namesInUse)
        {
            profiles = Parse(json);
            if (profiles.Count == 0) profiles.Add(new NameProfile { Name = FirstName });

            int current = Math.Max(0, IndexOf(currentName));
            CurrentName = profiles[current].Name;
            profiles[current] = namesInUse with { Name = CurrentName };
        }

        internal string CurrentName { get; private set; }
        internal NameProfile Current => profiles[IndexOf(CurrentName)];
        internal IReadOnlyList<string> Names => profiles.Select(p => p.Name).ToList();
        internal string Json => JsonConvert.SerializeObject(profiles);

        internal static NameProfiles Load()
        {
            var settings = Properties.Settings.Default;
            return new NameProfiles(settings.NameProfiles, settings.CurrentNameProfile, new NameProfile
            {
                Traveler = settings.TravelerName, Wanderer = settings.WandererName,
                Manequin1 = settings.Manequin1Name, Manequin2 = settings.Manequin2Name,
            });
        }

        internal void Save()
        {
            var settings = Properties.Settings.Default;
            NameProfile current = Current;
            settings.TravelerName = current.Traveler;
            settings.WandererName = current.Wanderer;
            settings.Manequin1Name = current.Manequin1;
            settings.Manequin2Name = current.Manequin2;
            settings.CurrentNameProfile = CurrentName;
            settings.NameProfiles = Json;
            settings.Save();
        }

        internal void Select(string name)
        {
            int index = IndexOf(name);
            if (index >= 0) CurrentName = profiles[index].Name;
        }

        /// <summary>
        /// Profiles whose Traveler name matches the name read from the game. An exact match wins;
        /// otherwise the closest names within a small misread are returned.
        /// </summary>
        internal IReadOnlyList<string> FindByTraveler(string scannedName)
        {
            string scanned = Simplify(scannedName);
            if (scanned.Length == 0) return new List<string>();

            var candidates = profiles
                .Select(p => (p.Name, Traveler: Simplify(p.Traveler)))
                .Where(p => p.Traveler.Length > 0)
                .ToList();

            var exact = candidates.Where(p => p.Traveler == scanned).Select(p => p.Name).ToList();
            if (exact.Count > 0) return exact;

            scanned = FoldLookalikes(scanned);
            return candidates
                .Select(p => (p.Name, Traveler: FoldLookalikes(p.Traveler)))
                // Accounts are often told apart only by a number, so a different number is never a misread.
                .Where(p => Digits(p.Traveler) == Digits(scanned))
                .Select(p => (p.Name, Edits: TextNormalizer.LevenshteinDistance(p.Traveler, scanned), Allowed: p.Traveler.Length / 5))
                .Where(p => p.Edits <= p.Allowed)
                .GroupBy(p => p.Edits, p => p.Name)
                .OrderBy(group => group.Key)
                .FirstOrDefault()?.ToList() ?? new List<string>();
        }

        private static string Simplify(string name) => Regex.Replace(name ?? "", @"[\W_]", "").ToLowerInvariant();
        private static string FoldLookalikes(string name) => name.Replace('0', 'o').Replace('1', 'l').Replace('i', 'l');
        private static string Digits(string name) => Regex.Replace(name, @"\D", "");

        internal string FindNameProblem(string name, bool renaming)
        {
            name = (name ?? "").Trim();
            if (name.Length == 0) return "Type a name for the profile.";
            if (name.Length > MaxNameLength) return $"Use {MaxNameLength} characters or fewer.";
            int index = IndexOf(name);
            if (index >= 0 && !(renaming && index == IndexOf(CurrentName))) return "You already have a profile with that name.";
            return null;
        }

        internal void Add(string name)
        {
            if (FindNameProblem(name, renaming: false) != null) return;
            profiles.Add(new NameProfile { Name = name.Trim() });
            CurrentName = name.Trim();
        }

        internal void RenameCurrent(string name)
        {
            if (FindNameProblem(name, renaming: true) != null) return;
            profiles[IndexOf(CurrentName)] = Current with { Name = name.Trim() };
            CurrentName = name.Trim();
        }

        internal void DeleteCurrent()
        {
            if (profiles.Count == 1) return;
            int index = IndexOf(CurrentName);
            profiles.RemoveAt(index);
            CurrentName = profiles[Math.Max(0, index - 1)].Name;
        }

        private int IndexOf(string name) => profiles.FindIndex(p => string.Equals(p.Name, name, StringComparison.OrdinalIgnoreCase));

        private static List<NameProfile> Parse(string json)
        {
            try
            {
                return (JsonConvert.DeserializeObject<List<NameProfile>>(json ?? "") ?? new List<NameProfile>())
                    .Where(p => !string.IsNullOrWhiteSpace(p?.Name))
                    .GroupBy(p => p.Name, StringComparer.OrdinalIgnoreCase)
                    .Select(group => group.First())
                    .ToList();
            }
            catch (JsonException)
            {
                return new List<NameProfile>();
            }
        }
    }
}
