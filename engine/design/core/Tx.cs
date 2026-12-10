namespace CEF;

// Localized text with parameters: Tx.F("Bar {0} has no results.", id). The English text is the key of I18n.T.
internal static class Tx
{
    public static string F(string key, params object[] a)
    {
        string t = I18n.T(key);
        try { return string.Format(System.Globalization.CultureInfo.InvariantCulture, t, a); }
        catch (FormatException) { return t; }
    }
}
