using System;
using System.Diagnostics;
using System.IO;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Windows.Forms;
using Microsoft.Win32;

namespace Aurelia {
    // Shared by direct setup and WinGet. Only the explicit Enable action changes the saver.
    static class Package {
        const string Key=@"Software\Microsoft\Windows\CurrentVersion\Uninstall\rperez93.Aurelia";
        const string Desktop=@"Control Panel\Desktop";
        public static readonly string Launcher=Path.Combine(Look.Folder,"Aurelia.exe");
        static readonly string Shortcut=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Programs),"Aurelia.lnk");
        public static bool SamePath(string a,string b) {
            return string.Equals((a??"").Trim('"'),b,StringComparison.OrdinalIgnoreCase);
        }
        public static bool Selected {
            get {return SamePath(Registry.GetValue(@"HKEY_CURRENT_USER\"+Desktop,"SCRNSAVE.EXE","") as string,Setup.Target);}
        }

        public static int Run(bool uninstall,bool silent) {
            try {
                bool first;
                using(var guard=new System.Threading.Mutex(false,@"Local\Aurelia.Setup",out first)) {
                    if(!first) throw new IOException("Another setup is running.");
                    if(uninstall) {
                        if(!silent && MessageBox.Show("Remove Aurelia for this account? Your appearance settings will be kept.",
                            "Uninstall Aurelia",MessageBoxButtons.YesNo,MessageBoxIcon.Question,MessageBoxDefaultButton.Button2)!=DialogResult.Yes)
                            return 1602;
                        Remove();
                    } else Install();
                }
                return 0;
            } catch(Exception ex) {
                if(!silent) MessageBox.Show(ex.Message,"Aurelia setup");
                return 1603;
            }
        }

        static void CheckFile(string file) {
            if(!File.Exists(file)) return;
            if((File.GetAttributes(file)&FileAttributes.ReparsePoint)!=0) throw new IOException("Unexpected link at "+file);
            var name=AssemblyName.GetAssemblyName(file);
            if(name.Name!="AureliaSetup" || name.Version>Release.Current)
                throw new IOException("Refusing to replace a different or newer application at "+file);
        }
        static void CheckRegistration() {
            using(var key=Registry.CurrentUser.OpenSubKey(Key)) {
                if(key!=null && !SamePath(key.GetValue("InstallLocation") as string,Look.Folder))
                    throw new IOException("Another installation is registered for this account.");
            }
        }
        static void Link(bool remove) {
            if(remove && !File.Exists(Shortcut)) return;
            dynamic shell=Activator.CreateInstance(Type.GetTypeFromProgID("WScript.Shell"));
            try {
                dynamic link=shell.CreateShortcut(Shortcut);
                try {
                    if(File.Exists(Shortcut) && !SamePath((string)link.TargetPath,Launcher)) {
                        if(remove) return;
                        throw new IOException("A different Aurelia Start menu shortcut already exists.");
                    }
                    if(remove) File.Delete(Shortcut);
                    else {
                        link.TargetPath=Launcher;
                        link.WorkingDirectory=Look.Folder;
                        link.Description="Preview and configure the Aurelia screensaver";
                        link.Save();
                    }
                } finally {Marshal.FinalReleaseComObject(link);}
            } finally {Marshal.FinalReleaseComObject(shell);}
        }
        static void Register() {
            using(var key=Registry.CurrentUser.CreateSubKey(Key)) {
                key.SetValue("InstallLocation",Look.Folder);
                key.SetValue("DisplayName","Aurelia");
                key.SetValue("DisplayVersion",Release.Current.ToString(3));
                key.SetValue("Publisher","Rafael Pérez");
                key.SetValue("DisplayIcon",Launcher+",0");
                key.SetValue("URLInfoAbout","https://github.com/rperez93/aurelia");
                key.SetValue("UninstallString","\""+Launcher+"\" /uninstall");
                key.SetValue("QuietUninstallString","\""+Launcher+"\" /uninstall /silent");
                key.SetValue("NoModify",1);
                key.SetValue("NoRepair",1);
                key.SetValue("EstimatedSize",(int)((new FileInfo(Launcher).Length*2+1023)/1024));
            }
        }
        static void Install() {
            CheckRegistration();
            Directory.CreateDirectory(Look.Folder);
            CheckFile(Setup.Target);
            CheckFile(Launcher);
            string source=Application.ExecutablePath;
            string id=Guid.NewGuid().ToString("N");
            var changed=new System.Collections.Generic.Stack<Action>();
            string oldLauncher=Launcher+"."+id+".bak";
            var older=Setup.OlderVersion(Setup.Target);
            string oldSaver=Path.Combine(Look.Folder,"Aurelia-"+(older??Release.Current).ToString(3)+"-"+id+".scr.bak");
            try {
                foreach(string file in new[]{Setup.Target,Launcher}) {
                    if(File.Exists(file) && SameBytes(source,file)) continue;
                    string backup=file==Launcher ? oldLauncher : oldSaver;
                    string temp=file+"."+id+".tmp";
                    try {
                        File.Copy(source,temp,false);
                        if(File.Exists(file)) {
                            File.Replace(temp,file,backup);
                            changed.Push(delegate {File.Replace(backup,file,null);});
                        } else {
                            File.Move(temp,file);
                            changed.Push(delegate {File.Delete(file);});
                        }
                    } finally {if(File.Exists(temp)) File.Delete(temp);}
                }
                bool newLink=!File.Exists(Shortcut);
                Link(false);
                if(newLink) changed.Push(delegate {Link(true);});
                Register();
            } catch {
                while(changed.Count>0) changed.Pop()();
                throw;
            }
            if(File.Exists(oldLauncher)) File.Delete(oldLauncher);
        }
        static bool SameBytes(string a,string b) {
            if(new FileInfo(a).Length!=new FileInfo(b).Length) return false;
            var x=File.ReadAllBytes(a);var y=File.ReadAllBytes(b);
            for(int i=0;i<x.Length;i++) if(x[i]!=y[i]) return false;
            return true;
        }
        static void Remove() {
            CheckRegistration();
            CheckFile(Launcher);
            CheckFile(Setup.Target);
            // Move the running uninstaller out of the install directory before removing its entry.
            bool self=SamePath(Application.ExecutablePath,Launcher);
            string moved=Path.Combine(Path.GetTempPath(),"Aurelia-"+Guid.NewGuid().ToString("N")+".tmp");
            if(self) File.Move(Launcher,moved);
            try {
                File.Delete(Setup.Target);
                if(!self) File.Delete(Launcher);
            } catch {
                if(self) File.Move(moved,Launcher);
                throw;
            }
            using(var desktop=Registry.CurrentUser.OpenSubKey(Desktop,true)) {
                if(desktop!=null && SamePath(desktop.GetValue("SCRNSAVE.EXE") as string,Setup.Target))
                    desktop.DeleteValue("SCRNSAVE.EXE",false);
            }
            Link(true);
            Registry.CurrentUser.DeleteSubKey(Key,false);
            if(Directory.Exists(Look.Folder) && Directory.GetFileSystemEntries(Look.Folder).Length==0)
                Directory.Delete(Look.Folder);
            if(self) {
                // Only a generated basename goes to the shell. The directory never becomes command text.
                string name=Path.GetFileName(moved);
                var cleanup=new ProcessStartInfo(Path.Combine(Environment.SystemDirectory,"cmd.exe"),
                    "/d /q /c for /L %i in (1,1,128) do if exist "+name+" del /q "+name+" 2>nul") {
                    UseShellExecute=false,CreateNoWindow=true,WorkingDirectory=Path.GetDirectoryName(moved)};
                Process.Start(cleanup).Dispose();
            }
        }
    }
}
