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
 static string[] legacy={"67925ca977254e5a0b0b52ada7821a8d6b40c20efba5aafb5c22f610a503afa3","64709be1dcb3cc832c87cbeb4f32355eaadf2e7e60beb035acdbc332c6ca467a"};
 static string[] prior={"2a285e9a7e209d8153dabcae02ec95b549532f3a63a95b076b623c86e4af68ca","737aab21a19760a5f882ae4463e0194fcbdbfc9fa6839f5e3f9eb1f9a98d9687"};
 static string[] lastBuild={"8e236c6de7b6d899dc2cc0d1e002cad51846c7af69bd5258fcecfffa07a47049","6699c4a48057751aa52a1bd95256338a576c440d4b52190bacf01bab844b5ada"};
 static string[] reviewBuild={"b274423f51d8f9e9534776a4b48f20cc89c169434608c0567bb15141964f07bb","ebc7ea8c70b421f80b25f6af6e1470ce220111b2a1ff01dc27107d82407efca2"};
 static string[] uiBuild={"eec7f9fe80673f5a38ce65dfb3dbeba7810194697a7e010fca24be32dbb2553d","b0d6426b1b73b79194f81c7445f4988898ff6f26d855181db4f1d644bd30ab9f"};
 const string contrastWad="883fd19796744b9f5f43c26eb2bc957b29d054012a29b29215d083f989f58650";
 static string[] clearBuild={"29cca37e4515dd9b66957a60536df779bca926cd65e0937bfffbaeafe5e5e159","5bd6f2b34fd1dc9aba1cbd2b1c20f154362ebcf8cfd388ca6ca62d0b176d7d43"};
 static string[] colorBuild={"1455a63d62664ef140fdd2fd7830d45c744cb84cda814b44584d2c59aba81dc7","5bd6f2b34fd1dc9aba1cbd2b1c20f154362ebcf8cfd388ca6ca62d0b176d7d43"};
 static string[] patched={"49ab3af37397a1b1e1f0027b41778d9597d18ec2fc17ef730357969f5669b49b","9ac6feaf3d2918020e88233744ebd37d1f8f034444bbda53d0630af757fdff1d"};
 const string payload="714f5841e42d11d3ed82c1af96ad619c90760ccd01c744fb2ed4758e3585de45";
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

 static int FindLanguage(byte[] b){
  int pos=0, found=-1;
  while(pos<=b.Length-4){
   int n=BitConverter.ToInt32(b,pos);pos+=4;
   if(n==unchecked((int)0xdeadbeef) && pos==b.Length)return found;
   if(n<=0 || n>1024 || n>b.Length-pos-4)break;
   string name=Encoding.ASCII.GetString(b,pos,n);pos+=n;
   int len=BitConverter.ToInt32(b,pos);pos+=4;
   if(len<0 || len>b.Length-pos)break;
   if(name=="language.dat"){
    if(found>=0 || len!=4)break;
    found=pos;
   }
   pos+=len;
  }
  throw new InvalidDataException("无法识别 savedata.vfs，已停止，未改写存档。");
 }
 static void Language(string backup,string work,bool undo){
  StopIfRunning();
  string docs=Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments);
  if(String.IsNullOrEmpty(docs))throw new IOException("找不到文档目录。");
  string folder=Path.Combine(docs,@"My Games\HotlineMiami2");
  string file=Path.Combine(folder,"savedata.vfs");
  string state=Path.Combine(backup,"language-"+Hash(Encoding.UTF8.GetBytes(folder)).Substring(0,16)+".txt");
  if(undo&&!File.Exists(state))return;
  bool exists=File.Exists(file);
  if(exists && (File.GetAttributes(file)&(FileAttributes.ReadOnly|FileAttributes.ReparsePoint))!=0)throw new IOException("存档只读或为链接。");
  byte[] old=exists?File.ReadAllBytes(file):new byte[]{239,190,173,222};
  int offset=FindLanguage(old);
  int was=offset<0?-1:BitConverter.ToInt32(old,offset);
  int target=undo?Int32.Parse(File.ReadAllText(state)):5;
  if(target< -1 || target>255 || (offset>=0 && (was<0 || was>255)))throw new InvalidDataException("语言设置异常。");
  Directory.CreateDirectory(backup);
  if(!undo&&!File.Exists(state)){
   using(var s=new StreamWriter(new FileStream(state,FileMode.CreateNew,FileAccess.Write)))s.Write(was);
  }
  if(was!=target && (!undo || was==5)){
   byte[] next;
   using(var ms=new MemoryStream()){
    var writer=new BinaryWriter(ms);
    if(offset<0){
     writer.Write(old,0,old.Length-4);writer.Write(12);writer.Write(Encoding.ASCII.GetBytes("language.dat"));writer.Write(4);writer.Write(target);writer.Write(0xdeadbeefu);
    }else if(target==-1){
     writer.Write(old,0,offset-20);writer.Write(old,offset+4,old.Length-offset-4);
    }else{
     writer.Write(old);ms.Position=offset;writer.Write(target);
    }
    writer.Flush();next=ms.ToArray();
   }
   int check=FindLanguage(next);
   if((check<0?-1:BitConverter.ToInt32(next,check))!=target)throw new IOException("语言校验失败。");
   Directory.CreateDirectory(work);
   if(exists){
    string copy=Path.Combine(work,"savedata.vfs.bak");File.Copy(file,copy);
    if(Digest(copy)!=Hash(old))throw new IOException("存档备份不一致。");
   }
   Directory.CreateDirectory(folder);
   string tmp=file+"."+Guid.NewGuid().ToString("N")+".tmp";
   try{
    File.WriteAllBytes(tmp,next);
    StopIfRunning();
    if(Digest(tmp)!=Hash(next)|| (exists && Digest(file)!=Hash(old)))throw new IOException("存档发生变化，请退出游戏并等云同步完成后重试。");
    if(exists)File.Replace(tmp,file,null);else File.Move(tmp,file);
    if(Digest(file)!=Hash(next))throw new IOException("存档回读失败，请检查备份。");
   }finally{if(File.Exists(tmp))File.Delete(tmp);}
  }
  if(undo){Directory.CreateDirectory(work);File.Move(state,Path.Combine(work,"previous-language.txt"));}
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
   if(hashes[i]!=original[i] && hashes[i]!=patched[i] && hashes[i]!=legacy[i] && hashes[i]!=prior[i] && hashes[i]!=lastBuild[i] && hashes[i]!=reviewBuild[i] && hashes[i]!=uiBuild[i] && hashes[i]!=clearBuild[i] && hashes[i]!=colorBuild[i] && !(i==0 && hashes[i]==contrastWad) && !(i==1 && hashes[i]=="dad73ce3104a1a1184e283a57c7b6bff4421508eded662eafc97fd031566ec73"))throw new Exception("版本不匹配，未修改文件。请检查 "+files[i]);
   if(hashes[i]!=target[i])changes++;
  }
  // All three UI versions share an executable. Match the pair before upgrading.
  bool uiWad=hashes[0]==clearBuild[0] || hashes[0]==contrastWad || hashes[0]==colorBuild[0];
  if(uiWad!=(hashes[1]==colorBuild[1]) || (hashes[0]==patched[0])!=(hashes[1]==patched[1]) || (!undo && changes==1))throw new Exception("文件版本混合，请先还原。");
  string backup=Path.Combine(dir,"HM2-ZH-backups");
  if(Directory.Exists(backup)&&(File.GetAttributes(backup)&FileAttributes.ReparsePoint)!=0)throw new Exception("备份目录不能是链接。");
  string stamp=DateTime.Now.ToString("yyyyMMdd-HHmmss-fff")+"-"+Guid.NewGuid().ToString("N").Substring(0,6);
  string work=Path.Combine(backup,stamp);
  if(changes==0){
   Language(backup,work,undo);
   Console.WriteLine(undo?"已经是原版。":"已设置简体中文，直接从 Steam 启动游戏即可。");return;
  }
  byte[][] result=new byte[2][];
  if(undo || hashes[0]!=original[0] || hashes[1]!=original[1]){
   if(!Directory.Exists(backup))throw new Exception("未找到备份，请使用 Steam 验证文件完整性。");
   foreach(string b in Directory.GetDirectories(backup)){
    if(!Game(b))continue;
    if(Digest(Path.Combine(b,files[0]))==original[0] && Digest(Path.Combine(b,files[1]))==original[1]){
     for(int i=0;i<2;i++)result[i]=File.ReadAllBytes(Path.Combine(b,files[i]));break;
    }
   }
   if(result[0]==null)throw new Exception("未找到匹配的原版备份，请使用 Steam 验证文件完整性。");
  }
  if(!undo){
   using(var data=new MemoryStream()){
    for(int k=0;k<4;k++){var part=File.ReadAllBytes(Path.Combine(here,"patch."+k.ToString("000")));data.Write(part,0,part.Length);}
    if(Hash(data.ToArray())!=payload)throw new Exception("补丁校验失败，请重新下载完整 ZIP。");
    data.Position=0;
    using(var reader=new BinaryReader(new GZipStream(data,CompressionMode.Decompress))){
     for(int i=0;i<2;i++)result[i]=Rebuild(reader,result[i]??File.ReadAllBytes(paths[i]),i==0?142579908:26086400);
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
   Language(backup,work,undo);
  }catch{
   for(int i=done-1;i>=0;i--){
    if(Digest(paths[i])==target[i])File.Copy(saved[i],paths[i],true);
    if(Digest(paths[i])!=hashes[i])Console.WriteLine("请检查并手动恢复 "+saved[i]);
   }
   throw;
  }
  Console.WriteLine(undo?"已还原原版。":"汉化安装完成，已自动设置简体中文。请从 Steam 启动游戏。");
 }
}
