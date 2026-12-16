using System;
using System.Drawing;
using System.IO;
using System.Net.Http;
using System.Reflection;
using System.Runtime.Serialization;
using System.Runtime.Serialization.Json;
using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading.Tasks;
using System.Windows.Forms;

namespace Aurelia {
    // Invoked only by the Check for updates button. No polling, startup task or service.
    [DataContract]
    sealed class Release {
        const string Repo="rperez93/aurelia";
        const string Filename="AureliaSetup.exe";
        const int Limit=8*1024*1024;
        [DataContract] sealed class Asset {
            [DataMember] public string name {get;set;}
            [DataMember] public string digest {get;set;}
            [DataMember] public int size {get;set;}
        }
        [DataMember] string tag_name {get;set;}
        [DataMember] string body {get;set;}
        [DataMember] bool draft {get;set;}
        [DataMember] bool prerelease {get;set;}
        [DataMember] Asset[] assets {get;set;}
        Asset installer;
        public Version Version {get;private set;}
        public string Notes {get;private set;}
        public string Tag {get {return tag_name;}}
        public static Version Current {
            get {return Assembly.GetExecutingAssembly().GetName().Version;}
        }
        static Version ParseTag(string tag) {
            Version result;
            if(tag==null || !Regex.IsMatch(tag,@"^v[0-9]+\.[0-9]+\.[0-9]+\z") ||
                !Version.TryParse(tag.Substring(1)+".0",out result)) return null;
            return result;
        }
        public static Release Parse(byte[] json) {
            Release release;
            using(var ms=new MemoryStream(json)) {
                release=(Release)new DataContractJsonSerializer(typeof(Release)).ReadObject(ms);
            }
            if(release==null || release.draft || release.prerelease ||
                (release.Version=ParseTag(release.tag_name))==null)
                throw new InvalidDataException("GitHub did not return a stable release.");
            release.installer=Array.Find(release.assets??new Asset[0],a=>a!=null && a.name==Filename);
            release.Notes=release.body;
            return release;
        }
        internal static string Changes(string markdown,Version current,Version latest) {
            var text=new StringBuilder();
            bool include=false;
            foreach(var raw in markdown.Split('\n')) {
                var line=raw.TrimEnd();
                if(line.StartsWith("## ")) {
                    var m=Regex.Match(line,@"^## \[?v?(\d+\.\d+\.\d+)(?:\]|\s|$)");
                    var version=m.Success?ParseTag("v"+m.Groups[1].Value):null;
                    include=version!=null && version>current && version<=latest;
                    if(include) line="Version "+m.Groups[1].Value;
                }
                if(include) text.AppendLine(line);
            }
            return text.ToString().Trim().Replace("**","").Replace("`","");
        }
        static async Task<byte[]> Fetch(string url) {
            System.Net.ServicePointManager.SecurityProtocol=System.Net.SecurityProtocolType.Tls12;
            using(var client=new HttpClient(new HttpClientHandler {AllowAutoRedirect=false})) {
                client.Timeout=TimeSpan.FromSeconds(25);
                client.MaxResponseContentBufferSize=Limit;
                client.DefaultRequestHeaders.UserAgent.ParseAdd("Aurelia/"+Current.ToString(3));
                var uri=new Uri(url);
                for(int i=0;i<4;i++) {
                    using(var response=await client.GetAsync(uri).ConfigureAwait(false)) {
                        if((int)response.StatusCode>=300 && (int)response.StatusCode<400 &&
                            response.Headers.Location!=null) {
                            uri=new Uri(uri,response.Headers.Location);
                            if(uri.Scheme!="https" || !uri.IsDefaultPort || uri.UserInfo!="" ||
                                (uri.Host!="github.com" && uri.Host!="release-assets.githubusercontent.com" &&
                                 uri.Host!="objects.githubusercontent.com"))
                                throw new InvalidDataException("Unexpected download location.");
                            continue;
                        }
                        response.EnsureSuccessStatusCode();
                        return await response.Content.ReadAsByteArrayAsync().ConfigureAwait(false);
                    }
                }
                throw new InvalidDataException("Too many redirects from GitHub.");
            }
        }
        public static async Task<Release> Check(Version current) {
            var release=Parse(await Fetch("https://api.github.com/repos/"+Repo+"/releases/latest").ConfigureAwait(false));
            if(release.Version<=current) return release;
            try {
                string url="https://raw.githubusercontent.com/"+Repo+"/"+release.Tag+"/CHANGELOG.md";
                string markdown=Encoding.UTF8.GetString(await Fetch(url).ConfigureAwait(false));
                string changes=Changes(markdown,current,release.Version);
                if(changes.Length!=0) release.Notes=changes;
            } catch(HttpRequestException) {} catch(TaskCanceledException) {} catch(InvalidDataException) {}
            if(string.IsNullOrWhiteSpace(release.Notes)) release.Notes="No release notes were provided.";
            return release;
        }
        public bool Available {
            get {return installer!=null && installer.size>0 && installer.size<=Limit &&
                Regex.IsMatch(installer.digest??"",@"^sha256:[a-fA-F0-9]{64}\z");}
        }
        internal void Verify(byte[] data) {
            if(!Available || data.Length!=installer.size)
                throw new InvalidDataException("Missing digest or unexpected installer size.");
            using(var sha=SHA256.Create()) {
                string digest="sha256:"+BitConverter.ToString(sha.ComputeHash(data)).Replace("-","");
                if(!digest.Equals(installer.digest,StringComparison.OrdinalIgnoreCase))
                    throw new InvalidDataException("Installer checksum mismatch. Download discarded.");
            }
        }
        public async Task<string> Download(string parent) {
            if(!Available) throw new InvalidDataException("No verifiable installer available.");
            var bytes=await Fetch("https://github.com/"+Repo+"/releases/download/"+Tag+"/"+Filename).ConfigureAwait(false);
            Verify(bytes);
            string folder=Path.Combine(parent,Tag);
            Directory.CreateDirectory(folder);
            string target=Path.Combine(folder,Filename);
            string temp=Path.Combine(folder,Guid.NewGuid().ToString("N")+".exe");
            try {
                using(var f=new FileStream(temp,FileMode.CreateNew)) f.Write(bytes,0,bytes.Length);
                var name=AssemblyName.GetAssemblyName(temp);
                if(name.Name!="AureliaSetup" || name.Version!=Version)
                    throw new InvalidDataException("Unexpected setup name or version.");
                if(File.Exists(target)) Verify(File.ReadAllBytes(target));
                else File.Move(temp,target);
                return target;
            } finally {if(File.Exists(temp)) File.Delete(temp);}
        }

        public bool ShowChanges(Form owner) {
            float scale=owner.ClientSize.Width/800f;
            Func<int,int> px=value=>(int)Math.Round(value*scale);
            using(var dialog=new Form {Text="Aurelia updates",StartPosition=FormStartPosition.CenterParent,
                ClientSize=new Size(px(620),px(460)),MinimumSize=new Size(px(440),px(320)),
                BackColor=Color.FromArgb(10,15,28),ForeColor=Color.White,ShowIcon=false,
                Font=new Font("Segoe UI",px(15),GraphicsUnit.Pixel),AutoScaleMode=AutoScaleMode.None}) {
                var title=new Label {Dock=DockStyle.Top,Height=px(52),Padding=new Padding(px(12),0,0,0),
                    Text="Aurelia "+Tag+" available     ·     Current v"+Current.ToString(3),
                    TextAlign=ContentAlignment.MiddleLeft,ForeColor=Color.FromArgb(249,210,154)};
                var notes=new TextBox {Dock=DockStyle.Fill,Multiline=true,ReadOnly=true,ScrollBars=ScrollBars.Vertical,
                    Text=Notes.Replace("\r","").Replace("\n",Environment.NewLine),BorderStyle=BorderStyle.None,
                    ForeColor=Color.White,BackColor=Color.FromArgb(19,26,42)};
                var actions=new FlowLayoutPanel {Dock=DockStyle.Bottom,Height=px(64),Padding=new Padding(px(8)),
                    FlowDirection=FlowDirection.RightToLeft};
                var cancel=new AureliaButton {Text="Later",DialogResult=DialogResult.Cancel,Width=px(95),Height=px(36),FlatStyle=FlatStyle.Flat};
                var download=new AureliaButton(true) {Text=Available?"Download setup":"No verified setup",Enabled=Available,
                    DialogResult=DialogResult.OK,Width=px(178),Height=px(36),FlatStyle=FlatStyle.Flat,
                    BackColor=title.ForeColor,ForeColor=dialog.BackColor};
                actions.Controls.Add(download);
                actions.Controls.Add(cancel);
                dialog.Controls.Add(notes);
                dialog.Controls.Add(title);
                dialog.Controls.Add(actions);
                dialog.CancelButton=cancel;
                dialog.Shown+=delegate { notes.Focus();notes.Select(0,0);notes.ScrollToCaret(); };
                return dialog.ShowDialog(owner)==DialogResult.OK;
            }
        }
    }
}
