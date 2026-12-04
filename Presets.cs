using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;

namespace DisplaySelector {
 public sealed class SavedPreset {
  public ScreenChoice[] Screens;
  public string MainScreen;
  public bool ReturnAfterMoonlight;
 }
 public static class Presets {
  static string FileName {get{return Path.Combine(Store.Root,"presets.json");}}
  static Dictionary<string,SavedPreset> Read(){return File.Exists(FileName)?Store.Load<Dictionary<string,SavedPreset>>(FileName):new Dictionary<string,SavedPreset>();}
  public static void Save(string name,SavedPreset preset){var all=Read();all[name]=preset;Store.Save(FileName,all);}
  public static SavedPreset Resolve(string name,ScreenInfo[] all){
   SavedPreset saved;if(Read().TryGetValue(name,out saved))return saved;
   return CreateDefault(name,all);
  }
  public static SavedPreset CreateDefault(string name,ScreenInfo[] all){
   var available=all.Where(s=>s.Available).ToArray();ScreenInfo[] selected;
   if(name=="pc")selected=available.Where(s=>!s.IsVirtual&&!s.IsTelevision).ToArray();
   else if(name=="tv")selected=available.Where(s=>s.IsTelevision).Take(1).ToArray();
   else selected=available.Where(s=>s.IsVirtual).Take(1).ToArray();
   if(selected.Length==0)throw new InvalidOperationException("Select your screens with the checkboxes, then use Save preset to configure this preset for your setup.");
   string main=selected.Any(s=>Native.Kind(s.Id)==Native.MainId)?selected.First(s=>Native.Kind(s.Id)==Native.MainId).Id:selected.FirstOrDefault(s=>s.Primary)!=null?selected.First(s=>s.Primary).Id:selected[0].Id;
   return new SavedPreset{Screens=selected.Select(Native.DefaultChoice).ToArray(),MainScreen=main,ReturnAfterMoonlight=name=="ipad"};
  }
  public static void ValidateSaved(SavedPreset preset,ScreenInfo[] available){
   if(preset==null||preset.Screens==null||preset.Screens.Length==0)throw new InvalidOperationException("This preset is empty. Select screens and save it again.");
   foreach(var screen in preset.Screens)if(!available.Any(s=>s.Available&&s.Id==screen.Id))throw new InvalidOperationException("A saved screen is disconnected or has moved ports. Reconnect it, or select your screens and save the preset again.");
   if(!preset.Screens.Any(s=>s.Id==preset.MainScreen))throw new InvalidOperationException("The saved main screen is missing. Save the preset again.");
  }
 }
}
