using System;

namespace CaseBattleHelper.Core;

public static class LicenseManager
{

    public static bool IsLicenseValid() => true;

    public static string GetHwid() => "0000000000000000000000000000000000000000";

    public static string GetStatusText() => "Лицензия: Навсегда (Локальная)";

    public static (bool ok, string msg) ActivateKey(string key)
    {
        return (true, "Лицензия активирована локально");
    }

    public static void StartHeartbeat(Action onRevoked)
    {

    }

    public static void ClearLocalLicense()
    {
    }
}
