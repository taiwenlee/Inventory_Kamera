using System;
using System.Collections.Generic;
using System.Linq;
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
