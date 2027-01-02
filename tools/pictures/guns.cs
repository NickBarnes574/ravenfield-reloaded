using System;using System.Linq;using System.Collections.Generic;using System.IO;using RavenfieldController;
static class D{
 static uint[] P(string id){switch(id){case "gray":return new uint[]{0x6B7178,0x4C5057};case "tan":return new uint[]{0x8C7A5C,0x6E5E46};case "olive":return new uint[]{0x555C3C,0x434A30};default:return null;}}
 static uint[] Mg(string id){switch(id){case "black":return new uint[]{0x26282C};case "gray":return new uint[]{0x55575A};case "earth":return new uint[]{0x79634A};case "sand":return new uint[]{0xB49F7A};case "olive":return new uint[]{0x4B5337};default:return null;}}
 static readonly string[] MP={"metal","poly","tan2","tan","drab","sand","sand2","bakelite"};
 static string A;static Dictionary<string,GunModelFile> fs=new Dictionary<string,GunModelFile>();
 static GunModelFile F(string n){GunModelFile f;if(!fs.TryGetValue(n,out f))fs[n]=f=GunModelFile.Read(File.ReadAllBytes(A+"/"+n+".bin"));return f;}
 static void One(GunBuild b,GunPlace at){
  string paint=b[GunSlot.Paint];bool mag=at.Name.StartsWith("mag_")&&!b.Gun.OwnColors,shared=b.Gun.OwnColors&&!F(b.Gun.Model).Pieces.ContainsKey(at.Name);
  if(mag&&b[GunSlot.MagazineColor]!="gun")paint=b[GunSlot.MagazineColor];
  var file=b.Gun.Model;if(!F(file).Pieces.ContainsKey(at.Name)&&b.Gun.Also!=null)file=b.Gun.Also;if(!F(file).Pieces.ContainsKey(at.Name))file="attachments";
  if(!F(file).Pieces.ContainsKey(at.Name)){Console.Error.WriteLine("missing "+b.Gun.Id+" "+at.Name);return;}
  var gun=shared?GunSpec.M4:b.Gun;if(shared){paint="black";mag=false;}
  var c=P(paint);var g=F(!mag&&gun.OwnColors?gun.Model:"attachments");if(paint=="black"&&Array.IndexOf(gun.Mounts,GunSpec.OwnPaint)>=0)c=new uint[]{0x2B2E34,0x24262A};
  if(mag){var one=Mg(paint);if(one!=null)c=one;else if(paint=="own")c=null;}
  var painted=mag?MP:gun.Painted;var pal=new string[g.Rgb.Count];
  foreach(var kv in g.Colors){var r=g.Rgb[kv.Value];uint p=(uint)(r[0]<<16|r[1]<<8|r[2]);if(c!=null&&Array.IndexOf(painted,kv.Key)>=0)p=c[(kv.Key=="poly"||kv.Key=="tube2"||kv.Key=="sand"||kv.Key=="sand2")&&c.Length>1?1:0];pal[kv.Value]=p.ToString("X6");}
  var I=System.Globalization.CultureInfo.InvariantCulture;
  Console.WriteLine(string.Join("\t",new[]{b.Gun.Id,file,at.Name,at.X.ToString(I),at.Y.ToString(I),at.Z.ToString(I),at.Turn.ToString(I),string.Join(",",pal.Select(x=>x??"000000"))}));
 }
 static void Main(string[] a){A=a[0];var I=System.Globalization.CultureInfo.InvariantCulture;foreach(var g in GunSpec.All){var b=GunBuild.Parse(g.Plain,g);
  Console.WriteLine("#\t"+g.Id+"\t"+g.Name+"\t"+b.Front.ToString(I)+"\t"+b.Rear.ToString(I)+"\t"+b.Reach.ToString(I)+"\t"+g.Close+"\t"+b+"\t"+g.Prefab);
  foreach(var p in b.Pieces(true))One(b,p);One(b,new GunPlace{Name=b.Handle});One(b,new GunPlace{Name="mag_"+b[GunSlot.Magazine]});if(b.Launcher)One(b,b.SecondPlace("moving_"));One(b,new GunPlace{Name="muzzle_"+b[GunSlot.Muzzle],Z=b.Part(GunSlot.Barrel).Length});}}
}
