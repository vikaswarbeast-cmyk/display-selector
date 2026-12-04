using System;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.InteropServices;

namespace DisplaySelector {
 public sealed class DisplayState {
  public Native.Path[] Paths;
  public byte[] Modes;
  public uint ModeCount;
 }
 public sealed class ScreenInfo {
  public string Id, Name, GdiName;
  public bool Available, Active, Primary, IsVirtual, IsTelevision;
  public int Width, Height;
  public double Hz;
  public override string ToString(){return Name;}
 }
 public sealed class ScreenChoice {
  public string Id;
  public int Width, Height, Hz;
 }
 public sealed class DisplayPlan {
  public Native.Path[] Paths;
  public byte[] Modes;
  public ScreenChoice[] Choices;
 }
 public static class Native {
  [StructLayout(LayoutKind.Sequential)] public struct Luid { public uint Low; public int High; }
  [StructLayout(LayoutKind.Sequential)] public struct Rational {public uint N,D;}
  [StructLayout(LayoutKind.Sequential)] public struct Source {public Luid Adapter;public uint Id,Mode,Status;}
  [StructLayout(LayoutKind.Sequential)] public struct Target {public Luid Adapter;public uint Id,Mode,Technology,Rotation,Scaling;public Rational Refresh;public uint Scan;[MarshalAs(UnmanagedType.Bool)]public bool Available;public uint Status;}
  [StructLayout(LayoutKind.Sequential)] public struct Path {public Source Source;public Target Target;public uint Flags;}
  [StructLayout(LayoutKind.Sequential)] public struct Header {public uint Type,Size;public Luid Adapter;public uint Id;}
  [StructLayout(LayoutKind.Sequential,CharSet=CharSet.Unicode)] public struct TargetName {public Header Header;public uint Flags,Technology;public ushort Manufacturer,Product;public uint Connector;[MarshalAs(UnmanagedType.ByValTStr,SizeConst=64)]public string Friendly;[MarshalAs(UnmanagedType.ByValTStr,SizeConst=128)]public string DevicePath;}
  [StructLayout(LayoutKind.Sequential,CharSet=CharSet.Unicode)] public struct SourceName {public Header Header;[MarshalAs(UnmanagedType.ByValTStr,SizeConst=32)]public string Name;}
  [StructLayout(LayoutKind.Sequential)] public struct VideoSignal {public ulong PixelRate;public Rational HSync,VSync;public uint Width,Height,TotalWidth,TotalHeight,Standard,Scan;}
  [StructLayout(LayoutKind.Sequential)] public struct PreferredMode {public Header Header;public uint Width,Height;public VideoSignal Signal;}
  [StructLayout(LayoutKind.Sequential,CharSet=CharSet.Unicode)] public struct GdiMode {
   [MarshalAs(UnmanagedType.ByValTStr,SizeConst=32)]public string DeviceName;
   public ushort SpecVersion,DriverVersion,Size,DriverExtra;
   public uint Fields;public int X,Y;public uint Orientation,FixedOutput;
   public short Color,Duplex,YResolution,TTOption,Collate;
   [MarshalAs(UnmanagedType.ByValTStr,SizeConst=32)]public string FormName;
   public ushort LogPixels;public uint BitsPerPixel,Width,Height,DisplayFlags,Frequency,ICMMethod,ICMIntent,MediaType,DitherType,Reserved1,Reserved2,PanningWidth,PanningHeight;
  }
  [DllImport("user32.dll")] static extern int GetDisplayConfigBufferSizes(uint flags,out uint paths,out uint modes);
  [DllImport("user32.dll")] static extern int QueryDisplayConfig(uint flags,ref uint paths,[Out]Path[] pathArray,ref uint modes,IntPtr modeArray,IntPtr topology);
  [DllImport("user32.dll",EntryPoint="DisplayConfigGetDeviceInfo")] static extern int TargetInfo(ref TargetName packet);
  [DllImport("user32.dll",EntryPoint="DisplayConfigGetDeviceInfo")] static extern int SourceInfo(ref SourceName packet);
  [DllImport("user32.dll",EntryPoint="DisplayConfigGetDeviceInfo")] static extern int PreferredInfo(ref PreferredMode packet);
  [DllImport("user32.dll")] static extern int SetDisplayConfig(uint pathCount,Path[] paths,uint modeCount,IntPtr modes,uint flags);
  [DllImport("user32.dll",CharSet=CharSet.Unicode)]static extern bool EnumDisplaySettingsEx(string name,int index,ref GdiMode mode,uint flags);
  [DllImport("user32.dll",CharSet=CharSet.Unicode)]static extern int ChangeDisplaySettingsEx(string name,ref GdiMode mode,IntPtr hwnd,uint flags,IntPtr data);
  public const string MainId="GSM7766", SecondId="GSM5B73", TvId="GSM0001", IpadId="MTT1337";
  static void Check(int code,string action){if(code!=0)throw new InvalidOperationException(action+" failed (Windows error "+code+").");}
  public static DisplayState Capture(uint flags){
   for(int attempt=0;attempt<5;attempt++){
    uint np,nm;Check(GetDisplayConfigBufferSizes(flags,out np,out nm),"Read display sizes");
    Path[] paths=new Path[np];IntPtr modes=Marshal.AllocHGlobal((int)Math.Max(1,nm)*64);
    try {
     int result=QueryDisplayConfig(flags,ref np,paths,ref nm,modes,IntPtr.Zero);
     if(result==122)continue;
     Check(result,"Read displays");Array.Resize(ref paths,(int)np);
     byte[] bytes=new byte[nm*64];if(bytes.Length>0)Marshal.Copy(modes,bytes,0,bytes.Length);
     return new DisplayState{Paths=paths,Modes=bytes,ModeCount=nm};
    }finally{Marshal.FreeHGlobal(modes);}
   }
   throw new InvalidOperationException("The displays are changing. Wait a moment and try again.");
  }
  static TargetName TargetDetails(Path p){var n=new TargetName();n.Header=new Header{Type=2,Size=(uint)Marshal.SizeOf(typeof(TargetName)),Adapter=p.Target.Adapter,Id=p.Target.Id};Check(TargetInfo(ref n),"Read display identity");return n;}
  static string GdiName(Path p){var n=new SourceName();n.Header=new Header{Type=1,Size=(uint)Marshal.SizeOf(typeof(SourceName)),Adapter=p.Source.Adapter,Id=p.Source.Id};Check(SourceInfo(ref n),"Read display name");return n.Name;}
  static string Key(Path p){return (TargetDetails(p).DevicePath??"").ToUpperInvariant();}
  static string SourceKey(Path p){return p.Source.Adapter.High+":"+p.Source.Adapter.Low+":"+p.Source.Id;}
  public static string Kind(string id){foreach(string key in new[]{MainId,SecondId,TvId,IpadId})if(id.ToUpperInvariant().Contains(key))return key;return id;}
  static string Label(string id,string fallback){switch(Kind(id)){case MainId:return "32-inch LG monitor";case SecondId:return "24-inch LG monitor";case TvId:return "LG TV (HDMI)";case IpadId:return "iPad / Moonlight virtual display";default:return fallback;}}
  static int Rank(string id){switch(Kind(id)){case MainId:return 0;case SecondId:return 1;case TvId:return 2;case IpadId:return 3;default:return 4;}}
  public static ScreenInfo[] Screens(){
   var state=Capture(1);var result=new Dictionary<string,ScreenInfo>();
   foreach(var p in state.Paths){
    var target=TargetDetails(p);string key=(target.DevicePath??"").ToUpperInvariant();if(key.Length==0)continue;
    ScreenInfo old;bool active=(p.Flags&1)!=0;
    if(result.TryGetValue(key,out old)&&(!active || old.Active))continue;
    string friendly=(target.Friendly??"").ToLowerInvariant();
    bool virtualScreen=Kind(key)==IpadId||p.Target.Technology==17||friendly.Contains("virtual")||friendly.Contains("vdd")||friendly.Contains("iddsample");
    var info=new ScreenInfo{Id=key,Name=Label(key,target.Friendly),Available=p.Target.Available,Active=active,GdiName=GdiName(p),IsVirtual=virtualScreen,IsTelevision=Kind(key)==TvId||friendly.Contains(" tv")||friendly.StartsWith("tv ")||friendly.Contains("television")};
    if(active&&p.Source.Mode<state.ModeCount){int o=(int)p.Source.Mode*64;info.Width=BitConverter.ToInt32(state.Modes,o+16);info.Height=BitConverter.ToInt32(state.Modes,o+20);info.Primary=BitConverter.ToInt32(state.Modes,o+28)==0&&BitConverter.ToInt32(state.Modes,o+32)==0;}
    if(active&&p.Target.Refresh.D>0)info.Hz=(double)p.Target.Refresh.N/p.Target.Refresh.D;
    result[key]=info;
   }
   return result.Values.OrderBy(x=>Rank(x.Id)).ThenBy(x=>x.Name).ToArray();
  }
  public static ScreenChoice DefaultChoice(ScreenInfo s){
   int w=1920,h=1080,hz=60;
   switch(Kind(s.Id)){case MainId:w=2560;h=1440;hz=165;break;case SecondId:w=1920;h=1080;hz=144;break;case TvId:w=2560;h=1440;hz=120;break;case IpadId:w=2388;h=1668;hz=120;break;default:
    if(s.Active&&s.Width>0&&s.Height>0){w=s.Width;h=s.Height;hz=(int)Math.Round(s.Hz);}
    else{try{var p=Capture(1).Paths.First(v=>v.Target.Available&&Key(v)==s.Id);var preferred=new PreferredMode();preferred.Header=new Header{Type=3,Size=(uint)Marshal.SizeOf(typeof(PreferredMode)),Adapter=p.Target.Adapter,Id=p.Target.Id};if(PreferredInfo(ref preferred)==0&&preferred.Width>=640&&preferred.Height>=480){w=(int)preferred.Width;h=(int)preferred.Height;if(preferred.Signal.VSync.D>0)hz=(int)Math.Round((double)preferred.Signal.VSync.N/preferred.Signal.VSync.D);}}catch{}}
    break;}
   return new ScreenChoice{Id=s.Id,Width=w,Height=h,Hz=hz};
  }
  public static ScreenChoice CurrentChoice(ScreenInfo s){return s.Active?new ScreenChoice{Id=s.Id,Width=s.Width,Height=s.Height,Hz=(int)Math.Round(s.Hz)}:DefaultChoice(s);}
  public static ScreenChoice[] DriverModes(ScreenInfo screen){
   // An inactive GDI source can expose a different monitor's modes. Only query
   // the driver when CCD confirms this exact screen is attached to that source.
   if(!screen.Active)return new ScreenChoice[0];
   var result=new List<ScreenChoice>();
   for(int i=0;i<16384;i++){var mode=new GdiMode{Size=(ushort)Marshal.SizeOf(typeof(GdiMode))};if(!EnumDisplaySettingsEx(screen.GdiName,i,ref mode,0))break;if(mode.BitsPerPixel!=32||mode.Width<640||mode.Height<480||mode.Frequency<=1||(mode.DisplayFlags&2)!=0)continue;result.Add(new ScreenChoice{Id=screen.Id,Width=(int)mode.Width,Height=(int)mode.Height,Hz=(int)mode.Frequency});}
   return result.GroupBy(c=>c.Width+"x"+c.Height+"@"+c.Hz).Select(g=>g.First()).ToArray();
  }
  public static DisplayPlan Build(ScreenChoice[] choices,string primary){
   if(choices==null||choices.Length==0)throw new InvalidOperationException("Check at least one screen.");
   if(choices.Select(c=>c.Id).Distinct().Count()!=choices.Length)throw new InvalidOperationException("A screen can only be selected once.");
   var current=Capture(1);var available=current.Paths.Where(x=>x.Target.Available).ToArray();
   var ordered=choices.OrderBy(c=>c.Id==primary?0:1).ToArray();
   if(!ordered.Any(c=>c.Id==primary))throw new InvalidOperationException("Choose a checked screen as the main screen.");
   // Reserve the current source of each selected active target before assigning inactive targets.
   var reserved=new Dictionary<string,string>();
   foreach(var c in ordered){var a=available.Where(p=>Key(p)==c.Id&&(p.Flags&1)!=0).ToArray();if(a.Length>0)reserved[c.Id]=SourceKey(a[0]);}
   var used=new HashSet<string>();var paths=new List<Path>();byte[] modes=new byte[ordered.Length*64];int positionX=0;
   for(int i=0;i<ordered.Length;i++){
    var c=ordered[i];if(c.Width<640||c.Height<480||c.Hz<1)throw new InvalidOperationException("Invalid display mode.");
    var candidates=available.Where(p=>Key(p)==c.Id).OrderBy(p=>(p.Flags&1)!=0?0:1).ToArray();
    if(candidates.Length==0)throw new InvalidOperationException("A selected screen is disconnected. Refresh and check its cable or power.");
    var viable=candidates.Where(p=>!used.Contains(SourceKey(p))&&!reserved.Any(r=>r.Key!=c.Id&&r.Value==SourceKey(p))).ToArray();
    if(viable.Length==0)throw new InvalidOperationException("Windows cannot extend all the selected screens on separate outputs.");
    Path path=viable[0];used.Add(SourceKey(path));path.Flags=1;path.Source.Mode=(uint)i;path.Target.Mode=0xffffffff;
    path.Target.Rotation=1;path.Target.Scaling=128;path.Target.Refresh=new Rational();path.Target.Scan=0;paths.Add(path);
    int offset=i*64;Put(modes,offset,1);Put(modes,offset+4,(int)path.Source.Id);Put(modes,offset+8,(int)path.Source.Adapter.Low);Put(modes,offset+12,path.Source.Adapter.High);
    Put(modes,offset+16,c.Width);Put(modes,offset+20,c.Height);Put(modes,offset+24,4);Put(modes,offset+28,positionX);positionX+=c.Width;
   }
   return new DisplayPlan{Paths=paths.ToArray(),Modes=modes,Choices=ordered};
  }
  static void Put(byte[] bytes,int offset,int value){Buffer.BlockCopy(BitConverter.GetBytes(value),0,bytes,offset,4);}
  static void Set(Path[] paths,byte[] bytes,uint count,uint flags){IntPtr buffer=Marshal.AllocHGlobal(Math.Max(64,bytes.Length));try{if(bytes.Length>0)Marshal.Copy(bytes,0,buffer,bytes.Length);Check(SetDisplayConfig((uint)paths.Length,paths,count,buffer,flags),"Set display layout");}finally{Marshal.FreeHGlobal(buffer);}}
  public static void Validate(DisplayPlan plan){Set(plan.Paths,plan.Modes,(uint)plan.Paths.Length,0x20|0x40|0x400);}
  public static void Apply(DisplayPlan plan){
   Validate(plan);Set(plan.Paths,plan.Modes,(uint)plan.Paths.Length,0x20|0x80|0x200|0x400);
   foreach(var choice in plan.Choices){
    var screen=Screens().FirstOrDefault(s=>s.Id==choice.Id&&s.Active);if(screen==null)throw new InvalidOperationException("Windows did not activate one of the checked screens.");
    var mode=new GdiMode{Size=(ushort)Marshal.SizeOf(typeof(GdiMode))};if(!EnumDisplaySettingsEx(screen.GdiName,-1,ref mode,0))throw new InvalidOperationException("Cannot read the new display mode.");
    mode.Width=(uint)choice.Width;mode.Height=(uint)choice.Height;mode.Frequency=(uint)choice.Hz;mode.BitsPerPixel=32;mode.Fields=0x005c0000;
    Check(ChangeDisplaySettingsEx(screen.GdiName,ref mode,IntPtr.Zero,2,IntPtr.Zero),"Test resolution and refresh rate");
    Check(ChangeDisplaySettingsEx(screen.GdiName,ref mode,IntPtr.Zero,1,IntPtr.Zero),"Apply resolution and refresh rate");
   }
   var actual=Screens().Where(s=>s.Active).ToArray();
   if(actual.Length!=plan.Choices.Length||actual.Any(s=>!plan.Choices.Any(c=>c.Id==s.Id)))throw new InvalidOperationException("Windows did not apply the exact checkbox selection.");
   foreach(var choice in plan.Choices){var s=actual.First(v=>v.Id==choice.Id);if(s.Width!=choice.Width||s.Height!=choice.Height||Math.Abs(s.Hz-choice.Hz)>1)throw new InvalidOperationException("The requested resolution or refresh rate could not be applied.");}
  }
  public static void Restore(DisplayState state){
   try{Set(state.Paths,state.Modes,state.ModeCount,0x20|0x40);Set(state.Paths,state.Modes,state.ModeCount,0x20|0x80|0x200);}
   catch{Set(state.Paths,state.Modes,state.ModeCount,0x20|0x80|0x200|0x400);}
  }
  public static bool HasPhysical(DisplayState state){var physical=Screens().Where(s=>!s.IsVirtual).Select(s=>s.Id).ToArray();return state.Paths.Any(p=>physical.Contains(Key(p)));}
  public static void EmergencyRestore(){
   var screens=Screens().Where(s=>s.Available&&!s.IsVirtual).ToArray();var pc=screens.Where(s=>!s.IsTelevision).ToArray();
   if(pc.Length==0)pc=screens;
   if(pc.Length==0)throw new InvalidOperationException("No physical screen is connected. Connect a monitor, then choose PC monitors again.");
   Apply(Build(pc.Select(DefaultChoice).ToArray(),pc[0].Id));
  }
  public static string Signature(){
   var state=Capture(2);var parts=new List<string>();
   foreach(var path in state.Paths){int o=(int)path.Source.Mode*64;if(path.Source.Mode>=state.ModeCount)throw new InvalidOperationException("Active source mode is missing.");parts.Add(Key(path)+":"+BitConverter.ToInt32(state.Modes,o+16)+"x"+BitConverter.ToInt32(state.Modes,o+20)+":"+BitConverter.ToInt32(state.Modes,o+28)+","+BitConverter.ToInt32(state.Modes,o+32)+":"+path.Target.Refresh.N+"/"+path.Target.Refresh.D+":"+path.Target.Rotation);}
   parts.Sort(StringComparer.Ordinal);return string.Join("|",parts);
  }
 }
}
