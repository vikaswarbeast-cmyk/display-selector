using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Microsoft.Win32;

namespace DisplaySelector {
 public static class DisplayModes {
  static Dictionary<string,ScreenChoice[]> cache;
  static string CacheFile {get{return Path.Combine(Store.Root,"mode-cache.json");}}
  static string ModeKey(ScreenChoice c){return c.Width+"x"+c.Height+"@"+c.Hz;}
  public static ScreenChoice[] Get(ScreenInfo screen){
   if(cache==null){try{cache=File.Exists(CacheFile)?Store.Load<Dictionary<string,ScreenChoice[]>>(CacheFile):new Dictionary<string,ScreenChoice[]>();}catch{cache=new Dictionary<string,ScreenChoice[]>();}}
   var modes=new List<ScreenChoice>();ScreenChoice[] cached;
   if(cache.TryGetValue(screen.Id,out cached))modes.AddRange(cached);
   modes.AddRange(ReadEdid(screen.Id));
   var driver=Native.DriverModes(screen);modes.AddRange(driver);
   if(driver.Length>0){var merged=modes.GroupBy(ModeKey).Select(g=>g.First()).ToArray();if(cached==null||!cached.Select(ModeKey).OrderBy(v=>v).SequenceEqual(merged.Select(ModeKey).OrderBy(v=>v))){cache[screen.Id]=merged;try{Store.Save(CacheFile,cache);}catch(Exception ex){Store.Log("Mode cache: "+ex.Message);}}}
   modes.Add(Native.CurrentChoice(screen));modes.Add(Native.DefaultChoice(screen));
   return modes.Where(c=>c.Width>=640&&c.Height>=480&&c.Hz>0).GroupBy(ModeKey).Select(g=>g.First()).OrderByDescending(c=>(long)c.Width*c.Height).ThenByDescending(c=>c.Hz).ToArray();
  }
  static ScreenChoice[] ReadEdid(string id){
   try{
    var parts=id.Split('#');if(parts.Length<3)return new ScreenChoice[0];
    using(var key=Registry.LocalMachine.OpenSubKey("SYSTEM\\CurrentControlSet\\Enum\\DISPLAY\\"+parts[1]+"\\"+parts[2]+"\\Device Parameters")){
     if(key==null)return new ScreenChoice[0];var data=key.GetValue("EDID") as byte[];if(data==null)return new ScreenChoice[0];data=(byte[])data.Clone();
     using(var overrides=key.OpenSubKey("EDID_OVERRIDE")){if(overrides!=null)foreach(string name in overrides.GetValueNames()){int block;var bytes=overrides.GetValue(name) as byte[];if(int.TryParse(name,out block)&&block>=0&&block<256&&bytes!=null&&bytes.Length==128){if(data.Length<(block+1)*128)Array.Resize(ref data,(block+1)*128);Buffer.BlockCopy(bytes,0,data,block*128,128);}}}
     return ParseEdid(data,id);
    }
   }catch(Exception ex){Store.Log("EDID modes: "+ex.Message);return new ScreenChoice[0];}
  }
  public static ScreenChoice[] ParseEdid(byte[] data,string id){
   var modes=new List<ScreenChoice>();if(data==null||data.Length<128)return modes.ToArray();
   for(int block=0;block<data.Length/128;block++){
    int start=block*128,sum=0;for(int i=start;i<start+128;i++)sum+=data[i];if((sum&255)!=0)continue;
    if(block==0){for(int o=start+54;o+18<=start+126;o+=18)Detailed(data,o,id,modes);}
    else if(data[start]==2){int dtd=data[start+2];if(dtd>=4&&dtd<=126)for(int o=start+dtd;o+18<=start+127;o+=18)Detailed(data,o,id,modes);}
    else if(data[start]==0x70){
     int end=Math.Min(start+127,start+5+data[start+2]);
     for(int p=start+5;p+3<=end;){int tag=data[p],length=data[p+2],next=p+3+length;if(next>end)break;if(tag==0&&length==0)break;
      if(tag==3||tag==0x22)for(int o=p+3;o+20<=next;o+=20){long clock=(data[o]+(data[o+1]<<8)+(data[o+2]<<16)+1L)*(tag==3?10000L:1000L);int width=U16(data,o+4)+1,hblank=U16(data,o+6)+1,height=U16(data,o+12)+1,vblank=U16(data,o+14)+1;Add(modes,id,width,height,(double)clock/((long)(width+hblank)*(height+vblank)));}
      p=next;
     }
    }
   }
   return modes.GroupBy(ModeKey).Select(g=>g.First()).ToArray();
  }
  static int U16(byte[] data,int offset){return data[offset]+(data[offset+1]<<8);}
  static void Detailed(byte[] data,int offset,string id,List<ScreenChoice> modes){
   int clock=U16(data,offset)*10000;if(clock==0||(data[offset+17]&128)!=0)return;
   int width=data[offset+2]+((data[offset+4]>>4)<<8),hblank=data[offset+3]+((data[offset+4]&15)<<8),height=data[offset+5]+((data[offset+7]>>4)<<8),vblank=data[offset+6]+((data[offset+7]&15)<<8);
   long total=(long)(width+hblank)*(height+vblank);if(total>0)Add(modes,id,width,height,(double)clock/total);
  }
  static void Add(List<ScreenChoice> modes,string id,int width,int height,double hz){if(width>=640&&height>=480&&hz>=2&&hz<=int.MaxValue)modes.Add(new ScreenChoice{Id=id,Width=width,Height=height,Hz=(int)Math.Round(hz)});}
  public static int[] Rates(IEnumerable<ScreenChoice> modes,int width,int height){return modes.Where(c=>c.Width==width&&c.Height==height).Select(c=>c.Hz).Distinct().OrderByDescending(v=>v).ToArray();}
 }
}
