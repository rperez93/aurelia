using System;
using System.ComponentModel;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Threading;
using Microsoft.Win32;

namespace Aurelia {
    // A single registry value records the first original of each edited field.
    // "*" is untouched, "-" was absent, "+" prefixes an existing string (including empty).
    abstract class SettingsGroup {
        const string Store=@"Software\Aurelia\Originals";
        readonly RegistryKey root;
        readonly string store,name;
        protected SettingsGroup(RegistryKey hive,string id,string location=null) {
            root=hive; name=id; store=location??Store;
        }
        public abstract string[] Read();
        protected abstract void Write(string[] from,string[] to);
        protected virtual void Validate(string[] values) {}
        string[] Snapshot() {
            using(var key=root.OpenSubKey(store)) {
                object value=key==null ? null : key.GetValue(name);
                if(value==null) return null;
                var saved=value as string[];
                if(saved==null || saved.Any(v=>v!="*" && v!="-" && !v.StartsWith("+")))
                    throw new InvalidDataException("Invalid backup for "+name+".");
                return saved;
            }
        }
        public bool HasBackup {get {return Snapshot()!=null;}}
        void Save(string[] data) {
            using(var key=root.CreateSubKey(store)) {
                if(data==null) key.DeleteValue(name,false);
                else key.SetValue(name,data,RegistryValueKind.MultiString);
                key.Flush();
            }
        }
        // Windows owns the interactive Enable dialog and may update all three user fields.
        protected void BeforeExternalEdit(Action open) {
            bool first;
            using(var guard=new Mutex(false,@"Local\Aurelia.WindowsSettings",out first)) {
                if(!first) throw new IOException("Another settings change is in progress.");
                var current=Read();
                Validate(current);
                var prior=Snapshot();
                if(prior!=null && prior.Length!=current.Length) throw new InvalidDataException("Unexpected backup size.");
                Save(current.Select((v,i)=>prior!=null && prior[i]!="*" ? prior[i] : Encode(v)).ToArray());
                try {open();}
                catch {Save(prior);throw;}
            }
        }
        static string Encode(string value) {return value==null ? "-" : "+"+value;}
        // Keep the lock and both original snapshots until the complete edit succeeds.
        // Apply power first so a blocked plan cannot silently change the desktop saver.
        public static void ApplyTogether(SettingsGroup power,string[] timers,string[] newTimers,
                                         SettingsGroup saver,string[] desktop,string[] newDesktop) {
            if(newTimers==null || newDesktop==null) throw new ArgumentNullException();
            power.Change(timers,newTimers,delegate {
                saver.ChangeCore(desktop,newDesktop,null);
            });
        }
        public void Change(string[] displayed,string[] desired) {Change(displayed,desired,null);}
        void Change(string[] displayed,string[] desired,Action next) {
            bool first;
            using(var guard=new Mutex(false,@"Local\Aurelia.WindowsSettings",out first)) {
                if(!first) throw new IOException("Another settings change is in progress.");
                ChangeCore(displayed,desired,next);
            }
        }
        protected virtual void CheckChanges(string[] current,string[] desired) {}
        // Pass null as desired to restore. Keep the snapshot until read-back succeeds.
        void ChangeCore(string[] displayed,string[] desired,Action next) {
            var current=Read();
            if(!current.SequenceEqual(displayed))
                throw new IOException("Windows settings changed. Reopen this panel and try again.");
            string[] prior=Snapshot();
            if(prior!=null && prior.Length!=current.Length)
                throw new InvalidDataException("Unexpected backup size.");
            bool restore=desired==null;
            var original=prior==null ? Enumerable.Repeat("*",current.Length).ToArray() : (string[])prior.Clone();
            if(restore) {
                if(prior==null) throw new IOException("No original settings were found.");
                desired=(string[])current.Clone();
                for(int i=0;i<current.Length;i++)
                    if(original[i]!="*") desired[i]=original[i]=="-" ? null : original[i].Substring(1);
            }
            if(!restore && current.SequenceEqual(desired)) {
                if(next!=null) next();
                return;
            }
            Validate(current);
            Validate(desired);
            bool changed=!current.SequenceEqual(desired);
            if(changed) CheckChanges(current,desired);
            if(!restore) {
                for(int i=0;i<current.Length;i++)
                    if(current[i]!=desired[i] && original[i]=="*")
                        original[i]=Encode(current[i]);
                Save(original);
            }
            if(changed) {
                try {
                    Write(current,desired);
                    if(!Read().SequenceEqual(desired)) throw new IOException("Windows did not retain these settings.");
                    if(next!=null) next();
                } catch(Exception error) {
                    try {
                        Write(desired,current);
                        if(!Read().SequenceEqual(current)) throw new IOException("Rollback could not be verified.");
                        if(!restore) Save(prior);
                    } catch(Exception rollback) {
                        throw new IOException(error.Message+"\nRestore is still available. "+rollback.Message,error);
                    }
                    throw;
                }
            }
            if(restore) Save(null);
        }
    }

    // Use Windows power APIs so the active scheme and its registry values stay in sync.
    sealed class LockDisplay : SettingsGroup {
        static Guid video=new Guid("7516b95f-f776-4464-8c53-06167f40cc99");
        static Guid onLock=new Guid("8ec4b3a5-6868-48c2-be75-4f3044be88a7");
        Guid plan;
        [DllImport("powrprof.dll")] static extern int PowerGetActiveScheme(IntPtr root,out IntPtr scheme);
        [DllImport("kernel32.dll")] static extern IntPtr LocalFree(IntPtr p);
        [DllImport("powrprof.dll")] static extern int PowerReadACValueIndex(IntPtr root,ref Guid plan,ref Guid group,ref Guid setting,out uint value);
        [DllImport("powrprof.dll")] static extern int PowerReadDCValueIndex(IntPtr root,ref Guid plan,ref Guid group,ref Guid setting,out uint value);
        [DllImport("powrprof.dll")] static extern int PowerWriteACValueIndex(IntPtr root,ref Guid plan,ref Guid group,ref Guid setting,uint value);
        [DllImport("powrprof.dll")] static extern int PowerWriteDCValueIndex(IntPtr root,ref Guid plan,ref Guid group,ref Guid setting,uint value);
        [DllImport("powrprof.dll")] static extern int PowerSettingAccessCheck(int accessor,ref Guid setting);
        [DllImport("powrprof.dll")] static extern int PowerSetActiveScheme(IntPtr root,ref Guid plan);
        [DllImport("powrprof.dll")] static extern int PowerReadFriendlyName(IntPtr root,ref Guid plan,IntPtr group,IntPtr setting,byte[] buffer,ref uint length);
        static void Check(int error) {
            if(error!=0) throw new Win32Exception(error);
        }
        static Guid Active() {
            IntPtr id;
            Check(PowerGetActiveScheme(IntPtr.Zero,out id));
            try {return (Guid)Marshal.PtrToStructure(id,typeof(Guid));}
            finally {LocalFree(id);}
        }
        public LockDisplay() : this(Active()) {}
        LockDisplay(Guid id) : base(Registry.CurrentUser,"Lock-"+id) {plan=id;}
        public string PlanName {
            get {
                var buf=new byte[1024];
                uint length=(uint)buf.Length;
                if(PowerReadFriendlyName(IntPtr.Zero,ref plan,IntPtr.Zero,IntPtr.Zero,buf,ref length)!=0)
                    return plan.ToString();
                return System.Text.Encoding.Unicode.GetString(buf,0,(int)length).TrimEnd('\0');
            }
        }
        public override string[] Read() {
            if(plan!=Active()) throw new IOException("The active power plan changed. Reopen Windows settings.");
            uint ac,dc;
            Check(PowerReadACValueIndex(IntPtr.Zero,ref plan,ref video,ref onLock,out ac));
            Check(PowerReadDCValueIndex(IntPtr.Zero,ref plan,ref video,ref onLock,out dc));
            return new[]{ac.ToString(),dc.ToString()};
        }
        protected override void Validate(string[] values) {
            foreach(string s in values) uint.Parse(s);
        }
        protected override void CheckChanges(string[] current,string[] desired) {
            for(int i=0;i<2;i++) {
                if(current[i]==desired[i]) continue;
                // ACCESS_AC_POWER_SETTING_INDEX = 0, ACCESS_DC_POWER_SETTING_INDEX = 1.
                int code=PowerSettingAccessCheck(i,ref onLock);
                if(code==1260 || code==5) throw new IOException("Windows restricts changes to the "+
                    (i==0?"plugged-in":"battery")+" timer. Check your power policy.");
                Check(code);
            }
        }
        protected override void Write(string[] from,string[] to) {
            if(from[0]!=to[0]) Check(PowerWriteACValueIndex(IntPtr.Zero,ref plan,ref video,ref onLock,uint.Parse(to[0])));
            if(from[1]!=to[1]) Check(PowerWriteDCValueIndex(IntPtr.Zero,ref plan,ref video,ref onLock,uint.Parse(to[1])));
            // Never switch back to an old plan if Windows changed plans mid-edit.
            if(Active()==plan) Check(PowerSetActiveScheme(IntPtr.Zero,ref plan));
        }
    }

    sealed class SaverSettings : SettingsGroup {
        static readonly string[] Names={"SCRNSAVE.EXE","ScreenSaveTimeOut","ScreenSaveActive"};
        static readonly string[] Builtins={"scrnsave.scr","Bubbles.scr","Mystify.scr","Ribbons.scr","ssText3d.scr","PhotoScreensaver.scr"};
        public static string[] WindowsSavers() {
            return Builtins.Select(f=>Path.Combine(Environment.SystemDirectory,f)).Where(File.Exists).ToArray();
        }
        readonly RegistryKey hive;
        readonly string desktop;
        readonly bool notify;
        readonly bool Logon;
        public void OpenWindowsPicker(Action open) {
            if(Logon) throw new InvalidOperationException();
            BeforeExternalEdit(open);
        }
        public SaverSettings(bool logon) : this(logon,logon ? Registry.Users : Registry.CurrentUser,
            logon ? @".DEFAULT\Control Panel\Desktop" : @"Control Panel\Desktop",
            logon ? Registry.LocalMachine : Registry.CurrentUser,null,!logon) {}
        internal SaverSettings(bool logon,RegistryKey source,string path,RegistryKey backup,string store,bool refresh)
            : base(backup,logon?"Logon":"Desktop",store) {
            Logon=logon; hive=source; desktop=path; notify=refresh;
        }
        public override string[] Read() {
            using(var key=hive.OpenSubKey(desktop)) {
                if(key==null) throw new IOException("Windows desktop settings are unavailable.");
                var values=new string[Names.Length];
                for(int i=0;i<Names.Length;i++) {
                    object value=key.GetValue(Names[i],null,RegistryValueOptions.DoNotExpandEnvironmentNames);
                    if(value!=null && key.GetValueKind(Names[i])!=RegistryValueKind.String)
                        throw new IOException("Unexpected registry type for "+Names[i]+". No changes made.");
                    values[i]=(string)value;
                }
                return values;
            }
        }
        protected override void Validate(string[] values) {
            CheckPolicy();
            // Never put a user file, arbitrary command or untrusted backup on the system profile.
            if(Logon && !string.IsNullOrEmpty(values[0]) &&
                !WindowsSavers().Contains(values[0],StringComparer.OrdinalIgnoreCase))
                throw new InvalidDataException("This logon saver is outside the built-in Windows list. Editing is disabled.");
            uint seconds;
            if(values[1]!=null && !uint.TryParse(values[1],System.Globalization.NumberStyles.None,System.Globalization.CultureInfo.InvariantCulture,out seconds))
                throw new InvalidDataException("Invalid screensaver timeout.");
            if(values[2]!=null && values[2]!="0" && values[2]!="1")
                throw new InvalidDataException("Invalid screensaver state.");
        }
        [DllImport("user32.dll",SetLastError=true)]
        static extern bool SystemParametersInfo(uint action,uint value,IntPtr data,uint flags);
        static void Refresh(uint action,uint value) {
            if(!SystemParametersInfo(action,value,IntPtr.Zero,2)) throw new Win32Exception(Marshal.GetLastWin32Error());
        }
        void CheckPolicy() {
            if(notify) {
                using(var policy=Registry.CurrentUser.OpenSubKey(@"Software\Policies\Microsoft\Windows\Control Panel\Desktop"))
                    if(policy!=null && Names.Any(n=>policy.GetValue(n)!=null))
                        throw new IOException("Your organization manages the screensaver.");
            }
        }
        protected override void Write(string[] from,string[] to) {
            using(var key=hive.OpenSubKey(desktop,true)) {
                if(key==null) throw new IOException("Unable to open Windows desktop settings.");
                for(int i=0;i<Names.Length;i++) {
                    if(from[i]==to[i]) continue;
                    if(to[i]==null) key.DeleteValue(Names[i],false);
                    else key.SetValue(Names[i],to[i],RegistryValueKind.String);
                }
            }
            if(notify) {
                // Update the session without persisting extra values or modifying sign-in requirements.
                if(from[1]!=to[1]) Refresh(0x000F,uint.Parse(to[1]??"0"));
                if(from[0]!=to[0] || from[2]!=to[2]) Refresh(0x0011,to[2]=="1"?1u:0u);
            }
        }
    }
}
