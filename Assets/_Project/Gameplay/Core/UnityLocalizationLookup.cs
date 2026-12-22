using UnityEngine.Localization;
using UnityEngine.Localization.Settings;
using Cuidacoches.Core.Localization;

namespace Cuidacoches.Gameplay.Core
{
    public sealed class UnityLocalizationLookup : ILocaleTableLookup
    {
        public bool TryGetEntry(string localeCode, string tableName, string entryKey, out string value)
        {
            value = null;
            if (LocalizationSettings.AvailableLocales == null || LocalizationSettings.StringDatabase == null)
            {
                return false;
            }

            Locale locale = LocalizationSettings.AvailableLocales.GetLocale(new LocaleIdentifier(localeCode));
            if (locale == null) return false;

            var table = LocalizationSettings.StringDatabase.GetTable(tableName, locale);
            if (table == null) return false;

            var entry = table.GetEntry(entryKey);
            if (entry == null) return false;

            value = entry.GetLocalizedString();
            return !string.IsNullOrEmpty(value);
        }

        public void SyncUnitySelectedLocale(string localeCode)
        {
            if (LocalizationSettings.AvailableLocales == null) return;
            Locale locale = LocalizationSettings.AvailableLocales.GetLocale(new LocaleIdentifier(localeCode));
            if (locale != null)
            {
                LocalizationSettings.SelectedLocale = locale;
            }
        }
    }
}
