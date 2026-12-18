using System;
using System.IO;
using System.IO.Compression;
using System.Text;
using System.Security.Cryptography;
using System.Windows.Forms;
using System.Diagnostics;
using System.Collections.Generic;
using System.Text.RegularExpressions;
using Microsoft.Win32;

public static class HM2 {
 static string[] files={"hlm2_data_desktop.wad","HotlineMiami2.exe"};
 static string[] original={"a543f806ea8e403941d367406eb18e8e87fa7053c837ea2c83963d53c5b81e0e","56fde3b1e4bbb650e1afdfcafaa5585ee93330f035b907c0ef5528781b88fb80"};
 static string[] patched={"67925ca977254e5a0b0b52ada7821a8d6b40c20efba5aafb5c22f610a503afa3","64709be1dcb3cc832c87cbeb4f32355eaadf2e7e60beb035acdbc332c6ca467a"};
 const string payload="87db761aba4b150f7786d873a4a12ffa03f8beeada50d84e45907e8f22316ba0";
 static string Hash(byte[] x){using(var h=SHA256.Create())return BitConverter.ToString(h.ComputeHash(x)).Replace("-","").ToLowerInvariant();}
 static string Digest(string file){return Hash(File.ReadAllBytes(file));}
 static bool Game(string dir){return Array.TrueForAll(files,f=>File.Exists(Path.Combine(dir,f)));}
 static string Find(string here){
  var candidates=new HashSet<string>(StringComparer.OrdinalIgnoreCase);
  candidates.Add(here);
  string steam=Registry.GetValue(@"HKEY_CURRENT_USER\Software\Valve\Steam","SteamPath",null) as string;
  if(!String.IsNullOrEmpty(steam)){
   string sub=@"steamapps\common\Hotline Miami 2";
   candidates.Add(Path.Combine(steam,sub));
   string vdf=Path.Combine(steam,@"steamapps\libraryfolders.vdf");
   if(File.Exists(vdf))foreach(string line in File.ReadLines(vdf)){
    var m=Regex.Match(line,"\u0022path\u0022\\s+\u0022([^\u0022]+)\u0022");
    if(m.Success)candidates.Add(Path.Combine(m.Groups[1].Value.Replace(@"\\",@"\"),sub));
   }
  }
  foreach(string dir in candidates)if(Game(dir))return Path.GetFullPath(dir);
  using(var dialog=new FolderBrowserDialog()){
   dialog.Description="请选择包含 HotlineMiami2.exe 的游戏文件夹";dialog.ShowNewFolderButton=false;
   if(dialog.ShowDialog()==DialogResult.OK && Game(dialog.SelectedPath))return dialog.SelectedPath;
  }
  throw new Exception("未选中游戏目录，已取消。");
 }
 static void StopIfRunning(){
  if(Process.GetProcessesByName("HotlineMiami2").Length!=0)throw new Exception("请先退出游戏。");
 }
 static byte[] Rebuild(BinaryReader reader,byte[] src,int size){
  byte[] dest=new byte[size];int pos=0;
  while(true){
   int kind=reader.ReadByte();if(kind==255)break;
   int off=reader.ReadInt32(),len=reader.ReadInt32(),count=kind==0?len:reader.ReadInt32();
   if(kind>1||len<0||len>size-pos||count<0||count>len||off<0||off>src.Length-count)throw new InvalidDataException();
   if(kind==0)Buffer.BlockCopy(src,off,dest,pos,len);
   else{
    int got=0;while(got<len){int n=reader.Read(dest,pos+got,len-got);if(n==0)throw new EndOfStreamException();got+=n;}
    for(int i=0;i<count;i++)dest[pos+i]^=src[off+i];
   }
   pos+=len;
  }
  if(pos!=size)throw new InvalidDataException();return dest;
 }
 public static void Run(string here,string mode,string folder){
  if(mode!="install" && mode!="restore")throw new ArgumentException();
  StopIfRunning();
  string dir=String.IsNullOrEmpty(folder)?Find(here):Path.GetFullPath(folder);
  Console.WriteLine("游戏目录 "+dir);
  bool undo=mode=="restore";string[] target=undo?original:patched;
  string[] paths=Array.ConvertAll(files,f=>Path.Combine(dir,f));
  string[] hashes=Array.ConvertAll(paths,Digest);
  int changes=0;
  for(int i=0;i<2;i++){
   if((File.GetAttributes(paths[i])&(FileAttributes.ReparsePoint|FileAttributes.ReadOnly))!=0)throw new Exception("文件为链接或只读，已停止。");
   if(hashes[i]!=original[i] && hashes[i]!=patched[i])throw new Exception("版本不匹配，未修改文件。请检查 "+files[i]);
   if(hashes[i]!=target[i])changes++;
  }
  if(changes==0){Console.WriteLine(undo?"已经是原版。":"已安装简体中文补丁。");return;}
  if(!undo && changes!=2)throw new Exception("文件版本混合，请先还原。");
  string backup=Path.Combine(dir,"HM2-ZH-backups");
  if(Directory.Exists(backup)&&(File.GetAttributes(backup)&FileAttributes.ReparsePoint)!=0)throw new Exception("备份目录不能是链接。");
  string stamp=DateTime.Now.ToString("yyyyMMdd-HHmmss-fff")+"-"+Guid.NewGuid().ToString("N").Substring(0,6);
  string work=Path.Combine(backup,stamp);
  byte[][] result=new byte[2][];
  if(undo){
   if(!Directory.Exists(backup))throw new Exception("未找到备份，请使用 Steam 验证文件完整性。");
   foreach(string b in Directory.GetDirectories(backup)){
    if(!Game(b))continue;
    if(Digest(Path.Combine(b,files[0]))==original[0] && Digest(Path.Combine(b,files[1]))==original[1]){
     for(int i=0;i<2;i++)result[i]=File.ReadAllBytes(Path.Combine(b,files[i]));break;
    }
   }
   if(result[0]==null)throw new Exception("未找到匹配的原版备份，请使用 Steam 验证文件完整性。");
  }else{
   using(var data=new MemoryStream()){
    for(int k=0;k<4;k++){var part=File.ReadAllBytes(Path.Combine(here,"patch."+k.ToString("000")));data.Write(part,0,part.Length);}
    if(Hash(data.ToArray())!=payload)throw new Exception("补丁校验失败，请重新下载完整 ZIP。");
    data.Position=0;
    using(var reader=new BinaryReader(new GZipStream(data,CompressionMode.Decompress))){
     for(int i=0;i<2;i++)result[i]=Rebuild(reader,File.ReadAllBytes(paths[i]),i==0?139209245:26086400);
    }
   }
  }
  for(int i=0;i<2;i++)if(Hash(result[i])!=target[i])throw new Exception("输出校验失败，未安装。");
  Directory.CreateDirectory(work);Console.WriteLine("本次备份 "+work);
  string[] stage=Array.ConvertAll(files,f=>Path.Combine(work,f+".stage"));
  string[] saved=Array.ConvertAll(files,f=>Path.Combine(work,f));
  for(int i=0;i<2;i++){
   File.Copy(paths[i],saved[i]);File.WriteAllBytes(stage[i],result[i]);
   if(Digest(saved[i])!=hashes[i] || Digest(stage[i])!=target[i])throw new IOException("备份或写入校验失败。");
  }
  StopIfRunning();int done=0;
  try{
   for(int i=0;i<2;i++){
    if(Digest(paths[i])!=hashes[i])throw new IOException("游戏文件已变化。");
    File.Replace(stage[i],paths[i],null);done++;
    if(Digest(paths[i])!=target[i])throw new IOException("安装校验失败。");
   }
  }catch{
   for(int i=done-1;i>=0;i--){
    if(Digest(paths[i])==target[i])File.Copy(saved[i],paths[i],true);
    if(Digest(paths[i])!=hashes[i])Console.WriteLine("请检查并手动恢复 "+saved[i]);
   }
   throw;
  }
  Console.WriteLine(undo?"已还原原版。":"汉化安装完成。请在 Options > Language 中选择简体中文（原 Polski 位置）。");
 }
}
