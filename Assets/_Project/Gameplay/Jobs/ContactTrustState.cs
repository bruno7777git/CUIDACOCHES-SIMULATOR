using System.Collections.Generic;
using UnityEngine;

namespace Cuidacoches.Gameplay.Jobs
{
    public sealed class ContactTrustState
    {
        public const string ContactElNegro = "el_negro";
        public const string ContactLaBeba = "la_beba";
        public const string ContactCaboSosa = "cabo_sosa";

        public const int MinTrustValue = 0;
        public const int MaxTrustValue = 100;
        public const int KnownThreshold = 30;
        public const int TrustedThreshold = 60;
        public const int InnerCircleThreshold = 90;

        private readonly Dictionary<string, int> _trustByContact = new Dictionary<string, int>();

        public ContactTrustState()
        {
            _trustByContact[ContactElNegro] = 0;
            _trustByContact[ContactLaBeba] = 0;
            _trustByContact[ContactCaboSosa] = 0;
        }

        public int GetTrust(string contactId)
        {
            if (string.IsNullOrEmpty(contactId)) return 0;
            return _trustByContact.TryGetValue(contactId, out int value) ? value : 0;
        }

        public ContactTrustTier GetTier(string contactId)
        {
            return GetTierForValue(GetTrust(contactId));
        }

        public static ContactTrustTier GetTierForValue(int trustValue)
        {
            int clamped = Mathf.Clamp(trustValue, MinTrustValue, MaxTrustValue);
            if (clamped >= InnerCircleThreshold) return ContactTrustTier.InnerCircle;
            if (clamped >= TrustedThreshold) return ContactTrustTier.Trusted;
            if (clamped >= KnownThreshold) return ContactTrustTier.Known;
            return ContactTrustTier.Unknown;
        }

        public int AddTrust(string contactId, int delta)
        {
            if (string.IsNullOrEmpty(contactId)) return 0;
            int next = Mathf.Clamp(GetTrust(contactId) + delta, MinTrustValue, MaxTrustValue);
            _trustByContact[contactId] = next;
            return next;
        }

        public void SetTrust(string contactId, int value)
        {
            if (string.IsNullOrEmpty(contactId)) return;
            _trustByContact[contactId] = Mathf.Clamp(value, MinTrustValue, MaxTrustValue);
        }

        public string GetDisplayName(string contactId)
        {
            switch (contactId)
            {
                case ContactElNegro: return "El Negro";
                case ContactLaBeba: return "La Beba";
                case ContactCaboSosa: return "El Cabo Sosa";
                default: return contactId ?? string.Empty;
            }
        }

        public bool IsKnownContact(string contactId)
        {
            return contactId == ContactElNegro ||
                   contactId == ContactLaBeba ||
                   contactId == ContactCaboSosa;
        }

        public Dictionary<string, int> ExportSnapshot()
        {
            return new Dictionary<string, int>(_trustByContact);
        }

        public void RestoreSnapshot(IReadOnlyDictionary<string, int> snapshot)
        {
            _trustByContact.Clear();
            _trustByContact[ContactElNegro] = 0;
            _trustByContact[ContactLaBeba] = 0;
            _trustByContact[ContactCaboSosa] = 0;

            if (snapshot == null) return;
            foreach (var kvp in snapshot)
            {
                if (!string.IsNullOrEmpty(kvp.Key))
                {
                    _trustByContact[kvp.Key] = Mathf.Clamp(kvp.Value, MinTrustValue, MaxTrustValue);
                }
            }
        }
    }
}
