namespace TCSteel.AutoViews {
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
public sealed class V {
 public double X,Y,Z; public V(double x,double y,double z){X=x;Y=y;Z=z;}
 public static V Lerp(V a,V b,double t){return new V(a.X+(b.X-a.X)*t,a.Y+(b.Y-a.Y)*t,a.Z+(b.Z-a.Z)*t);}
}
public sealed class Edge {public V A,B;public Edge(V a,V b){A=a;B=b;}}
public sealed class Shape {public string Meta;public List<Edge> Edges=new List<Edge>();}
public sealed class Hole {public V P,Axis,SlotAxis;public string Meta;}
public sealed class Cut {public double Station,Depth;public int Direction=1;public string Signature,Reason;}
public static class Rules {
 // Quantization is deliberately fine. Never merge mirrored or rotated sections.
 public static string Q(double x){return Math.Round(x,3,MidpointRounding.AwayFromZero).ToString("F3",CultureInfo.InvariantCulture);}
 public static string Point(V p,double station){return Q(p.X-station)+","+Q(p.Y)+","+Q(p.Z);}
 public static string Axis(V a){if(a==null)return "";double l=Math.Sqrt(a.X*a.X+a.Y*a.Y+a.Z*a.Z);if(l<1e-10)return "";double sign=Math.Abs(a.X)>1e-8?Math.Sign(a.X):Math.Abs(a.Y)>1e-8?Math.Sign(a.Y):Math.Sign(a.Z);return Point(new V(sign*a.X/l,sign*a.Y/l,sign*a.Z/l),0);}
 public static bool Clip(Edge e,double lo,double hi,out Edge c){
  c=null;double dx=e.B.X-e.A.X,t0=0,t1=1;
  if(Math.Abs(dx)<1e-10){if(e.A.X<lo||e.A.X>hi)return false;}
  else {double a=(lo-e.A.X)/dx,b=(hi-e.A.X)/dx;t0=Math.Max(0,Math.Min(a,b));t1=Math.Min(1,Math.Max(a,b));if(t0>t1)return false;}
  c=new Edge(V.Lerp(e.A,e.B,t0),V.Lerp(e.A,e.B,t1));return true;
 }
 public static bool ClipBox(Edge e,V min,V max,out Edge result){double lo=0,hi=1;var a=new[]{e.A.X,e.A.Y,e.A.Z};var b=new[]{e.B.X,e.B.Y,e.B.Z};var mn=new[]{min.X,min.Y,min.Z};var mx=new[]{max.X,max.Y,max.Z};result=null;for(int i=0;i<3;i++){double d=b[i]-a[i];if(Math.Abs(d)<1e-10){if(a[i]<mn[i]||a[i]>mx[i])return false;}else{double p=(mn[i]-a[i])/d,q=(mx[i]-a[i])/d;lo=Math.Max(lo,Math.Min(p,q));hi=Math.Min(hi,Math.Max(p,q));if(lo>hi)return false;}}result=new Edge(V.Lerp(e.A,e.B,lo),V.Lerp(e.A,e.B,hi));return true;}
 public static string Hash(string s){using(var sha=SHA256.Create())return BitConverter.ToString(sha.ComputeHash(Encoding.UTF8.GetBytes(s))).Replace("-","");}
 public static string Signature(IEnumerable<Shape> shapes,IEnumerable<Hole> holes,double station,double depth){
  var parts=new List<string>();
  foreach(var s in shapes){var lines=new HashSet<string>();foreach(var e in s.Edges){Edge c;if(!Clip(e,station-depth,station+depth,out c))continue;string a=Point(c.A,station),b=Point(c.B,station);lines.Add(String.CompareOrdinal(a,b)<0?a+":"+b:b+":"+a);}
   if(lines.Count>0)parts.Add(s.Meta+"["+String.Join(";",lines.OrderBy(x=>x))+ "]");}
  parts.Sort(StringComparer.Ordinal);
  var hs=holes.Where(h=>Math.Abs(h.P.X-station)<=depth).Select(h=>h.Meta+"@"+Point(h.P,station)+"@"+Axis(h.Axis)+"@"+Axis(h.SlotAxis)).OrderBy(x=>x,StringComparer.Ordinal);
  return Hash(String.Join("|",parts)+"#"+String.Join("|",hs)+"#"+Q(depth));
 }
 public static List<double> Stations(IEnumerable<double> candidates,double min,double max){var r=new List<double>();foreach(double x in candidates.OrderBy(x=>x)){if(x<min||x>max)continue;if(r.Count==0||x-r[r.Count-1]>.01)r.Add(x);}return r;}
 public static List<List<Cut>> Group(IEnumerable<Cut> cuts){return cuts.GroupBy(c=>c.Signature).Select(g=>g.ToList()).ToList();}
 public static string SectionSignature(IEnumerable<Shape> shapes,IEnumerable<Hole> holes,Cut c){
  var ss=shapes.Select(s=>new Shape{Meta=s.Meta,Edges=s.Edges.Select(e=>new Edge(new V(c.Direction*(e.A.X-c.Station),e.A.Y,c.Direction*e.A.Z),new V(c.Direction*(e.B.X-c.Station),e.B.Y,c.Direction*e.B.Z))).ToList()});
  Func<V,V> rotate=a=>a==null?null:new V(c.Direction*a.X,a.Y,c.Direction*a.Z);
  var hh=holes.Select(h=>new Hole{Meta=h.Meta,P=new V(c.Direction*(h.P.X-c.Station),h.P.Y,c.Direction*h.P.Z),Axis=rotate(h.Axis),SlotAxis=rotate(h.SlotAxis)});
  return Signature(ss,hh,c.Depth/2,c.Depth/2);
 }
}
}
