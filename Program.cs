using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.IO.Pipes;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using System.Web.Script.Serialization;
using System.Windows.Forms;

namespace DisplaySelector {
 public sealed class WatchRequest {public string Generation;public string RestoreFile;public string[] Screens;}
 public static class Store {
  public static string Root=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"Display Selector");
  public static string GenerationFile=Path.Combine(Root,"generation.txt");
  public static string LastPhysical=Path.Combine(Root,"last-physical.json");
  public static void Initialize(){Directory.CreateDirectory(Root);Directory.CreateDirectory(Path.Combine(Root,"recovery"));}
  public static void Save(string path,object value){string temp=path+".tmp";File.WriteAllText(temp,new JavaScriptSerializer().Serialize(value),new UTF8Encoding(false));if(File.Exists(path))File.Delete(path);File.Move(temp,path);}
  public static T Load<T>(string path){return new JavaScriptSerializer().Deserialize<T>(File.ReadAllText(path));}
  public static void Log(string text){try{string file=Path.Combine(Root,"display-selector.log");if(File.Exists(file)&&new FileInfo(file).Length>262144)File.Move(file,Path.Combine(Root,"display-selector-"+DateTime.Now.ToString("yyyyMMddHHmmss")+".log"));File.AppendAllText(file,DateTime.Now.ToString("s")+" "+text+Environment.NewLine);}catch{}}
  public static string NewGeneration(){string value=Guid.NewGuid().ToString("N");File.WriteAllText(GenerationFile,value);return value;}
  public static bool Current(string generation){try{return File.ReadAllText(GenerationFile)==generation;}catch{return false;}}
  sealed class DisplayLease : IDisposable {
   readonly Mutex mutex=new Mutex(false,"Local\\DisplaySelector-DisplayChange-"+System.Security.Principal.WindowsIdentity.GetCurrent().User.Value);
   public DisplayLease(){bool owns;try{owns=mutex.WaitOne(15000);}catch(AbandonedMutexException){owns=true;}if(!owns){mutex.Dispose();throw new InvalidOperationException("Another display change is still finishing. Try again in a moment.");}}
   public void Dispose(){mutex.ReleaseMutex();mutex.Dispose();}
  }
  public static IDisposable LockDisplays(){return new DisplayLease();}
  public static string Quote(string value){return "\""+value.Replace("\"","\\\"")+"\"";}
  public static Process Child(string args){return Process.Start(new ProcessStartInfo(Application.ExecutablePath,args){UseShellExecute=false,CreateNoWindow=true,WindowStyle=ProcessWindowStyle.Hidden});}
  public static void SafeRestore(string file){try{Native.Restore(Load<DisplayState>(file));Log("Restored previous layout.");}catch(Exception ex){Log("Snapshot restore failed: "+ex.Message);Native.EmergencyRestore();Log("Recovered available physical monitors.");}}
 }
 static class Program {
  static readonly string PipeName="DisplaySelector-"+System.Security.Principal.WindowsIdentity.GetCurrent().User.Value;
  [DllImport("user32.dll")]static extern bool SetProcessDPIAware();
  [STAThread] static int Main(string[] args){
   Store.Initialize();
   try{
    if(args.Length>0&&args[0]=="--undo-watchdog"){Watchdog(args[1],args[2],int.Parse(args[3]));return 0;}
    if(args.Length>0&&args[0]=="--watch-moonlight"){WatchMoonlight(Store.Load<WatchRequest>(args[1]));return 0;}
    if(args.Length>0&&args[0]=="--inspect"){File.WriteAllText(args[1],new JavaScriptSerializer().Serialize(Native.Screens()));return 0;}
    if(args.Length>0&&args[0]=="--self-test"){SelfTest(args[1]);return 0;}
    if(args.Length>0&&args[0]=="--logic-test"){LogicTest(args[1]);return 0;}
    if(args.Length>0&&args[0]=="--test-rollback"){TestRollback(args[1]);return 0;}
    SetProcessDPIAware();Application.EnableVisualStyles();Application.SetCompatibleTextRenderingDefault(false);
    bool created;using(var mutex=new Mutex(true,"Local\\"+PipeName,out created)){
     string command=args.Length>0?args[0]:"show";
     if(!created){using(var client=new NamedPipeClientStream(".",PipeName,PipeDirection.Out)){client.Connect(3000);using(var writer=new StreamWriter(client)){writer.WriteLine(command);}}return 0;}
     var window=new SelectorForm();
     var server=new Thread(delegate(){while(!window.IsDisposed){try{using(var pipe=new NamedPipeServerStream(PipeName,PipeDirection.In)){pipe.WaitForConnection();using(var reader=new StreamReader(pipe)){string cmd=reader.ReadLine();if(window.IsHandleCreated)window.BeginInvoke((Action)delegate{window.Command(cmd);});}}}catch(Exception ex){Store.Log("App command: "+ex.Message);Thread.Sleep(500);}}});server.IsBackground=true;server.Start();
     window.Shown+=delegate{if(command!="show")window.Command(command);};Application.Run(window);mutex.ReleaseMutex();
    }
    return 0;
   }catch(Exception ex){Store.Log(ex.ToString());if(args.Length>1)try{File.WriteAllText(args[1]+".error",ex.ToString());}catch{}return 1;}
  }
  static void Watchdog(string file,string generation,int seconds){
   DateTime end=DateTime.UtcNow.AddSeconds(seconds);
   while(DateTime.UtcNow<end){if(File.Exists(file+".keep")||!Store.Current(generation))return;Thread.Sleep(200);}
   using(Store.LockDisplays())if(Store.Current(generation)&&!File.Exists(file+".keep")){Store.SafeRestore(file);File.WriteAllText(file+".reverted","yes");Store.Log("Timed undo restored the previous screens.");}
  }
  static int SessionCount(string log){
   int count=0;foreach(string line in log.Split('\n')){
    var m=Regex.Match(line,@"New streaming session started \[active sessions:\s*(\d+)\]");
    if(m.Success)count=int.Parse(m.Groups[1].Value);
    else if(line.Contains("CLIENT CONNECTED"))count=Math.Max(1,count);
    else if(line.Contains("CLIENT DISCONNECTED"))count=Math.Max(0,count-1);
   }return count;
  }
  static string ReadHostLog(string path){using(var file=new FileStream(path,FileMode.Open,FileAccess.Read,FileShare.ReadWrite|FileShare.Delete)){using(var reader=new StreamReader(file)){return reader.ReadToEnd();}}}
  static void WatchMoonlight(WatchRequest request){
   string programFiles=Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles);
   string log=Environment.GetEnvironmentVariable("DISPLAY_SELECTOR_SUNSHINE_LOG");
   if(string.IsNullOrWhiteSpace(log))log=new[]{Path.Combine(programFiles,"Foundation Sunshine","config","sunshine.log"),Path.Combine(programFiles,"Sunshine","config","sunshine.log")}.FirstOrDefault(File.Exists);
   if(string.IsNullOrEmpty(log)){Store.Log("No Sunshine log found; automatic return is unavailable. Use the PC preset to return manually.");return;}
   bool seen=false;DateTime? disconnected=null;
   while(Store.Current(request.Generation)){
    try{
     int count=File.Exists(log)?SessionCount(ReadHostLog(log)):0;
     if(count>0){seen=true;disconnected=null;}
     else if(seen){if(!disconnected.HasValue)disconnected=DateTime.UtcNow;if((DateTime.UtcNow-disconnected.Value).TotalSeconds>=4){
      using(Store.LockDisplays()){
       if(!Store.Current(request.Generation))return;
       var active=Native.Screens().Where(s=>s.Active).ToArray();
       if(active.Length==1&&active[0].IsVirtual&&(request.Screens==null||request.Screens.SequenceEqual(active.Select(s=>s.Id)))){Store.SafeRestore(request.RestoreFile);Store.Log("Moonlight disconnected; returned to previous physical screens.");}
      }
      return;
     }}
    }catch(Exception ex){Store.Log("Moonlight watcher: "+ex.Message);}
    Thread.Sleep(1000);
   }
  }
  static void SelfTest(string result){
   var messages=new List<string>();var before=Native.Signature();var screens=Native.Screens().Where(s=>s.Available).ToArray();
   foreach(var screen in screens){Native.Validate(Native.Build(new[]{Native.DefaultChoice(screen)},screen.Id));messages.Add("Validated only: "+screen.Name);}
   int count=screens.Length;
   if(count<=6)for(int mask=1;mask<(1<<count);mask++){var chosen=screens.Where((s,i)=>(mask&(1<<i))!=0).ToArray();Native.Validate(Native.Build(chosen.Select(Native.DefaultChoice).ToArray(),chosen[0].Id));messages.Add("Validated selection "+mask);}
   string json=new JavaScriptSerializer().Serialize(Native.Capture(2));var roundtrip=new JavaScriptSerializer().Deserialize<DisplayState>(json);if(roundtrip.Paths.Length==0||roundtrip.Modes.Length!=roundtrip.ModeCount*64)throw new Exception("Snapshot round-trip failed");
   if(SessionCount("CLIENT CONNECTED\nCLIENT DISCONNECTED")!=0||SessionCount("New streaming session started [active sessions: 2]\nCLIENT DISCONNECTED")!=1)throw new Exception("Session parser failed");
   if(Native.Signature()!=before)throw new Exception("Validation changed the active screens");messages.Add("Snapshot round-trip and session parser passed. Current layout unchanged.");File.WriteAllLines(result,messages);
  }
  static void TestRollback(string result){
   string before=Native.Signature();var tv=Native.Screens().First(s=>s.Available&&Native.Kind(s.Id)==Native.TvId);
   string file=Path.Combine(Store.Root,"recovery","test-"+Guid.NewGuid().ToString("N")+".json");Store.Save(file,Native.Capture(2));string generation=Store.NewGeneration();
   Store.Child("--undo-watchdog "+Store.Quote(file)+" "+generation+" 8");
   try{Native.Apply(Native.Build(new[]{Native.DefaultChoice(tv)},tv.Id));if(Native.Screens().Count(s=>s.Active)!=1)throw new Exception("TV-only selection failed");Thread.Sleep(11000);if(Native.Signature()!=before)throw new Exception("Rollback did not exactly restore the screens");File.WriteAllText(result,"PASS: TV-only 1440p120 applied; independent watchdog restored all previous screens and modes.");}
   finally{if(Native.Signature()!=before)Store.SafeRestore(file);}
  }
  static void LogicTest(string result){
   if(Marshal.SizeOf(typeof(Native.Path))!=72||Marshal.SizeOf(typeof(Native.GdiMode))!=220||Marshal.SizeOf(typeof(Native.PreferredMode))!=80)throw new Exception("Native display ABI size mismatch.");
   var monitor=new ScreenInfo{Id="test-monitor",Name="Example monitor",Available=true,Active=true,Primary=true,Width=1920,Height=1080,Hz=60};
   var tv=new ScreenInfo{Id="test-tv",Name="Example TV",Available=true,Active=true,IsTelevision=true,Width=2560,Height=1440,Hz=120};
   var virtualScreen=new ScreenInfo{Id="test-virtual",Name="Example virtual display",Available=true,Active=true,IsVirtual=true,Width=2388,Height=1668,Hz=120};
   var all=new[]{monitor,tv,virtualScreen};
   foreach(string key in new[]{"pc","tv","ipad"}){var preset=Presets.CreateDefault(key,all);string expected=key=="pc"?monitor.Id:key=="tv"?tv.Id:virtualScreen.Id;if(preset.Screens.Length!=1||preset.Screens[0].Id!=expected||preset.MainScreen!=expected)throw new Exception("Generic preset mapping failed: "+key);var copy=new JavaScriptSerializer().Deserialize<SavedPreset>(new JavaScriptSerializer().Serialize(preset));Presets.ValidateSaved(copy,all);}
   bool rejected=false;try{Presets.ValidateSaved(new SavedPreset{Screens=new[]{new ScreenChoice{Id="missing"}},MainScreen="missing"},all);}catch(InvalidOperationException){rejected=true;}if(!rejected)throw new Exception("Disconnected preset was accepted.");
   rejected=false;try{Presets.ValidateSaved(new SavedPreset{Screens=new[]{new ScreenChoice{Id=monitor.Id}},MainScreen="missing"},all);}catch(InvalidOperationException){rejected=true;}if(!rejected)throw new Exception("Missing primary was accepted.");
   if(SessionCount("New streaming session started [active sessions: 2]\nCLIENT CONNECTED\nCLIENT DISCONNECTED")!=1||SessionCount("CLIENT CONNECTED\nCLIENT DISCONNECTED")!=0)throw new Exception("Session lifecycle parsing failed.");
   File.WriteAllText(result,"PASS: generic PC/TV/virtual preset mapping, saved preset serialization, missing-screen checks, session lifecycle and native ABI sizes.");
  }
 }
 public sealed class SelectorForm : Form {
  readonly FlowLayoutPanel rows=new FlowLayoutPanel();
  readonly ComboBox primary=new ComboBox();
  readonly Label status=new Label(), note=new Label();
  readonly Button apply=new Button(),keep=new Button(),undo=new Button();
  readonly CheckBox returnAfter=new CheckBox();
  readonly List<ScreenRow> items=new List<ScreenRow>();
  readonly System.Windows.Forms.Timer timer=new System.Windows.Forms.Timer();
  readonly NotifyIcon tray=new NotifyIcon();
  string pendingFile,pendingGeneration;DateTime pendingUntil;bool pendingReturn;bool refreshing,exit;
  string lastSignature;
  [DllImport("user32.dll")]static extern bool RegisterHotKey(IntPtr handle,int id,uint modifiers,uint key);
  [DllImport("user32.dll")]static extern bool UnregisterHotKey(IntPtr handle,int id);
  public SelectorForm(){
   Text="Display Selector";ClientSize=new Size(840,780);MinimumSize=new Size(820,800);StartPosition=FormStartPosition.CenterScreen;Font=new Font("Segoe UI",10);BackColor=Color.FromArgb(244,246,250);Icon=SystemIcons.Application;
   var layout=new TableLayoutPanel{Dock=DockStyle.Fill,ColumnCount=1,RowCount=9,Padding=new Padding(24)};
   layout.RowStyles.Add(new RowStyle(SizeType.Absolute,48));layout.RowStyles.Add(new RowStyle(SizeType.Absolute,40));layout.RowStyles.Add(new RowStyle(SizeType.Absolute,48));layout.RowStyles.Add(new RowStyle(SizeType.Percent,100));layout.RowStyles.Add(new RowStyle(SizeType.Absolute,44));layout.RowStyles.Add(new RowStyle(SizeType.Absolute,36));layout.RowStyles.Add(new RowStyle(SizeType.Absolute,48));layout.RowStyles.Add(new RowStyle(SizeType.Absolute,60));layout.RowStyles.Add(new RowStyle(SizeType.Absolute,24));Controls.Add(layout);
   layout.Controls.Add(new Label{Text="Choose your screens",Font=new Font("Segoe UI Semibold",20),AutoSize=true},0,0);
   layout.Controls.Add(new Label{Text="Only checked screens will be on. Multiple checked screens are extended.",Dock=DockStyle.Fill},0,1);
   var presets=new FlowLayoutPanel{Dock=DockStyle.Fill};presets.Controls.Add(Btn("PC monitors",delegate{Preset("pc");}));presets.Controls.Add(Btn("TV only",delegate{Preset("tv");}));presets.Controls.Add(Btn("iPad only",delegate{Preset("ipad");}));presets.Controls.Add(Btn("Save preset…",delegate{SavePreset();}));presets.Controls.Add(Btn("Refresh",delegate{RefreshScreens();}));layout.Controls.Add(presets,0,2);
   rows.Dock=DockStyle.Fill;rows.FlowDirection=FlowDirection.TopDown;rows.WrapContents=false;rows.AutoScroll=true;layout.Controls.Add(rows,0,3);
   var main=new FlowLayoutPanel{Dock=DockStyle.Fill};main.Controls.Add(new Label{Text="Main screen",AutoSize=true,Margin=new Padding(3,8,12,3)});primary.DropDownStyle=ComboBoxStyle.DropDownList;primary.Width=470;main.Controls.Add(primary);layout.Controls.Add(main,0,4);
   returnAfter.Text="Return to previous screens when Moonlight disconnects (iPad only)";returnAfter.AutoSize=true;returnAfter.Checked=true;layout.Controls.Add(returnAfter,0,5);
   var actions=new FlowLayoutPanel{Dock=DockStyle.Fill};apply.Text="Apply selected screens";apply.AutoSize=true;apply.Height=36;apply.Click+=delegate{ApplySelected();};actions.Controls.Add(apply);keep.Text="Keep these screens";keep.AutoSize=true;keep.Visible=false;keep.Click+=delegate{Keep();};actions.Controls.Add(keep);undo.Text="Undo";undo.AutoSize=true;undo.Visible=false;undo.Click+=delegate{Undo();};actions.Controls.Add(undo);layout.Controls.Add(actions,0,6);
   status.Dock=DockStyle.Fill;status.ForeColor=Color.FromArgb(30,60,95);layout.Controls.Add(status,0,7);
   note.Text="Ctrl+Alt+1: PC   |   Ctrl+Alt+2: TV   |   Ctrl+Alt+3: iPad   |   Closing hides to the tray";note.Dock=DockStyle.Fill;note.Font=new Font("Segoe UI",9);layout.Controls.Add(note,0,8);
   var menu=new ContextMenuStrip();menu.Items.Add("Open selector",null,delegate{ShowSelector();});menu.Items.Add("PC monitors",null,delegate{Command("--pc");});menu.Items.Add("TV only",null,delegate{Command("--tv");});menu.Items.Add("iPad only",null,delegate{Command("--ipad");});menu.Items.Add(new ToolStripSeparator());menu.Items.Add("Exit",null,delegate{exit=true;Close();});tray.Icon=Icon;tray.Text="Display Selector";tray.ContextMenuStrip=menu;tray.Visible=true;tray.DoubleClick+=delegate{ShowSelector();};
   timer.Interval=500;timer.Tick+=delegate{Tick();};timer.Start();
   FormClosing+=delegate(object sender,FormClosingEventArgs e){if(e.CloseReason==CloseReason.UserClosing&&!exit){e.Cancel=true;Hide();tray.ShowBalloonTip(1500,"Display Selector","Still available in the tray. Ctrl+Alt+1 restores PC monitors.",ToolTipIcon.Info);}else if(pendingFile!=null){try{Undo();}catch{}}};
   FormClosed+=delegate{tray.Dispose();timer.Dispose();for(int i=1;i<=3;i++)UnregisterHotKey(Handle,i);};
   Shown+=delegate{bool hotkeys=true;for(int i=1;i<=3;i++)hotkeys=RegisterHotKey(Handle,i,0x4003,(uint)(Keys.D0+i))&&hotkeys;if(!hotkeys)note.Text="Some hotkeys are already used. Use this window, the tray, or the desktop PC shortcut.";};
   RefreshScreens();
  }
  static Button Btn(string text,Action action){var b=new Button{Text=text,AutoSize=true,Height=34,Margin=new Padding(0,0,10,0)};b.Click+=delegate{action();};return b;}
  void ShowSelector(){Show();WindowState=FormWindowState.Normal;var area=Screen.PrimaryScreen.WorkingArea;if(!area.IntersectsWith(Bounds))Location=new Point(area.Left+40,area.Top+40);Activate();}
  protected override void WndProc(ref Message message){if(message.Msg==0x312){int id=message.WParam.ToInt32();Command(id==1?"--pc":id==2?"--tv":"--ipad");}base.WndProc(ref message);}
  public void Command(string command){ShowSelector();if(command=="--pc"||command=="--tv"||command=="--ipad"){if(pendingFile!=null)Undo();if(Preset(command.Substring(2)))ApplySelected();}}
  void RefreshScreens(){
   if(pendingFile!=null)return;refreshing=true;
   try{
    rows.Controls.Clear();items.Clear();var screens=Native.Screens();
    foreach(var screen in screens){var row=new ScreenRow(screen);items.Add(row);rows.Controls.Add(row.Panel);row.Check.CheckedChanged+=delegate{if(!refreshing)UpdatePrimary();};}
    UpdatePrimary();var main=screens.FirstOrDefault(s=>s.Primary&&s.Active);if(main!=null)primary.SelectedItem=items.Where(i=>i.Info.Id==main.Id).Select(i=>i.Info).FirstOrDefault();
    lastSignature=Native.Signature();status.Text="Select a preset or check the screens you want, then Apply.";
   }catch(Exception ex){status.Text=ex.Message;}finally{refreshing=false;}
  }
  void UpdatePrimary(){string old=(primary.SelectedItem as ScreenInfo)==null?null:((ScreenInfo)primary.SelectedItem).Id;primary.Items.Clear();foreach(var row in items.Where(r=>r.Check.Checked))primary.Items.Add(row.Info);var selected=primary.Items.Cast<ScreenInfo>().FirstOrDefault(s=>s.Id==old);if(selected!=null)primary.SelectedItem=selected;else if(primary.Items.Count>0)primary.SelectedIndex=0;}
  bool Preset(string name){
   if(pendingFile!=null){status.Text="Keep or undo the pending change first.";return false;}
   try{
    RefreshScreens();var saved=Presets.Resolve(name,items.Select(r=>r.Info).ToArray());Presets.ValidateSaved(saved,items.Select(r=>r.Info).ToArray());refreshing=true;
    foreach(var row in items){var choice=saved.Screens.FirstOrDefault(s=>s.Id==row.Info.Id);row.Check.Checked=choice!=null;if(choice!=null)row.SetChoice(choice);}
    refreshing=false;UpdatePrimary();primary.SelectedItem=items.First(r=>r.Info.Id==saved.MainScreen).Info;returnAfter.Checked=saved.ReturnAfterMoonlight;status.Text="Preset selected. Click Apply selected screens.";return true;
   }catch(Exception ex){refreshing=false;status.Text=ex.Message;return false;}
  }
  void SavePreset(){
   if(pendingFile!=null){status.Text="Keep or undo the pending change first.";return;}
   try{
    var main=primary.SelectedItem as ScreenInfo;var selected=items.Where(r=>r.Check.Checked).Select(r=>r.Choice()).ToArray();if(main==null||selected.Length==0)throw new InvalidOperationException("Check the screens you want to save first.");Native.Validate(Native.Build(selected,main.Id));
    using(var dialog=new Form{Text="Save display preset",ClientSize=new Size(390,155),StartPosition=FormStartPosition.CenterParent,FormBorderStyle=FormBorderStyle.FixedDialog,MinimizeBox=false,MaximizeBox=false,Font=Font}){
     dialog.Controls.Add(new Label{Text="Save the current checkbox and mode selection as:",AutoSize=true,Location=new Point(16,15)});
     var names=new ComboBox{DropDownStyle=ComboBoxStyle.DropDownList,Location=new Point(16,46),Width=355};names.Items.AddRange(new object[]{"PC monitors","TV only","iPad only"});names.SelectedIndex=0;dialog.Controls.Add(names);
     var save=new Button{Text="Save",DialogResult=DialogResult.OK,Location=new Point(210,100),Width=75};dialog.Controls.Add(save);var cancel=new Button{Text="Cancel",DialogResult=DialogResult.Cancel,Location=new Point(296,100),Width=75};dialog.Controls.Add(cancel);dialog.AcceptButton=save;dialog.CancelButton=cancel;
     if(dialog.ShowDialog(this)==DialogResult.OK){string key=new[]{"pc","tv","ipad"}[names.SelectedIndex];Presets.Save(key,new SavedPreset{Screens=selected,MainScreen=main.Id,ReturnAfterMoonlight=returnAfter.Checked});status.Text="Preset saved for your screens. No display change was made.";}
    }
   }catch(Exception ex){status.Text=ex.Message;}
  }
  void ApplySelected(){
   if(pendingFile!=null)return;
   string file=null;
   try{using(Store.LockDisplays()){
    var chosen=items.Where(r=>r.Check.Checked).Select(r=>r.Choice()).ToArray();var main=primary.SelectedItem as ScreenInfo;if(main==null)throw new InvalidOperationException("Check at least one connected screen.");
    var plan=Native.Build(chosen,main.Id);Native.Validate(plan);
    var previous=Native.Capture(2);if(Native.HasPhysical(previous))Store.Save(Store.LastPhysical,previous);
    file=Path.Combine(Store.Root,"recovery",DateTime.Now.ToString("yyyyMMdd-HHmmss")+"-"+Guid.NewGuid().ToString("N")+".json");Store.Save(file,previous);
    string generation=Store.NewGeneration();bool ipad=chosen.Length==1&&items.First(r=>r.Info.Id==chosen[0].Id).Info.IsVirtual;int seconds=ipad?90:25;
    // The undo process starts before the display switch and survives a UI crash.
    Store.Child("--undo-watchdog "+Store.Quote(file)+" "+generation+" "+seconds);
    pendingFile=file;pendingGeneration=generation;pendingUntil=DateTime.UtcNow.AddSeconds(seconds);pendingReturn=ipad&&returnAfter.Checked;
    apply.Enabled=false;rows.Enabled=false;primary.Enabled=false;keep.Visible=true;undo.Visible=true;
    Native.Apply(plan);var actual=Native.Screens();foreach(var row in items)row.UpdateIndicator(actual.FirstOrDefault(s=>s.Id==row.Info.Id));ShowSelector();Store.Log("Applied checked screens: "+string.Join(", ",chosen.Select(c=>Native.Kind(c.Id))));Tick();}
   }catch(Exception ex){if(file!=null){try{Store.SafeRestore(file);File.WriteAllText(file+".keep","restored");}catch(Exception restore){Store.Log(restore.ToString());}}ClearPending();RefreshScreens();status.Text="Change was not kept: "+ex.Message;Store.Log(ex.ToString());}
  }
  void Keep(){
   using(Store.LockDisplays()){
   if(pendingFile==null)return;
   if(DateTime.UtcNow>=pendingUntil||File.Exists(pendingFile+".reverted")){Undo();return;}
   File.WriteAllText(pendingFile+".keep","kept");
   if(pendingReturn&&File.Exists(Store.LastPhysical)){var request=new WatchRequest{Generation=pendingGeneration,RestoreFile=Store.LastPhysical,Screens=Native.Screens().Where(s=>s.Active).Select(s=>s.Id).ToArray()};string requestFile=pendingFile+".watch.json";Store.Save(requestFile,request);Store.Child("--watch-moonlight "+Store.Quote(requestFile));}
   bool restore=pendingReturn;ClearPending();RefreshScreens();status.Text=restore?"Saved. Connect Moonlight to this PC. Your previous screens return when the stream ends.":"Saved. Only the checked screens are active.";Store.Log("User kept the selected screens.");
   }
  }
  void Undo(){if(pendingFile==null)return;using(Store.LockDisplays()){string file=pendingFile;Store.SafeRestore(file);File.WriteAllText(file+".keep","undone");Store.NewGeneration();ClearPending();RefreshScreens();status.Text="Previous screens restored.";ShowSelector();}}
  void ClearPending(){pendingFile=null;pendingGeneration=null;pendingReturn=false;apply.Enabled=true;rows.Enabled=true;primary.Enabled=true;keep.Visible=false;undo.Visible=false;}
  void Tick(){
   try{
    if(pendingFile!=null){int seconds=(int)Math.Ceiling((pendingUntil-DateTime.UtcNow).TotalSeconds);if(File.Exists(pendingFile+".reverted")){ClearPending();RefreshScreens();ShowSelector();status.Text="The change timed out. Previous screens restored.";return;}if(seconds<=0){Undo();return;}status.Text="Keep these screens? Undo in "+seconds+" seconds."+(pendingReturn?" Connect Moonlight from your iPad, then choose Keep here.":"");}
    else if(DateTime.Now.Second%4==0){string signature=Native.Signature();if(signature!=lastSignature)RefreshScreens();}
   }catch(Exception ex){Store.Log("UI refresh: "+ex.Message);}
  }
  sealed class ScreenRow {
   public ScreenInfo Info;public Panel Panel;public CheckBox Check;readonly ComboBox mode=new ComboBox();readonly Label indicator=new Label();readonly Dictionary<string,ScreenChoice> modes=new Dictionary<string,ScreenChoice>();
   public ScreenRow(ScreenInfo info){Info=info;Panel=new Panel{Width=735,Height=56,BackColor=Color.White,Margin=new Padding(0,0,0,8)};Check=new CheckBox{Text=info.Name,Checked=info.Active,Enabled=info.Available,Location=new Point(12,15),AutoSize=true,Width=340};Panel.Controls.Add(Check);mode.DropDownStyle=ComboBoxStyle.DropDownList;mode.Location=new Point(383,13);mode.Width=265;Panel.Controls.Add(mode);indicator.Location=new Point(658,18);indicator.AutoSize=true;UpdateIndicator(info);Panel.Controls.Add(indicator);AddMode(Native.CurrentChoice(info));AddMode(Native.DefaultChoice(info));if(info.IsTelevision){AddMode(new ScreenChoice{Id=info.Id,Width=3840,Height=2160,Hz=120});AddMode(new ScreenChoice{Id=info.Id,Width=3840,Height=2160,Hz=60});}AddMode(new ScreenChoice{Id=info.Id,Width=1920,Height=1080,Hz=60});mode.SelectedIndex=0;mode.Enabled=info.Available;}
   void AddMode(ScreenChoice c){string text=c.Width+" × "+c.Height+" · "+c.Hz+" Hz";if(modes.ContainsKey(text))return;modes[text]=c;mode.Items.Add(text);}
   public ScreenChoice Choice(){return modes[(string)mode.SelectedItem];}
   public void SetChoice(ScreenChoice c){AddMode(c);mode.SelectedItem=c.Width+" × "+c.Height+" · "+c.Hz+" Hz";}
   public void UpdateIndicator(ScreenInfo s){indicator.Text=s==null||!s.Available?"Unplugged":s.Active?"On":"Off";indicator.ForeColor=s!=null&&s.Active?Color.ForestGreen:Color.DimGray;}
  }
 }
}
