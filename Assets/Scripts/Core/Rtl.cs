using System.Text;

namespace Kfitsa3D
{
    /// TextMeshPro draws right-to-left (isRightToLeftText) but has no bidi: it would reverse digits and Latin words too.
    /// Pre-reversing every left-to-right run fixes that, so "3/5 כוכבים" and "v0.1.0" read correctly.
    public static class Rtl
    {
        static bool Ltr(char c) => (c < 128 && char.IsLetterOrDigit(c)) || c == '✕' || c == '○' || c == '□' || c == '△';
        static bool Joiner(char c) => c == '.' || c == ',' || c == ':' || c == '/' || c == '-' || c == '%' || c == '+' || c == '\'' || c == '_';

        static char Mirror(char c) => c switch { '(' => ')', ')' => '(', '[' => ']', ']' => '[', '<' => '>', '>' => '<', '«' => '»', '»' => '«', _ => c };

        public static string Fix(string s)
        {
            if (string.IsNullOrEmpty(s)) return s;
            var sb = new StringBuilder(s.Length);
            int i = 0;
            while (i < s.Length)
            {
                // keep rich-text tags intact
                if (s[i] == '<')
                {
                    int close = s.IndexOf('>', i);
                    if (close > i && close - i < 40 && IsTag(s, i, close)) { sb.Append(s, i, close - i + 1); i = close + 1; continue; }
                }
                if (Ltr(s[i]))
                {
                    int end = i;
                    for (int j = i; j < s.Length; j++)
                    {
                        if (Ltr(s[j])) end = j;
                        else if (Joiner(s[j]) || (s[j] == ' ' && j + 1 < s.Length && IsLatinLetter(s[j + 1]) && IsLatinLetter(s[i]))) continue;
                        else break;
                    }
                    for (int k = end; k >= i; k--) sb.Append(s[k]);
                    i = end + 1;
                }
                else { sb.Append(Mirror(s[i])); i++; }
            }
            return sb.ToString();
        }

        static bool IsLatinLetter(char c) => c < 128 && char.IsLetter(c);
        static bool IsTag(string s, int a, int b)
        {
            string t = s.Substring(a + 1, b - a - 1).TrimStart('/');
            return t.StartsWith("color") || t.StartsWith("size") || t == "b" || t == "i" || t.StartsWith("sprite") || t.StartsWith("voffset") || t.StartsWith("alpha") || t.StartsWith("u");
        }
    }
}
