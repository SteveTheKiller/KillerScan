namespace KillerScan.Services
{
    /// <summary>
    /// The first Place's name. The catalog stores a name as text in the language of the day, "Unassigned" before 2.1.0 and
    /// "My network" since, so a stored default is recognized in every language and shown in the one in use now. Any other
    /// name is one the person chose, and it stays.
    /// </summary>
    internal static class PlaceNames
    {
        /// <summary>The first Place's default name in the language in use, English on the command line.</summary>
        internal static string First =>
            System.Windows.Application.Current?.TryFindResource("Str_Loc_MyNetwork") as string ?? "My network";

        internal static bool IsDefault(string? name) => Defaults.Contains((name ?? string.Empty).Trim());

        // What Str_Loc_Unassigned said in each language up to 2.0.2. That text is gone from the language files, so
        // this list never changes.
        private static readonly string[] Before210 =
        [
            "Unassigned", "غير معيّن", "নির্ধারিত নয়", "Nepřiřazeno", "Nicht zugeordnet", "Sin asignar", "تخصیص‌نیافته",
            "Non attribué", "לא משויך", "असाइन नहीं किया गया", "Nincs hozzárendelve", "Belum ditetapkan", "Non assegnato",
            "未割り当て", "Тағайындалмаған", "할당되지 않음", "Ikke tilordnet", "Nieprzypisane", "Não atribuído", "Не назначено",
            "Nedodeljeno", "Ej tilldelad", "Atanmamış", "Не призначено", "غیر تفویض شدہ", "Chưa gán", "未分配", "未指派",
        ];

        // Str_Loc_MyNetwork in every language. A language file that changes it keeps the old wording here as well.
        private static readonly string[] Since210 =
        [
            "My network", "شبكتي", "আমার নেটওয়ার্ক", "Moje síť", "Mein Netzwerk", "Mi red", "شبکه من", "Mon réseau", "הרשת שלי",
            "मेरा नेटवर्क", "Saját hálózat", "Jaringan saya", "La mia rete", "マイネットワーク", "Менің желім", "내 네트워크",
            "Mitt nettverk", "Mijn netwerk", "Moja sieć", "Minha rede", "Моя сеть", "Moje omrežje", "Mitt nätverk",
            "เครือข่ายของฉัน", "Ağım", "Моя мережа", "میرا نیٹ ورک", "Mạng của tôi", "我的网络", "我的網路",
        ];

        private static readonly HashSet<string> Defaults = new([.. Before210, .. Since210], StringComparer.OrdinalIgnoreCase);
    }
}
