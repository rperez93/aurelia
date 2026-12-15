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

        public static void Upgrade(string source,string target,Version expected) {
            if(expected==null || OlderVersion(target)!=expected)
                throw new IOException("The installed screensaver has changed. Reopen setup.");
            string id=Guid.NewGuid().ToString("N");
            string temp=target+"."+id+".tmp";
            string backup=Path.Combine(Path.GetDirectoryName(target),"Aurelia-"+expected.ToString(3)+"-"+id+".scr.bak");
            try {
                File.Copy(source,temp,false);
                File.Replace(temp,target,backup);
            } finally {if(File.Exists(temp)) File.Delete(temp);}
        }
    }
}
