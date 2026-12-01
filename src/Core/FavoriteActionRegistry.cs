using System;
using System.Collections.Generic;

namespace AvernesTreiner.Core
{
    public sealed class FavoriteActionDefinition
    {
        public string Id { get; private set; }
        public string Label { get; private set; }
        public string Description { get; private set; }
        public Action Execute { get; private set; }

        public FavoriteActionDefinition(string id, string label, string description, Action execute)
        {
            Id = id;
            Label = label;
            Description = description;
            Execute = execute;
        }
    }

    /// <summary>
    /// Runtime registry for explicitly supported quick actions. Stable IDs are persisted,
    /// never menu indices or localized labels.
    /// </summary>
    public static class FavoriteActionRegistry
    {
        private static readonly Dictionary<string, FavoriteActionDefinition> Actions =
            new Dictionary<string, FavoriteActionDefinition>(StringComparer.OrdinalIgnoreCase);
        private static readonly HashSet<string> Selected =
            new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        public static void ResetActions() { Actions.Clear(); }

        public static void Register(string id, string label, string description, Action execute)
        {
            if (string.IsNullOrEmpty(id) || string.IsNullOrEmpty(label) || execute == null) return;
            if (!Actions.ContainsKey(id))
                Actions.Add(id, new FavoriteActionDefinition(id, label, description ?? string.Empty, execute));
        }

        public static IList<FavoriteActionDefinition> GetActions()
        {
            return new List<FavoriteActionDefinition>(Actions.Values);
        }

        public static bool IsSelected(string id) { return Selected.Contains(id); }

        public static void Load()
        {
            Selected.Clear();
            string stored = ConfigManager.GetString("Favorites", "Items", string.Empty);
            if (string.IsNullOrEmpty(stored)) return;
            string[] ids = stored.Split(new char[] { ';' }, StringSplitOptions.RemoveEmptyEntries);
            for (int i = 0; i < ids.Length; i++)
            {
                string id = ids[i].Trim();
                if (Actions.ContainsKey(id)) Selected.Add(id);
            }
        }

        public static void SetSelected(string id, bool selected)
        {
            if (!Actions.ContainsKey(id)) return;
            if (selected) Selected.Add(id);
            else Selected.Remove(id);
            List<string> ids = new List<string>(Selected);
            ids.Sort(StringComparer.OrdinalIgnoreCase);
            ConfigManager.SetString("Favorites", "Items", string.Join(";", ids.ToArray()));
        }

        public static IList<FavoriteActionDefinition> GetSelectedActions()
        {
            List<FavoriteActionDefinition> result = new List<FavoriteActionDefinition>();
            foreach (FavoriteActionDefinition action in Actions.Values)
                if (Selected.Contains(action.Id)) result.Add(action);
            return result;
        }
    }
}
