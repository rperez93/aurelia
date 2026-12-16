using System;
using System.IO;
using System.Drawing;
using System.Collections.Generic;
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
        static void Combined(string store) {
            var power=new TestTimers(store,"CombinedPower");
            var saver=new TestTimers(store,"CombinedSaver");
            var target=new[]{"3600","300"};
            var delay=new[]{"20","30"};
            var initial=power.Read();
            saver.Fail=true;
            try {SettingsGroup.ApplyTogether(power,initial,target,saver,initial,delay);Check(false);} catch(IOException) {}
            Check(!power.HasBackup && !saver.HasBackup && power.Read().SequenceEqual(initial) && saver.Read().SequenceEqual(initial));
            SettingsGroup.ApplyTogether(power,initial,target,saver,initial,delay);
            Check(power.HasBackup && saver.HasBackup && power.Read().SequenceEqual(target) && saver.Read().SequenceEqual(delay));
            try {SettingsGroup.ApplyTogether(power,target,initial,saver,initial,delay);Check(false);} catch(IOException) {}
            Check(power.HasBackup && power.Read().SequenceEqual(target));
            power.Change(power.Read(),null);
            saver.Change(saver.Read(),null);
            Check(power.Read().SequenceEqual(initial) && saver.Read().SequenceEqual(initial));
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
        static double Light(Color color) {
            Func<double,double> l=v=>v<=0.04045?v/12.92:Math.Pow((v+0.055)/1.055,2.4);
            return 0.2126*l(color.R/255d)+0.7152*l(color.G/255d)+0.0722*l(color.B/255d);
        }
        static void Contrast() {
            foreach(bool tab in new[]{false,true}) foreach(bool primary in new[]{false,true})
            using(var button=new AureliaButton(primary){TabStyle=tab}) {
                foreach(bool enabled in new[]{false,true}) foreach(bool hot in new[]{false,true})
                foreach(bool down in new[]{false,true}) {
                    button.Enabled=enabled;
                    Color bg,fg,edge;
                    button.Palette(hot,down,out bg,out fg,out edge);
                    double a=Light(bg),b=Light(fg);
                    Check((Math.Max(a,b)+0.05)/(Math.Min(a,b)+0.05)>=4.5);
                }
            }
        }
        static IEnumerable<Control> All(Control parent) {
            foreach(Control child in parent.Controls) {
                yield return child;
                if(child is Panel) foreach(Control item in All(child)) yield return item;
            }
        }
        public static void Run() {
            Contrast();
            Check(WindowsDialog.Duration(3600)=="1 hr" && WindowsDialog.Duration(0)=="Never");
            Check(WindowsDialog.Duration(90)=="1 min 30 sec");
            Check(WindowsDialog.WindowHint(20,300)=="About 4 min 40 sec of animation");
            Check(WindowsDialog.WindowHint(20,20).Contains("coincide"));
            Check(WindowsDialog.WindowHint(600,30).Contains("before"));
            Check(WindowsDialog.WindowHint(20,0)=="No display timeout");
            Check(WindowsDialog.WindowHint(0,180)=="Display off after 3 min");
            using(var timer=new TimerField("Test",308,46,SystemFonts.DefaultFont,SystemFonts.DefaultFont,Color.Black,uint.MaxValue)) {
                foreach(uint seconds in new uint[]{0,1,20,60,90,1800,3600,7200,86400,uint.MaxValue}) {
                    timer.Seconds=seconds;
                    Check(timer.Seconds==seconds);
                }
            }
            Console.WriteLine("Button contrast, timer units and display warnings passed");
            string test=@"Software\AureliaTests-"+Guid.NewGuid().ToString("N");
            try {
                Timers(test);
                Combined(test);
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
                var fields=All(dialog).OfType<TimerField>().ToArray();
                Check(fields.Length==(logon?1:3));
                if(!logon) Check(fields.Skip(1).Select(f=>f.Seconds.ToString()).SequenceEqual(power.Read()));
                var choices=All(dialog).OfType<ComboBox>().Single().Items;
                if(logon) Check(choices.Count==builtins.Length+1 && !choices.Cast<object>().Any(c=>c.ToString()=="Aurelia"));
                Check(All(dialog).OfType<Button>().Count(c=>c.Text.StartsWith("Restore "))==(logon?1:2));
                Check(All(dialog).OfType<Button>().Count(c=>c.Text=="Apply")==1);
                foreach(Control control in All(dialog)) Check(control.Parent.ClientRectangle.Contains(control.Bounds));
            }
            Console.WriteLine("Settings controls initialized with Windows values without writing to either profile.");
        }
    }
}
