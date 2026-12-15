using System;
using System.IO;
using System.Drawing;
using System.Globalization;
namespace Aurelia {
    static class Look {
        public static readonly Color[] Tints={Color.FromArgb(255,192,117),Color.FromArgb(100,190,255),
            Color.FromArgb(182,135,255), Color.FromArgb(86,239,180), Color.FromArgb(255,138,167)};
        public static readonly string[] Names={"Champagne","Glacier","Iris","Jade","Rose"};
        public static readonly string Folder=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"Aurelia");
        public static readonly string FileName=Path.Combine(Folder,"appearance.txt");
        public static Color Tint=Tints[0];
        // The first digit stores soft focus (bit 0) black (bit 1) and separate views (bit 2).
        public static bool Bokeh, Black, Span=true;
        public static string Value {get {return ((Span?0:4)+(Black?2:0)+(Bokeh?1:0)).ToString(CultureInfo.InvariantCulture)+(Tint.ToArgb()&0xffffff).ToString("X6");}}
        public static void Load(string value) {
            try {
                if(value==null && File.Exists(FileName)) value=File.ReadAllText(FileName).Trim();
                int rgb;
                if(value!=null && value.Length==7 && value[0]>='0' && value[0]<='7' && int.TryParse(value.Substring(1),NumberStyles.HexNumber,
                    CultureInfo.InvariantCulture,out rgb)) {
                    Bokeh=(value[0]&1)!=0;
                    Black=(value[0]&2)!=0;
                    Span=(value[0]&4)==0;
                    Tint=Color.FromArgb(255,(rgb>>16)&255,(rgb>>8)&255,rgb&255);
                }
            } catch(IOException) {} catch(UnauthorizedAccessException) {}
        }
        public static void Save() {
            Directory.CreateDirectory(Folder);
            File.WriteAllText(FileName,Value);
        }
    }
}
