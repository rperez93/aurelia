using System;
using System.IO;
using System.Reflection;

namespace Aurelia {
    static class Setup {
        public static readonly string Target=Path.Combine(Look.Folder,"Aurelia.scr");
        public static Version OlderVersion(string target) {
            if(!File.Exists(target)) return null;
            try {
                var name=AssemblyName.GetAssemblyName(target);
                if(name.Name=="AureliaSetup" && name.Version<Release.Current) return name.Version;
            } catch(BadImageFormatException) {} catch(IOException) {} catch(UnauthorizedAccessException) {}
            return null;
        }
    }
}
