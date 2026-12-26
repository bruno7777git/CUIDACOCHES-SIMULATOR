using System;
using System.Collections.Generic;

namespace Cuidacoches.Core.Localization
{
    public interface ILocaleTableLookup
    {
        bool TryGetEntry(string localeCode, string tableName, string entryKey, out string value);
    }

    [Unity.Scripting.LifecycleManagement.NoAutoStaticsCleanup]
    public sealed class LocaleService
    {
        public const string DefaultLocaleCode = "es";

        private static readonly HashSet<string> SupportedLocales = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
        {
            "es",
            "en"
        };

        private readonly ILocaleTableLookup _lookup;

        public string CurrentLocaleCode { get; private set; } = DefaultLocaleCode;
        public event Action<string> OnLocaleChanged;

        public LocaleService(ILocaleTableLookup lookup)
        {
            _lookup = lookup;
        }

        public bool SetLocale(string localeCode)
        {
            if (string.IsNullOrWhiteSpace(localeCode)) return false;
            var normalized = localeCode.Trim().ToLowerInvariant();
            if (!SupportedLocales.Contains(normalized)) return false;
            if (string.Equals(CurrentLocaleCode, normalized, StringComparison.Ordinal)) return true;

            CurrentLocaleCode = normalized;
            OnLocaleChanged?.Invoke(CurrentLocaleCode);
            return true;
        }

        public string GetString(string tableName, string entryKey)
        {
            if (string.IsNullOrEmpty(tableName) || string.IsNullOrEmpty(entryKey))
            {
                return $"[{tableName}:{entryKey}]";
            }

            if (_lookup != null)
            {
                if (_lookup.TryGetEntry(CurrentLocaleCode, tableName, entryKey, out var value) && !string.IsNullOrEmpty(value))
                {
                    return value;
                }

                if (!string.Equals(CurrentLocaleCode, DefaultLocaleCode, StringComparison.Ordinal) &&
                    _lookup.TryGetEntry(DefaultLocaleCode, tableName, entryKey, out var fallback) &&
                    !string.IsNullOrEmpty(fallback))
                {
                    return fallback;
                }
            }

            return $"[{tableName}:{entryKey}]";
        }
    }
}
