namespace Ripple;
public partial class Shell {
 string dataRoot=Library.Root;
 bool importing;
 bool Managed(Clip clip){
  if(clip.Owned==null||!Path.IsPathFullyQualified(clip.File))return false;
  var folder=Path.GetDirectoryName(Path.GetFullPath(clip.File));
  return folder!=null&&(SamePath(folder,Path.Combine(dataRoot,"Sounds"))||SamePath(folder,Path.Combine(dataRoot,"Recordings")));
 }
 Clip CopyIntoLibrary(string source){
  string folder=Path.Combine(dataRoot,"Sounds");
  Directory.CreateDirectory(folder);
  string name=Path.GetFileNameWithoutExtension(source),extension=Path.GetExtension(source);
  string prefix=String.Concat(name.EnumerateRunes().Take(64))+"-"+Guid.NewGuid().ToString("N");
  string copy=Path.Combine(folder,prefix+extension);
  var before=AudioIdentity.Inspect(source);
  bool created=false;
  try{
   Clip result;
   try{
    using(var input=File.OpenRead(source))
    using(var output=new FileStream(copy,FileMode.CreateNew,FileAccess.Write,FileShare.None)){
     created=true;input.CopyTo(output);
    }
    result=Ripple.Clip.From(copy);
   }catch when(created&&extension.ToLowerInvariant() is ".ogg" or ".opus" or ".flac" or ".aac" or ".m4a"){
    File.Delete(copy);created=false;
    copy=Path.Combine(folder,prefix+".wav");
    var ps=new ProcessStartInfo("ffmpeg"){UseShellExecute=false,CreateNoWindow=true};
    foreach(var arg in new[]{"-n","-nostdin","-v","error","-protocol_whitelist","file,pipe","-i",source,"-vn","-ac","2","-ar","48000",copy})ps.ArgumentList.Add(arg);
    using var proc=Process.Start(ps)!;created=true;proc.WaitForExit();
    if(proc.ExitCode!=0)throw new InvalidDataException();
    result=Ripple.Clip.From(copy);
   }
   if(before!=null&&AudioIdentity.Inspect(source)!=before)throw new IOException("复制期间源文件被修改");
   result.Name=name;result.ImportedFrom=source;result.SourceIdentity=before;
   result.Owned=AudioIdentity.Inspect(copy)??throw new IOException("无法验证副本");
   created=false;return result;
  }finally{if(created)File.Delete(copy);}
 }
 async void Import(string[] files)=>await ImportAsync(files);
 async Task ImportAsync(string[] files,List<Clip>? merge=null){
  if(importing){Info("正在导入，请稍候");return;}
  importing=true;Info("正在复制到 Ripple…");
  int errors=0,duplicates=0;
  var added=new List<Clip>();
  try{
   var active=new HashSet<string>(StringComparer.OrdinalIgnoreCase);
   foreach(var c in lib.Clips){
    active.Add(Path.GetFullPath(c.File));
    if(c.ImportedFrom!=null&&File.Exists(c.File))active.Add(c.ImportedFrom);
   }
   var sources=new List<(string path,Clip? meta)>();
   if(merge!=null){
    foreach(var c in merge)if(c!=null&&!string.IsNullOrWhiteSpace(c.File))sources.Add((c.File,c));
   }else{
    await Task.Run(()=>{
     foreach(var path in files)try{
      if(Directory.Exists(path)){foreach(var file in Directory.EnumerateFiles(path))sources.Add((file,null));}
      else sources.Add((path,null));
     }catch{errors++;}
    });
   }
   foreach(var (path,meta) in sources)try{
    string file=Path.GetFullPath(path);
    if(!active.Add(file)){duplicates++;continue;}
    var old=lib.Trash.FirstOrDefault(t=>Managed(t.Clip)&&
     (SamePath(file,t.Clip.File)||(t.Clip.ImportedFrom!=null&&SamePath(file,t.Clip.ImportedFrom)&&
       t.Clip.SourceIdentity!=null&&t.Clip.SourceIdentity==AudioIdentity.Inspect(file)))&&
     t.Original!=null&&t.Original==AudioIdentity.Inspect(t.Clip.File));
    if(old!=null){added.Add(Recover(old));continue;}
    Clip fresh=await Task.Run(()=>CopyIntoLibrary(file));
    if(meta!=null){
     fresh.Group=meta.Group??"我的音效";fresh.Name=string.IsNullOrWhiteSpace(meta.Name)?fresh.Name:meta.Name;
     fresh.Star=meta.Star;fresh.Hotkey=meta.Hotkey??"";fresh.Gain=Math.Clamp(meta.Gain,0,1.5);
     fresh.Symbol=meta.Symbol;fresh.Tint=meta.Tint;
    }
    string? embedded=await Task.Run(()=>SaveEmbeddedCover(fresh.File));
    if(embedded!=null&&LoadPicture(embedded,96)==null)embedded=null;
    string cover=embedded??"";
    if(meta?.Cover!=null){
     if(meta.Cover=="")cover="";
     else if(File.Exists(meta.Cover))cover=StoreCover(meta.Cover)??cover;
    }
    fresh.Cover=cover;
    added.Add(fresh);
   }catch{errors++;}
   lib.Clips.InsertRange(merge==null?0:lib.Clips.Count,added);
   last=audio.Current??added.FirstOrDefault()??last;RegisterKeys();OpenLibrary();
   Info($"已导入 {added.Count} 条音效"+(duplicates>0?$" · 跳过 {duplicates} 个重复项":"")+(errors>0?$" · {errors} 个文件复制或解码失败":""));
   SaveNow();
  }catch(Exception e){Info("导入失败 · "+e.Message);}
  finally{importing=false;}
 }
}
