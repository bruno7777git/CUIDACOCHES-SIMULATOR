using Cuidacoches.Core.Localization;

namespace Cuidacoches.Core
{
    public static class CoreServices
    {
        public static LocaleService LocaleService { get; private set; }

        public static void SetLocaleService(LocaleService service)
        {
            LocaleService = service;
        }
    }
}
