using System;
using System.Collections.Generic;
using UnityEngine;

namespace Gaslighting
{
    /// <summary>
    /// The keys the player is carrying, by id. Static so any door / item can ask about it without wiring.
    /// Cleared when Play mode starts.
    /// </summary>
    public static class KeyInventory
    {
        static readonly Dictionary<string, string> s_Keys = new(); // id -> display name
        static readonly Dictionary<string, string> s_Names = new(); // remembers names of keys seen, even once used

        public static event Action Changed;

        public static IReadOnlyDictionary<string, string> Keys => s_Keys;

        public static bool Has(string id) => !string.IsNullOrEmpty(id) && s_Keys.ContainsKey(id);

        public static void Add(string id, string displayName)
        {
            if (string.IsNullOrEmpty(id)) return;
            string name = string.IsNullOrEmpty(displayName) ? id : displayName;
            s_Keys[id] = name;
            s_Names[id] = name;
            Changed?.Invoke();
        }

        public static void Remove(string id)
        {
            if (id != null && s_Keys.Remove(id)) Changed?.Invoke();
        }

        public static string DisplayName(string id) =>
            id != null && s_Names.TryGetValue(id, out var n) ? n : (string.IsNullOrEmpty(id) ? "key" : id);

        public static void Clear()
        {
            s_Keys.Clear();
            s_Names.Clear();
            Changed?.Invoke();
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetOnPlay()
        {
            s_Keys.Clear();
            s_Names.Clear();
            Changed = null;
        }
    }
}
