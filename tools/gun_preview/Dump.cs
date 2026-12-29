using System;using System.IO;using System.Globalization;using RavenfieldController;
static class D{static void Main(){var C=CultureInfo.InvariantCulture;var o=new float[4];
using(var w=new StreamWriter("/tmp/gun/m.txt")){foreach(GunFlash k in Enum.GetValues(typeof(GunFlash)))for(int v=0;v<4;v++){var m=GunFxModel.Flash(k,v);P(w,(int)k*4+v,m,C,o);}
P(w,100,GunFxModel.Tracer(Ramp.Ember,.45f),C,o);P(w,101,GunFxModel.Tracer(Ramp.Red,.3f),C,o);P(w,102,GunFxModel.Tracer(Ramp.Green,.3f),C,o);}}
static void P(StreamWriter w,int id,GunMesh m,CultureInfo C,float[] o){for(int f=0;f<m.Faces;f++){int t=m.Tile[f];FxPaint.At((Ramp)(t/FxPaint.Steps),(t%FxPaint.Steps+.5f)/FxPaint.Steps,m.Tone[f],.8f,o);w.Write(id);for(int k=0;k<3;k++){var v=m.V[f*3+k];w.Write(string.Format(C," {0} {1} {2}",v.X,v.Y,v.Z));}w.WriteLine(string.Format(C," {0} {1} {2} {3}",o[0],o[1],o[2],o[3]));}Console.WriteLine(id+" faces "+m.Faces+" reach "+m.Reach);}}
