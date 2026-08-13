using System;
using System.Drawing;
using System.Drawing.Text;

namespace KeyAutoTyper.Forms
{
    /// <summary>画面全体で使う色とフォント。Windows 標準アプリに近い、白基調のシンプルな配色。</summary>
    internal static class UiTheme
    {
        private static readonly string FontFamilyName = PickFontFamily();

        public static readonly Font BaseFont = new Font(FontFamilyName, 9.5f, FontStyle.Regular, GraphicsUnit.Point);
        public static readonly Font LabelFont = new Font(FontFamilyName, 9.5f, FontStyle.Regular, GraphicsUnit.Point);
        public static readonly Font KeyFont = new Font(FontFamilyName, 13f, FontStyle.Bold, GraphicsUnit.Point);
        public static readonly Font ButtonFont = new Font(FontFamilyName, 12f, FontStyle.Bold, GraphicsUnit.Point);
        public static readonly Font SmallFont = new Font(FontFamilyName, 8.5f, FontStyle.Regular, GraphicsUnit.Point);
        public static readonly Font CounterFont = new Font(FontFamilyName, 20f, FontStyle.Bold, GraphicsUnit.Point);

        public static readonly Color HintColor = Color.FromArgb(110, 110, 110);
        public static readonly Color StartButtonColor = Color.FromArgb(214, 243, 214);
        public static readonly Color StopButtonColor = Color.FromArgb(250, 214, 218);
        public static readonly Color BorderColor = Color.FromArgb(200, 200, 200);

        private static string PickFontFamily()
        {
            string[] candidates = { "Yu Gothic UI", "Meiryo UI", "MS UI Gothic", "Segoe UI" };
            using (var installed = new InstalledFontCollection())
            {
                foreach (var name in candidates)
                {
                    foreach (var family in installed.Families)
                    {
                        if (string.Equals(family.Name, name, StringComparison.OrdinalIgnoreCase))
                        {
                            return name;
                        }
                    }
                }
            }
            return "MS UI Gothic";
        }
    }
}
