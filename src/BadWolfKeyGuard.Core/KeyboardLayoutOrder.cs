namespace BadWolfKeyGuard.Core;

/// <summary>Preferred Windows language and optional keyboard device ID.</summary>
public readonly record struct LayoutPreference(ushort LanguageId, ushort? DeviceId);

/// <summary>Orders loaded HKLs without loading, activating or reordering Windows layouts.</summary>
public static class KeyboardLayoutOrder
{
    public static uint[] Arrange(IEnumerable<uint> loaded, IEnumerable<LayoutPreference> preferences,
        IEnumerable<uint>? previous = null)
    {
        var remaining = loaded.Distinct().ToList();
        var result = new List<uint>(remaining.Count);
        foreach (var preference in preferences)
        {
            var languageMatches = remaining.Where(hkl => (ushort)hkl == preference.LanguageId).ToArray();
            if (preference.DeviceId is ushort device)
            {
                var exact = languageMatches.Where(hkl => (ushort)(hkl >> 16) == device).ToArray();
                if (exact.Length == 1)
                {
                    Add(exact[0]);
                    continue;
                }
            }

            // Do not guess which variant belongs to an ambiguous language.
            if (languageMatches.Length == 1)
                Add(languageMatches[0]);
        }

        // Keep unmatched layouts stable if Windows returns them in a new order.
        if (previous is not null)
            foreach (uint hkl in previous)
                Add(hkl);
        foreach (uint hkl in remaining.ToArray())
            Add(hkl);

        return result.ToArray();

        void Add(uint hkl)
        {
            if (remaining.Remove(hkl))
                result.Add(hkl);
        }
    }
}
