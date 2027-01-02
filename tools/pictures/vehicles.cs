using System;using System.Linq;using System.Globalization;using RavenfieldController;
static class V{ static string id; static P3 O=new P3();
 static void Q(string f,string n,P3 p,string r="0",string pane=""){var I=CultureInfo.InvariantCulture;Console.WriteLine(string.Join("\t",id,f,n,p.X.ToString(I),p.Y.ToString(I),p.Z.ToString(I),r,pane));}
 static P3 Back(VehicleSpec s,P3 p){return s.RoofTurn==0?p:new P3(2*s.Ring.X-p.X,p.Y,2*s.Ring.Z-p.Z);}   // a gun that looks over the stern
 static void Main(){var I=CultureInfo.InvariantCulture; foreach(var s in VehicleSpec.All){id=s.Id;var m=s.Model;Console.WriteLine("#\t"+s.Id+"\t"+s.Name+"\t"+s.Wide.ToString(I)+"\t"+s.Long.ToString(I));
  foreach(var n in new[]{"hull","grilles","cabin","spare","cover"})Q(m,n,O); if(s.Extras!=null)foreach(var n in s.Extras)Q(m,n,O);
  for(int i=0;i<12;i++)Q(m,"glass"+i,O,"0","pane");
  if(s.Rear!=null)for(int i=0;i<s.Rear.Length;i++)Q(m,"rear"+i,s.Rear[i]);
  if(s.Heli==null){var top=new P3(s.Ring.X,0,s.Ring.Z); string back=s.RoofTurn!=0?"yaw:"+s.RoofTurn.ToString(I):"0"; foreach(var n in new[]{"turret","panel0","panel1","arms"})Q(m,n,top,back);if(s.Radar)Q(m,"radar",top+s.RadarAt);if(s.SightAxis.Y>0f)Q(m,"sight",s.SightAxis);Q(m,"port",top,"0","pane");string up=s.Rockets?"tip:28":"0";Q(m,"mantlet",s.Trunnion,up);if(s.Rockets)foreach(var t in s.Tubes){double a=28*Math.PI/180;Q(m,"rocket",s.Trunnion+new P3(t.X,t.Y*(float)Math.Cos(a),-t.Y*(float)Math.Sin(a)),up);}Q(m,"barrel",s.Trunnion);if(s.Missile!=null)Q(m,"launcher",top+s.Missile.At);
   Q(m,"hatch",s.Hatch);
   if(s.Wheels!=null&&s.Axles==null)foreach(var sd in new[]{-1,1}){float x=sd*s.TrackX;for(int i=0;i<s.Skirts;i++)Q(m,"skirt"+(sd<0?"L":"R")+i,O);Q(m,"track0",new P3(x,0,0));foreach(var z in s.Wheels)Q(m,"wheel",new P3(x,s.WheelY,z));Q(m,"idler",new P3(x,s.IdlerY,s.IdlerZ));Q(m,"sprocket",new P3(x,s.SprocketY,s.SprocketZ));}
   if(s.Bike!=null){var b=s.Bike;foreach(var n in b.Pieces)Q(m,n,O);Q(m,"bars",s.Bars);for(int i=0;i<b.At.Length;i++)Q(m,"wheel"+(i==0?"F":i==1?"R":"S"),b.At[i]);}
   else if(s.Axles!=null){bool sled=s.Id=="titan"||s.Id=="a1";for(int i=0;i<s.Axles.Length*2;i++){string d=i<s.Axles.Length?"L":"R";if(sled){if(i%s.Axles.Length==0)Q(m,"ski"+d,s.WheelAt(i));}else if(s.Tracked){var p=new P3(s.Tracks[i].X,s.PivotY,s.Tracks[i].Z);if(i<s.Axles.Length)Q(m,"axle"+i,new P3(0,0,s.Axles[i]));Q(m,"pod",p,i<s.Axles.Length?"yaw:180":"0");Q(m,"sprocket",p);Q(m,"track0",p);}else{Q(m,"wheel"+d,s.WheelAt(i));Q(m,"hub"+d,s.WheelAt(i));}}if(sled){Q(m,"track0",O);Q(m,"bars",s.Bars);}else Q(m,"steer",s.Steering);}
   if(s.Boat){for(int i=0;i<s.Chambers;i++)Q(m,"tube"+i,O);Q(m,"steer",s.Steering);}
   foreach(var g in s.SideGuns){string a="yaw:"+g.Turn.ToString(I);Q(m,g.Mount,g.At,a);Q(m,g.Piece,g.At,a);}
   if(s.RoofGunMount!=null){var g=MountSpec.All.First(x=>x.Id==s.RoofGunMount);foreach(var n in new[]{"gun","cradle","barrel","handle","can","belt0","head"})Q(g.Model,n,Back(s,s.RoofGun),back);Q(g.Model,"cover",Back(s,s.RoofGun+new P3(0,g.HingeY,g.HingeZ)),back);}
  }else{var h=s.Heli;Q(m,"rotorhead",h.Hub,"spin");Q(m,"blades",h.Hub,"spin");string ax="tail:"+h.TailAxis.X.ToString(I)+","+h.TailAxis.Y.ToString(I)+","+h.TailAxis.Z.ToString(I);Q(m,"tailhead",h.TailHub,ax);Q(m,"tailblades",h.TailHub,ax);
   foreach(var g in h.DoorGuns)Q(m,g.Piece,g.At,"yaw:"+g.Turn.ToString(I)); if(h.NoseGun!=null){Q(m,"gunT",h.NoseGun.Turns);Q(m,"gunN",h.NoseGun.At);Q(m,"sightN",h.NoseGun.Sight);} if(h.Missiles!=null)foreach(var p in h.Missiles.At)Q(m,"missile",p);}
 }}}
