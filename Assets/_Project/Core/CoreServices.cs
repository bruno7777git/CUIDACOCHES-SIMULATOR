using Cuidacoches.Core.Localization;

namespace Cuidacoches.Core
{
    [Unity.Scripting.LifecycleManagement.NoAutoStaticsCleanup]
    public static class CoreServices
    {
        public static LocaleService LocaleService { get; private set; }

        [UnityEngine.RuntimeInitializeOnLoadMethod(UnityEngine.RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics()
        {
            LocaleService = null;
        }

        public static void SetLocaleService(LocaleService service)
        {
            LocaleService = service;
        }
    }
}
