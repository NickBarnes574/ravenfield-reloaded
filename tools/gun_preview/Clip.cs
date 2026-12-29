// Writes gun shots as triangles per frame: Clip.exe <out dir>. The same model code the game uses; see clips.py for the pictures.
using System;using System.IO;using System.Collections.Generic;using RavenfieldController;
static class Clip{
const int Fps=30;const float S=1f/Fps;
sealed class Scene{public string N;public GunFlash K;public float Len,Y;public float[] At;public int Pellets=1;public float Speed=300,TrLen=3f,TrWide=.018f;public Ramp Tr=Ramp.Ember;public float Every=1;}
static float[] Burst(float a,int n,float gap){var l=new float[n];for(int i=0;i<n;i++)l[i]=a+i*gap;return l;}
static float[] Join(params float[][] x){var l=new List<float>();foreach(var y in x)l.AddRange(y);return l.ToArray();}
static void Main(string[] a){var all=new[]{
new Scene{N="rifle",K=GunFlash.Rifle,Len=4.2f,Y=1.5f,At=Join(new[]{.3f,.8f,1.2f},Burst(1.9f,14,.1f))},
new Scene{N="silenced",K=GunFlash.Silenced,Len=3.2f,Y=1.5f,At=Join(new[]{.3f,.9f},Burst(1.5f,8,.1f))},
new Scene{N="pistol",K=GunFlash.Pistol,Len=2.4f,Y=1.5f,At=new[]{.3f,.7f,1.0f,1.3f,1.6f}},
new Scene{N="mg",K=GunFlash.MachineGun,Len=3f,Y=1.5f,At=Burst(.3f,22,.09f)},
new Scene{N="shotgun",K=GunFlash.Shotgun,Len=3f,Y=1.5f,At=new[]{.3f,1.3f,2.2f},Pellets=8,TrLen=1.2f,TrWide=.012f},
new Scene{N="sniper",K=GunFlash.Sniper,Len=2.6f,Y=1.5f,At=new[]{.3f,1.6f}},
new Scene{N="launcher",K=GunFlash.Launcher,Len=2.8f,Y=1.5f,At=new[]{.3f,1.7f},Speed=60,TrLen=.12f,TrWide=.05f,Tr=Ramp.Debris},
new Scene{N="rpg",K=GunFlash.Rocket,Len=2.6f,Y=1.55f,At=new[]{.4f},Speed=70,TrLen=.6f,TrWide=.09f,Tr=Ramp.Debris},
new Scene{N="tank",K=GunFlash.Cannon,Len=3.2f,Y=2f,At=new[]{.4f},Speed=400,TrLen=5f,TrWide=.09f}};
Directory.CreateDirectory(a[0]);var lumps=new[]{FxMesh.Lump(1),FxMesh.Lump(2),FxMesh.Lump(3),FxMesh.Lump(4)};
foreach(var s in all){var gas=new GasSim(800,5);var dust=new FxSim(300,3);var r=new Random(11);var o=new float[5];var shots=new List<float[]>();int next=0;float flashTill=-1,last=-9;int var=0;float size=1;bool rear=false;
 for(int f=0;f*S<s.Len;f++){float t=f*S;gas.Step(S);dust.Step(S);
  while(next<s.At.Length&&s.At[next]<=t){var up=new V3(0,1,0);var m=new V3(0,s.Y,0);GunFxModel.Gas(gas,s.K,m,new V3(0,0,1),up);
   if(s.K==GunFlash.Rocket){GunFxModel.Gas(gas,GunFlash.Backblast,new V3(0,s.Y,-1.1f),new V3(0,0,-1),up);GunFxModel.Dust(dust,GunFlash.Backblast,0,0,-1.1f,0,-1);rear=true;}
   if(s.K==GunFlash.Cannon)GunFxModel.Dust(dust,s.K,0,0,0,0,1);
   if(r.NextDouble()<GunFxModel.Chance(s.K,t-last)||s.At.Length==1){flashTill=t+GunFxModel.Life(s.K==GunFlash.Rocket?GunFlash.Backblast:s.K);var=r.Next(4);size=.6f+.5f*(float)r.NextDouble();}
   for(int i=0;i<s.Pellets;i++){double A=r.NextDouble()*6.28,w=s.Pellets>1?.03*Math.Sqrt(r.NextDouble()):.003;shots.Add(new[]{t,(float)(Math.Cos(A)*w),(float)(Math.Sin(A)*w),GunFxModel.IsTracer(s.K,next)||s.Speed<100?1:0});}
   last=t;next++;gas.Step(.012f);dust.Step(.012f);}
  using(var w=new BinaryWriter(File.Create(a[0]+"/"+s.N+"_"+f.ToString("000")+".bin"))){
   if(t<flashTill-.001f){Put(w,GunFxModel.Flash(s.K,var),size,size,new V3(0,s.Y,0),0,0,1,o);if(rear)Put(w,GunFxModel.Flash(GunFlash.Backblast,var),size,size,new V3(0,s.Y,-1.1f),0,0,-1,o);}
   foreach(var q in shots){float z=(t-q[0]+.004f)*s.Speed;if(z>260)continue;var len=Math.Min(s.TrLen,z);bool hot=q[3]>0;if(!hot)len*=.4f;Put(w,GunFxModel.Tracer(hot?s.Tr:Ramp.White,.45f),s.TrWide*(hot?1:.6f),len,new V3(q[1]*z,s.Y+q[2]*z,z),q[1],q[2],1,o,hot?1:.22f);}
   for(int i=0;i<gas.Count;i++){var p=gas.P[i];GasSim.LookAt(ref gas.P[i],o);Lump(w,lumps[p.Mesh],GasSim.SizeAt(ref gas.P[i]),p.At,p.Turn,p.Tilt,o,false,Ramp.White,0);}
   for(int i=0;i<dust.Count;i++){var p=dust.P[i];float z=FxSim.SizeAt(ref dust.P[i]);if(z>.004f)Lump(w,lumps[p.Seed%4],z,new V3(p.X,p.Y,p.Z),p.Turn,p.Tilt,o,true,p.Ramp,p.Step);}
  }}}}
static void Put(BinaryWriter w,GunMesh m,float wide,float len,V3 at,float dx,float dy,float dz,float[] o,float alpha=1){for(int f=0;f<m.Faces;f++){for(int k=0;k<3;k++){var v=m.V[f*3+k];w.Write(at.X+v.X*wide+v.Z*len*dx);w.Write(at.Y+v.Y*wide+v.Z*len*dy);w.Write(at.Z+v.Z*len*dz);}int t=m.Tile[f];FxPaint.At((Ramp)(t/FxPaint.Steps),(t%FxPaint.Steps+.5f)/FxPaint.Steps,m.Tone[f],.8f,o);o[4]=alpha;if(alpha<1){o[0]=.9f;o[1]=.86f;o[2]=.75f;}for(int k=0;k<5;k++)w.Write(o[k]);}}
static void Lump(BinaryWriter w,FxMesh m,float s,V3 at,float turn,float tilt,float[] o,bool paint,Ramp ramp,float step){double a=turn/57.2958,b=tilt/57.2958;
 for(int f=0;f<m.Faces;f++){for(int k=0;k<3;k++){var v=m.V[f*3+k];double y=v.Y*Math.Cos(b)-v.Z*Math.Sin(b),z=v.Y*Math.Sin(b)+v.Z*Math.Cos(b);w.Write((float)(at.X+s*(v.X*Math.Cos(a)+z*Math.Sin(a))));w.Write((float)(at.Y+s*y));w.Write((float)(at.Z+s*(z*Math.Cos(a)-v.X*Math.Sin(a))));}
  if(paint){FxPaint.At(ramp,step,m.U[f],m.Down[f],o);o[4]=1;}for(int k=0;k<5;k++)w.Write(o[k]);}}
}
