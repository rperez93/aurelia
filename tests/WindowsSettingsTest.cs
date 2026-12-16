using System;
using System.IO;
using System.Linq;
using Microsoft.Win32;
using System.Windows.Forms;

namespace Aurelia {
    static class WindowsSettingsTest {
        static void Check(bool result,[System.Runtime.CompilerServices.CallerLineNumber] int line=0) {
            if(!result) throw new Exception("Windows settings check failed at line "+line);
        }
        sealed class TestTimers : SettingsGroup {
            public string[] Data={"30","30"};
            public bool Fail;
            public TestTimers(string path,string id) : base(Registry.CurrentUser,id,path) {}
            public override string[] Read() {return (string[])Data.Clone();}
            protected override void Write(string[] from,string[] to) {
                Check(HasBackup);
                Data[0]=to[0];
                if(Fail) {Fail=false;throw new IOException("Simulated failure");}
                Data[1]=to[1];
            }
        }
        static void Timers(string path) {
            var a=new TestTimers(path,"A");
            var b=new TestTimers(path,"B");
            var start=a.Read();
            a.Change(start,start);
            Check(!a.HasBackup);
            a.Fail=true;
            try {a.Change(start,new[]{"1200","0"});Check(false);} catch(IOException) {}
            Check(a.Read().SequenceEqual(start) && !a.HasBackup);
            a.Change(start,new[]{"900","30"});
            Check(a.HasBackup && !b.HasBackup);
            try {a.Change(start,new[]{"1","2"});Check(false);} catch(IOException) {}
            a.Data[1]="45"; // Edited outside the app before first changing DC.
            a.Change(a.Read(),new[]{"600","0"});
            b.Change(b.Read(),new[]{"30","60"});
            a.Fail=true;
            try {a.Change(a.Read(),null);Check(false);} catch(IOException) {}
            Check(a.HasBackup && a.Read().SequenceEqual(new[]{"600","0"}));
            a.Change(a.Read(),null);
            Check(!a.HasBackup && b.HasBackup && a.Read().SequenceEqual(new[]{"30","45"}));
            b.Data[0]="600";
            b.Change(b.Read(),null);
            Check(!b.HasBackup && b.Read().SequenceEqual(new[]{"600","30"}));
        }
        static void Savers(string store,string desktop) {
            var root=Registry.CurrentUser;
            using(var key=root.CreateSubKey(desktop)) {
                key.SetValue("ScreenSaverIsSecure","1");
                key.SetValue("ScreenSaveTimeOut","600");
                key.SetValue("SCRNSAVE.EXE","");
                var user=new SaverSettings(false,root,desktop,root,store,false);
                var original=user.Read();
                user.Change(original,new[]{Setup.Target,"300","1"});
                // Reload the group to verify restore survives closing and reopening.
                user=new SaverSettings(false,root,desktop,root,store,false);
                user.Change(user.Read(),new string[]{null,"300","0"});
                user.Change(user.Read(),null);
                Check(!user.HasBackup && user.Read().SequenceEqual(original));
                Check(key.GetValue("ScreenSaveActive")==null && (string)key.GetValue("ScreenSaverIsSecure")=="1");
                try {user.OpenWindowsPicker(delegate {throw new IOException();});Check(false);} catch(IOException) {}
                Check(!user.HasBackup);
                user.Change(original,new[]{"","100",null});
                user.OpenWindowsPicker(delegate {
                    Check(user.HasBackup);
                    key.SetValue("SCRNSAVE.EXE",Setup.Target);
                    key.SetValue("ScreenSaveTimeOut","500");
                });
                user.Change(user.Read(),null);
                Check(user.Read().SequenceEqual(original) && !user.HasBackup);
                key.DeleteValue("ScreenSaveTimeOut");
                key.DeleteValue("SCRNSAVE.EXE");
                var system=new SaverSettings(true,root,desktop,root,store,false);
                foreach(var bad in new[]{Setup.Target,@"C:\Temp\Bubbles.scr",Path.Combine(Environment.SystemDirectory,"Mystify.scr")+" /s"}) {
                    try {system.Change(system.Read(),new[]{bad,"120","1"});Check(false);} catch(InvalidDataException) {}
                    Check(!system.HasBackup);
                }
                string builtin=SaverSettings.WindowsSavers().FirstOrDefault();
                if(builtin!=null) {
                    system.Change(system.Read(),new[]{builtin,"120","1"});
                    Check(system.HasBackup && !user.HasBackup);
                    system.Change(system.Read(),new[]{builtin,"60","1"});
                    system.Change(system.Read(),null);
                    Check(system.Read().All(v=>v==null) && !system.HasBackup);
                }
                using(var backup=root.CreateSubKey(store))
                    backup.SetValue("Logon",new[]{"+"+Setup.Target,"-","-"},RegistryValueKind.MultiString);
                try {system.Change(system.Read(),null);Check(false);} catch(InvalidDataException) {}
                Check(system.Read().All(v=>v==null));
                key.SetValue("ScreenSaveActive",1,RegistryValueKind.DWord);
                try {user.Read();Check(false);} catch(IOException) {}
            }
        }
        public static void Run() {
            string test=@"Software\AureliaTests-"+Guid.NewGuid().ToString("N");
            try {
                Timers(test);
                Savers(test,test+@"\Desktop");
            } finally {Registry.CurrentUser.DeleteSubKeyTree(test,false);}
            Console.WriteLine("Isolated settings, per-plan restore, rollback and logon allowlist passed");
        }
        public static void ReadOnly() {
            var power=new LockDisplay();
            Console.WriteLine(power.PlanName+" lock AC/DC seconds: "+string.Join("/",power.Read()));
            foreach(bool logon in new[]{false,true}) {
                var group=new SaverSettings(logon);
                Console.WriteLine((logon?"Logon":"User")+" timeout: "+(group.Read()[1]??"absent")+" backup: "+group.HasBackup);
            }
            var builtins=SaverSettings.WindowsSavers();
            Console.WriteLine("Available built-in savers: "+builtins.Length);
            foreach(bool logon in new[]{false,true}) using(var dialog=new WindowsDialog(logon)) {
                var fields=dialog.Controls.OfType<NumericUpDown>().ToArray();
                Check(fields.Length==(logon?1:3));
                if(!logon) Check(fields.Take(2).Select(f=>f.Value.ToString()).SequenceEqual(power.Read()));
                var choices=dialog.Controls.OfType<ComboBox>().Single().Items;
                if(logon) Check(choices.Count==builtins.Length+1 && !choices.Cast<object>().Any(c=>c.ToString()=="Aurelia"));
                Check(dialog.Controls.OfType<Button>().Count(c=>c.Text=="Restore")==(logon?1:2));
                Check(dialog.Controls.OfType<Button>().Count(c=>c.Text=="Apply")==(logon?1:2));
                foreach(Control control in dialog.Controls) Check(dialog.ClientRectangle.Contains(control.Bounds));
            }
            Console.WriteLine("Settings controls initialized with Windows values without writing to either profile.");
        }
    }
}
