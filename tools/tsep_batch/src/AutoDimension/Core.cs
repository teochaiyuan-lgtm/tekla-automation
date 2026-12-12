namespace TCSteel.AutoDimension {
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;

public sealed class DrawingBatchTask {public int Index;public string Label;}
public sealed class DrawingBatchResult {public string Label,Status,Message;public int Created;}
public sealed class DrawingBatchAbort:Exception {public DrawingBatchAbort(string message):base(message){}}
public static class DrawingBatchQueue {
 public static List<DrawingBatchResult> Run(List<DrawingBatchTask> tasks,Func<DrawingBatchTask,DrawingBatchResult> execute,Func<bool> cancel,bool continueOnError,Action<int,DrawingBatchResult> progress){
  var result=new List<DrawingBatchResult>();bool stopped=false;
  foreach(var task in tasks){DrawingBatchResult row;
   if(stopped||cancel())row=new DrawingBatchResult{Label=task.Label,Status="Not run",Message=stopped?"Batch stopped after an error.":"Stopped by user before this drawing."};
   else try{row=execute(task);}catch(DrawingBatchAbort ex){row=new DrawingBatchResult{Label=task.Label,Status="Failed",Message=ex.Message};stopped=true;}catch(Exception ex){row=new DrawingBatchResult{Label=task.Label,Status="Failed",Message=ex.Message};if(!continueOnError)stopped=true;}
   result.Add(row);if(progress!=null)progress(result.Count,row);
  }return result;
 }
}

public sealed class P2 {
 public double X,Y;
 public P2(double x,double y){X=x;Y=y;}
 public double Dot(P2 b){return X*b.X+Y*b.Y;}
 public P2 Plus(P2 b){return new P2(X+b.X,Y+b.Y);}
 public P2 Times(double a){return new P2(X*a,Y*a);}
 public P2 Unit(){double n=Math.Sqrt(X*X+Y*Y);if(n<1e-9)throw new Exception("Degenerate dimension axis.");return Times(1/n);}
}
public sealed class DimPlan {
 public string Rule,Source;
 public List<P2> Points=new List<P2>();
 public P2 Axis,Up;
 public double Distance;
 public double FontPaper=2.5;
 public bool Local,Mixed;
 public bool Auxiliary;
 public bool ThicknessOnly;
 public bool SuppressPlateSideMarks;
 public bool OrderedLane;
 public double DatumLevel=double.NaN;
 public double PlacementStation=double.NaN;
 public List<P2> LayoutOutline;
 public string Signature(){return Geometry.Signature(Points,Axis)+"/side="+Math.Round(Up.X,6)+","+Math.Round(Up.Y,6)+(Local?"@"+Geometry.AnchorKey(Points):"");}
}
public sealed class FrameFeature {
 public string Id;public bool Main,EdgeU=true,EdgeV=true,HoleU=true,HoleV=true;
 public int EdgeMode=3;public double PlateThickness;
 public P2 SideLongPoint;public bool CrossViewHoleU;
 public List<P2> Outline=new List<P2>(),Holes=new List<P2>();
}
// A wall frame has two long rails. Its main model part may be either rail;
// attachment ownership must therefore come from the frame, not the main part centre.
public static class WallFrameLayout {
 sealed class Item {
  public FrameFeature F;public double L,R,B,T;public int Side;
  public List<P2> Points {get{return F.Outline;}}
 }
 static P2 At(double a,double b,P2 u,P2 v){return u.Times(a).Plus(v.Times(b));}
 static List<List<Item>> Connected(List<Item> items){
  var pending=items.OrderBy(p=>p.L).ToList();var groups=new List<List<Item>>();
  while(pending.Count>0){var group=new List<Item>{pending[0]};pending.RemoveAt(0);bool changed=true;
   while(changed){changed=false;foreach(var p in pending.ToList())if(group.Any(q=>p.Side==q.Side&&p.L<=q.R+Geometry.Epsilon&&p.R>=q.L-Geometry.Epsilon&&p.B<=q.T+Geometry.Epsilon&&p.T>=q.B-Geometry.Epsilon)){group.Add(p);pending.Remove(p);changed=true;}}
   groups.Add(group);
  }return groups;
 }
 public static List<DimPlan> Build(List<FrameFeature> features,P2 u,P2 v,double scale,int method,int datum,int verticalDatum){
  var items=features.Where(p=>p.Outline.Count>1).Select(f=>new Item{F=f,L=f.Outline.Min(p=>p.Dot(u)),R=f.Outline.Max(p=>p.Dot(u)),B=f.Outline.Min(p=>p.Dot(v)),T=f.Outline.Max(p=>p.Dot(v))}).ToList();
  var main=items.FirstOrDefault(p=>p.F.Main);if(main==null)return null;
  double width=main.R-main.L;
  var rails=items.Where(p=>p.R-p.L>=.7*width&&p.R-p.L>5*(p.T-p.B)).OrderBy(p=>(p.B+p.T)/2).ToList();
  if(rails.Count<2)return null;var bottom=rails.First();var top=rails.Last();
  if(top.B-bottom.T<3*Math.Max(top.T-top.B,bottom.T-bottom.B))return null;
  double middle=(bottom.T+top.B)/2;
  foreach(var p in items)p.Side=(p.B+p.T)/2>=middle?0:1;
  var result=new List<DimPlan>();var stations=new[]{new List<P2>(),new List<P2>()};
  var inserts=new List<Item>();
  Action<string,string,List<P2>,P2,P2,List<P2>,bool> local=(rule,id,pts,axis,up,outline,thickness)=>{
   pts=Geometry.Unique(pts,axis);if(pts.Count<2)return;
   result.Add(new DimPlan{Rule=rule,Source=id,Axis=axis,Up=up,Points=pts,Local=true,Auxiliary=axis.Dot(u)>.999999,LayoutOutline=outline,ThicknessOnly=thickness,DatumLevel=axis.Dot(v)>.999999?pts.Last().Dot(v):double.NaN});
  };
  foreach(var p in items.Where(p=>p!=top&&p!=bottom)){
   var f=p.F;var rail=p.Side==0?top:bottom;
   double low=rail.B,high=rail.T;
   bool upright=p.B<=bottom.T+Geometry.Epsilon&&p.T>=top.B-Geometry.Epsilon;
   bool interior=p.B>bottom.T+Geometry.Epsilon&&p.T<top.B-Geometry.Epsilon;
   bool inset=p.B>=low-Geometry.Epsilon&&p.T<=high+Geometry.Epsilon;
   bool thickness=f.PlateThickness>0&&Math.Abs((p.R-p.L)-f.PlateThickness)<.1;
   int mode=f.EdgeMode;bool auto=mode==3;bool edges=mode!=4&&(!auto||f.Holes.Count==0);
   if(thickness&&edges&&f.EdgeU){
    double y=p.Side==0?p.T:p.B;var pts=new List<P2>{At(p.L,y,u,v),At(p.R,y,u,v)};
    local("Plate thickness",f.Id,pts,u,p.Side==0?v:v.Times(-1),pts,true);
   }
   if(f.Holes.Count>0){
    // Each end of a through-frame host belongs to its own rail. A normal
    // attachment keeps only its two extreme hole stations on its own side.
    foreach(int side in new[]{0,1}){
     var hp=upright?f.Holes.Where(q=>side==0?q.Dot(v)>=middle:q.Dot(v)<middle).ToList():p.Side==side?f.Holes:new List<P2>();
     if(hp.Count==0)continue;if(f.HoleU)stations[side].AddRange(Geometry.Extremes(hp,u));
     if(f.HoleV){var rr=side==0?top:bottom;var targets=Geometry.Extremes(hp,v);double a=targets.Min(q=>q.Dot(v)),b=targets.Max(q=>q.Dot(v));double zero=verticalDatum==1?(rr.B+rr.T)/2:verticalDatum==2?rr.T:verticalDatum==3?rr.B:a>=rr.T-Geometry.Epsilon?rr.T:b<=rr.B+Geometry.Epsilon?rr.B:rr.T;
      double x=targets.Average(q=>q.Dot(u));targets.Add(At(x,zero,u,v));
      local("Wall frame local holes",f.Id,targets,v,p.Side==0&&a>rr.T?u:u.Times(-1),p.Points,false);
     }
    }
   }
   if(!edges)continue;
   if(auto&&f.SideLongPoint!=null){
    if(f.EdgeU&&!f.CrossViewHoleU)stations[p.Side].Add(At(p.L,f.SideLongPoint.Dot(v),u,v));
    if(f.EdgeV){double zero=verticalDatum==1?(rail.B+rail.T)/2:verticalDatum==3?rail.B:rail.T;local("Plate side long edge",f.Id,new List<P2>{f.SideLongPoint,At(f.SideLongPoint.Dot(u),zero,u,v)},v,u.Times(-1),p.Points,false);}continue;
   }
   if(upright){
    // Rail spacing already determines upright height. Locate its physical
    // edge once on the upper chain instead of repeating the same height.
    if(f.EdgeU){double x=auto||mode==1?p.R:p.L;stations[0].Add(At(x,top.B,u,v));if(mode==2)stations[0].Add(At(p.R,top.B,u,v));}
    if(!auto&&f.EdgeV)local("Wall frame upright",f.Id,Geometry.Extremes(p.Points,v),v,u.Times(-1),p.Points,false);
   }else if(interior){
    // Interior rails/plates locate from the upper rail's outside edge.
    // Their widths stay local instead of adding unrelated upper/lower stations.
    if(f.EdgeV&&!thickness)local("Wall frame interior location",f.Id,new List<P2>{At(p.L,p.T,u,v),At(p.L,top.T,u,v)},v,u.Times(-1),p.Points,false);
    bool atEnd=Math.Abs(p.L-top.L)<.1||Math.Abs(p.R-top.R)<.1;
    if(f.EdgeU&&!thickness&&atEnd)local("Wall frame interior width",f.Id,Geometry.Extremes(p.Points,u),u,v,p.Points,false);
   }else if(inset&&auto){inserts.Add(p);
   }else if(!thickness){
    if(f.EdgeU){var ex=Geometry.Extremes(p.Points,u);stations[p.Side].Add(ex[mode==1?ex.Count-1:0]);if(mode==2&&ex.Count>1)stations[p.Side].Add(ex.Last());}
    if(f.EdgeV){double target=p.Side==0?p.T:p.B;double zero=p.Side==0?rail.T:rail.B;
     local("Wall frame local edge",f.Id,new List<P2>{At(p.L,target,u,v),At(p.L,zero,u,v)},v,u.Times(-1),p.Points,false);
    }
   }
  }
  var groups=Connected(inserts);
  foreach(var group in groups){
   var sample=group[0];double l=group.Min(p=>p.L),r=group.Max(p=>p.R);double y=sample.Side==0?group.Max(p=>p.T):group.Min(p=>p.B);
   if(group.Any(p=>p.F.EdgeU)){stations[sample.Side].Add(At(l,y,u,v));if(group.Count>1||r-l>3*group.Max(p=>p.T-p.B))stations[sample.Side].Add(At(r,y,u,v));}
  }
  // One shared rail/insert depth chain defines this frame relationship.
  // This does not collapse separate hole or interior-member location dimensions.
  var pair=groups.Where(g=>g[0].Side==0&&g.Any(p=>p.F.EdgeV)).SelectMany(a=>groups.Where(g=>g[0].Side==1&&g.Any(p=>p.F.EdgeV)&&g.Min(p=>p.L)<=a.Max(p=>p.R)&&g.Max(p=>p.R)>=a.Min(p=>p.L)).Select(b=>new{A=a,B=b})).OrderBy(g=>g.A.Min(p=>p.L)).FirstOrDefault();
  if(pair!=null){double x=Math.Max(pair.A.Min(p=>p.L),pair.B.Min(p=>p.L));var pts=new List<P2>{At(x,bottom.B,u,v),At(x,top.T,u,v)};foreach(var p in pair.A.Concat(pair.B)){pts.Add(At(x,p.B,u,v));pts.Add(At(x,p.T,u,v));}
   local("Wall frame shared rail depth",string.Join(" + ",pair.A.Concat(pair.B).Select(p=>p.F.Id)),pts,v,u.Times(-1),new List<P2>{At(x,bottom.B,u,v),At(x,top.T,u,v)},false);
  }else if(items.Any(p=>p.F.EdgeV&&p.F.EdgeMode!=4)){
   double x=Math.Min(top.L,bottom.L);local("Wall frame rail spacing","upper + lower rail",new List<P2>{At(x,bottom.B,u,v),At(x,bottom.T,u,v),At(x,top.B,u,v),At(x,top.T,u,v)},v,u.Times(-1),new List<P2>{At(x,bottom.B,u,v),At(x,top.T,u,v)},false);
  }
  for(int side=0;side<2;side++){
   if(stations[side].Count==0)continue;var rail=side==0?top:bottom;var region=items.Where(p=>p.Side==side||p==rail).SelectMany(p=>p.Points).ToList();
   var reference=datum==2?region:main.Points;var ends=Geometry.Extremes(reference,u).Select(e=>reference.Where(q=>Math.Abs(q.Dot(u)-e.Dot(u))<Geometry.Epsilon).OrderBy(q=>side==0?-q.Dot(v):q.Dot(v)).First()).ToList();stations[side].AddRange(ends);
   // Prefer the outermost witness position on this side when stations coincide.
   var points=stations[side].GroupBy(p=>Math.Round(p.Dot(u),2)).Select(g=>side==0?g.OrderByDescending(p=>p.Dot(v)).First():g.OrderBy(p=>p.Dot(v)).First()).ToList();
   foreach(var plan in Geometry.Plan("Wall frame horizontal",side==0?"upper attachments":"lower attachments",points,u,method==1,datum==1,side==0?1:-1,datum==1?ends.Last():ends.First())){
    plan.Mixed=method==2;result.AddRange(Geometry.RelieveDenseHorizontal(plan,scale,7));
   }
  }
  return result;
 }
}
public sealed class SectionFeature {
 public string Id;public double PlateThickness;public List<P2> XHoles,YHoles;public List<P2> Outline=new List<P2>(),Holes=new List<P2>();public bool EdgeX=true,EdgeY=true,HoleX=true,HoleY=true;public int EdgeMode=3;
}
public static class SectionLayout {
 sealed class Connection {public SectionFeature Host;public double B,T,C;public List<SectionFeature> Features=new List<SectionFeature>();}
 static List<DimPlan> AlignedConnections(List<P2> main,List<SectionFeature> features,double scale,double clearance,double gap){
  double l=main.Min(p=>p.X),r=main.Max(p=>p.X),b=main.Min(p=>p.Y),t=main.Max(p=>p.Y),cx=(l+r)/2,cy=(b+t)/2,h=t-b;if(h<=Geometry.Epsilon)return null;
  var hosts=features.Where(f=>f.PlateThickness==0&&f.Outline.Count>1&&Math.Abs(f.Outline.Min(p=>p.X)-l)<.1&&Math.Abs(f.Outline.Max(p=>p.X)-r)<.1&&Math.Abs(f.Outline.Max(p=>p.Y)-f.Outline.Min(p=>p.Y)-h)<.1).Select(f=>new Connection{Host=f,B=f.Outline.Min(p=>p.Y),T=f.Outline.Max(p=>p.Y),C=(f.Outline.Min(p=>p.Y)+f.Outline.Max(p=>p.Y))/2}).OrderBy(c=>c.C).ToList();
  hosts=hosts.GroupBy(c=>Math.Round(c.C,2)).Select(g=>g.First()).ToList();if(hosts.Count<2||hosts.Last().B-hosts.First().T<2*h)return null;
  foreach(var f in features.Where(f=>f.Outline.Count>1&&!hosts.Any(c=>c.Host==f))){double fb=f.Outline.Min(p=>p.Y),ft=f.Outline.Max(p=>p.Y);if(ft-fb>3*h){if(f.Holes.Count==0&&f.Outline.Min(p=>p.X)>=l-Geometry.Epsilon&&f.Outline.Max(p=>p.X)<=r+Geometry.Epsilon)continue;return null;}var host=hosts.OrderBy(c=>Math.Abs((fb+ft)/2-c.C)).First();if(fb<=host.T+Geometry.Epsilon&&ft>=host.B-Geometry.Epsilon)host.Features.Add(f);else return null;}
  // This rule is for repeated end-plate connections along a frame section.
  // Keep ordinary single connections and cross sections on the existing path.
  if(hosts.Any(c=>!c.Features.Any(f=>(f.HoleX&&(f.XHoles??f.Holes).Count>0)||(f.HoleY&&(f.YHoles??f.Holes).Count>0))))return null;
  var result=new List<DimPlan>();var vertical=new[]{new List<P2>(),new List<P2>()};var repeated=new HashSet<string>();
  foreach(var host in hosts){var horizontal=new List<P2>();var region=new List<P2>(host.Host.Outline);
   foreach(var f in host.Features){double fl=f.Outline.Min(p=>p.X),fr=f.Outline.Max(p=>p.X),fb=f.Outline.Min(p=>p.Y),ft=f.Outline.Max(p=>p.Y);int side=(fl+fr)/2<cx?0:1;var hx=f.XHoles??f.Holes;var hy=f.YHoles??f.Holes;bool pierced=f.Holes.Count>0;
    if(pierced){if(f.HoleX&&hx.Count>0){horizontal.AddRange(Geometry.Extremes(hx,new P2(1,0)));region.AddRange(f.Outline);}if(f.HoleY&&hy.Count>0)vertical[side].AddRange(Geometry.Extremes(hy,new P2(0,1)));continue;}
    if(f.EdgeMode==4||fl>=l-Geometry.Epsilon&&fr<=r+Geometry.Epsilon)continue;
    bool thin=Math.Min(fr-fl,ft-fb)<.08*Math.Max(fr-fl,ft-fb);if(thin)continue;
    var low=f.Outline.OrderBy(p=>p.Y).ThenBy(p=>side==0?p.X:-p.X).First();if(f.EdgeY)vertical[side].Add(low);
    string key=side+"/"+Math.Round(fl,2)+"/"+Math.Round(fr,2)+"/"+Math.Round(fb-host.C,2)+"/"+Math.Round(ft-host.C,2);
    if(f.EdgeX&&repeated.Add(key)){horizontal.Add(f.Outline.OrderBy(p=>side==0?p.X:-p.X).ThenBy(p=>p.Y).First());region.AddRange(f.Outline);}
   }
   if(horizontal.Count>0){bool lower=host==hosts.First();double y=lower?host.B:host.T;horizontal.AddRange(new[]{new P2(l,y),new P2(cx,y),new P2(r,y)});result.Add(new DimPlan{Rule="Section connection horizontal",Source=host.Host.Id,Axis=new P2(1,0),Up=new P2(0,lower?-1:1),Points=Geometry.Unique(horizontal,new P2(1,0)),Local=true,Auxiliary=true,LayoutOutline=region});}
  }
  for(int side=0;side<2;side++)if(vertical[side].Count>1){vertical[side].Add(new P2(side==0?l:r,hosts.First().C));var points=Geometry.Unique(vertical[side],new P2(0,1));result.Add(new DimPlan{Rule="Section shared vertical",Source=side==0?"left connections":"right connections",Axis=new P2(0,1),Up=new P2(side==0?-1:1,0),Points=points,Local=true,Auxiliary=true,LayoutOutline=points});}
  if(result.Count==0)return null;Place(result,scale,clearance,gap);return result;
 }
 public static List<DimPlan> Build(List<P2> main,List<SectionFeature> features,double scale,double clearance,double gap){
  var connections=AlignedConnections(main,features,scale,clearance,gap);if(connections!=null)return connections;
  var result=new List<DimPlan>();double xmin=main.Min(p=>p.X),xmax=main.Max(p=>p.X),ymin=main.Min(p=>p.Y),ymax=main.Max(p=>p.Y),cx=(xmin+xmax)/2,cy=(ymin+ymax)/2;
  var top=new List<P2>();var bottom=new List<P2>();var topRegion=new List<P2>();var bottomRegion=new List<P2>();
  Action<string,string,List<P2>,P2,P2,List<P2>> add=(rule,id,points,axis,up,region)=>{
   points=Geometry.Unique(points,axis);if(points.Count<2)return;
   result.Add(new DimPlan{Rule=rule,Source=id,Points=points,Axis=axis,Up=up,Local=true,LayoutOutline=region,Auxiliary=true});
  };
  var jointTabs=new HashSet<SectionFeature>();foreach(var host in features.Where(f=>f.Outline.Count>1&&f.EdgeX&&f.EdgeMode!=4&&f.Holes.Count==0)){
   double l=host.Outline.Min(p=>p.X),r=host.Outline.Max(p=>p.X),b=host.Outline.Min(p=>p.Y),t=host.Outline.Max(p=>p.Y);
   if((b>cy||t<cy)&&l<=cx&&r>=cx&&r-l>0&&t-b>r-l){var tab=Geometry.SectionEndPlate(host,features,b>cy);if(tab!=null)jointTabs.Add(tab);}
  }
  foreach(var f in features){if(f.Outline.Count<2||jointTabs.Contains(f))continue;
   double l=f.Outline.Min(p=>p.X),r=f.Outline.Max(p=>p.X),b=f.Outline.Min(p=>p.Y),t=f.Outline.Max(p=>p.Y),w=r-l,h=t-b,fx=(l+r)/2,fy=(b+t)/2;
   bool below=t<cy,above=b>cy,vertical=(below||above)&&l<=cx&&r>=cx,horizontal=(l>=cx||r<=cx)&&b<=cy&&t>=cy;
   bool same=Math.Abs(l-xmin)<.1&&Math.Abs(r-xmax)<.1&&Math.Abs(b-ymin)<.1&&Math.Abs(t-ymax)<.1;
   var hp=f.Holes;var hx=f.XHoles??hp;var hy=f.YHoles??hp;bool holes=hp.Count>0;bool thin=Math.Min(w,h)<.08*Math.Max(w,h);
   if(same&&!holes)continue;
   if(holes){
    if(f.HoleX&&hx.Count>0){
     if(vertical){var ps=Geometry.Extremes(below&&f.EdgeX&&f.EdgeMode!=4?f.Outline:hx,new P2(1,0));ps.Add(new P2(cx,above?t:b));add("Section arm hole width",f.Id,ps,new P2(1,0),new P2(0,above?1:-1),hx);}
     else if(!horizontal){top.AddRange(Geometry.Extremes(hx,new P2(1,0)));top.Add(new P2(cx,cy));topRegion.AddRange(f.Outline);}
     else {double far=hx.Max(q=>Math.Abs(q.X-cx));double armReach=Math.Max(Math.Abs(l-cx),Math.Abs(r-cx));
      if(far>.7*armReach){var edgeHole=hx.OrderBy(q=>Math.Abs(q.X-cx)).Last();top.Add(edgeHole);top.Add(new P2(cx,ymax));topRegion.AddRange(new[]{edgeHole,new P2(cx,ymax)});if(f.EdgeX&&f.EdgeMode!=4)top.Add(f.Outline.OrderBy(q=>Math.Abs(q.X-cx)).Last());}
     }
    }
    if(f.HoleY&&hy.Count>0){var ps=Geometry.Extremes(hy,new P2(0,1));ps.Add(new P2(fx,cy));add("Section hole rows",f.Id,ps,new P2(0,1),new P2(fx>cx?1:-1,0),!horizontal||hy.Max(q=>Math.Abs(q.X-cx))>.7*Math.Max(Math.Abs(l-cx),Math.Abs(r-cx))?f.Outline:hy);}
    continue;
   }

   if(vertical){bool endHoleChain=features.Any(z=>z!=f&&z.HoleX&&(z.XHoles??z.Holes).Count>0&&Math.Abs((above?z.Outline.Max(q=>q.Y):z.Outline.Min(q=>q.Y))-(above?t:b))<Math.Max(w*.15,20));if(endHoleChain)continue;if(thin)continue;if(f.EdgeX&&f.EdgeMode!=4){var joint=Geometry.SectionEndPlate(f,features,above);if(joint!=null){add("Section end plate location",f.Id+" + "+joint.Id,new List<P2>{new P2(l,above?t:b),new P2(joint.Outline.Min(q=>q.X),above?joint.Outline.Max(q=>q.Y):joint.Outline.Min(q=>q.Y)),new P2(joint.Outline.Max(q=>q.X),above?joint.Outline.Max(q=>q.Y):joint.Outline.Min(q=>q.Y)),new P2(r,above?t:b)},new P2(1,0),new P2(0,above?1:-1),joint.Outline);}else{var ps=Geometry.Extremes(f.Outline,new P2(1,0));ps.Add(new P2(cx,above?t:b));add("Section arm width",f.Id,ps,new P2(1,0),new P2(0,above?1:-1),f.Outline);}}continue;}
   if(horizontal){bool endCap=features.Any(z=>z!=f&&Math.Abs((fx>cx?z.Outline.Min(q=>q.X):z.Outline.Max(q=>q.X))-(fx>cx?r:l))<.1&&z.Outline.Max(q=>q.X)-z.Outline.Min(q=>q.X)<(z.Outline.Max(q=>q.Y)-z.Outline.Min(q=>q.Y))*.08);if(endCap)continue;if(thin){if(f.EdgeX&&f.EdgeMode!=4&&w<h*.08&&Math.Abs(fx-cx)<features.Max(z=>z.Outline.Max(q=>Math.Abs(q.X-cx)))-w*2){bottom.Add(f.Outline.OrderBy(p=>Math.Abs(p.X-cx)).Last());bottom.Add(new P2(cx,ymin));bottomRegion.AddRange(f.Outline);}continue;}if(f.EdgeX&&f.EdgeMode!=4){var edge=f.Outline.OrderBy(p=>Math.Abs(p.X-cx)).Last();top.Add(edge);top.Add(new P2(cx,ymax));topRegion.AddRange(new[]{edge,new P2(cx,ymax)});}continue;}
   bool outside=(l<xmin-.1||r>xmax+.1)&&(b<ymin-.1||t>ymax+.1);
   if(outside){bool upper=fy>cy;double edgeY=upper?ymax:ymin;var outer=f.Outline.OrderBy(p=>upper?p.Y:-p.Y).Last();
    if(f.EdgeX&&f.EdgeMode!=4){var chain=upper?top:bottom;var region=upper?topRegion:bottomRegion;chain.Add(outer);chain.Add(new P2(fx>cx?xmax:xmin,edgeY));chain.Add(new P2(cx,edgeY));region.AddRange(new[]{outer,new P2(cx,edgeY)});}
    if(f.EdgeY&&f.EdgeMode!=4){var far=f.Outline.OrderBy(p=>upper?p.Y:-p.Y).Last();add("Section gusset height",f.Id,new List<P2>{new P2(far.X,edgeY),far},new P2(0,1),new P2(fx>cx?1:-1,0),f.Outline);}continue;
   }
   if(f.EdgeX&&f.EdgeMode!=4&&!same){var outer=f.Outline.OrderBy(p=>Math.Abs(p.X-cx)).Last();bottom.Add(outer);bottom.Add(new P2(cx,ymin));bottomRegion.AddRange(new[]{outer,new P2(cx,ymin)});}
  }
  add("Section upper location","section",top,new P2(1,0),new P2(0,1),topRegion);
  add("Section lower location","section",bottom,new P2(1,0),new P2(0,-1),bottomRegion);
  var whole=features.SelectMany(f=>f.Outline).Concat(main).ToList();double left=whole.Min(p=>p.X),right=whole.Max(p=>p.X),lower=whole.Min(p=>p.Y),upperLimit=whole.Max(p=>p.Y);
  bool cross=left<xmin-Geometry.Epsilon&&right>xmax+Geometry.Epsilon&&lower<ymin-Geometry.Epsilon&&upperLimit>ymax+Geometry.Epsilon;
  if(cross&&features.Any(f=>f.Outline.Max(p=>p.X)-f.Outline.Min(p=>p.X)>2*(f.Outline.Max(p=>p.Y)-f.Outline.Min(p=>p.Y)))&&features.Any(f=>f.Outline.Max(p=>p.Y)-f.Outline.Min(p=>p.Y)>2*(f.Outline.Max(p=>p.X)-f.Outline.Min(p=>p.X)))){
   var ends=whole.Where(p=>Math.Abs(p.X-left)<Geometry.Epsilon||Math.Abs(p.X-right)<Geometry.Epsilon).ToList();
   var lp=ends.Where(p=>Math.Abs(p.X-left)<Geometry.Epsilon).OrderBy(p=>Math.Abs(p.Y-cy)).First();var rp=ends.Where(p=>Math.Abs(p.X-right)<Geometry.Epsilon).OrderBy(p=>Math.Abs(p.Y-cy)).First();
   add("Section outside X / CL","assembly",new List<P2>{lp,new P2(cx,cy),rp},new P2(1,0),new P2(0,-1),ends);
   var bp=whole.Where(p=>Math.Abs(p.Y-lower)<Geometry.Epsilon).OrderBy(p=>Math.Abs(p.X-cx)).First();var tp=whole.Where(p=>Math.Abs(p.Y-upperLimit)<Geometry.Epsilon).OrderBy(p=>Math.Abs(p.X-cx)).First();
   add("Section outside Y / CL","assembly",new List<P2>{bp,new P2(cx,cy),tp},new P2(0,1),new P2(1,0),whole);
  }
  if(result.Count==0){add("Section width / CL","main",new List<P2>{new P2(xmin,ymax),new P2(cx,ymax),new P2(xmax,ymax)},new P2(1,0),new P2(0,1),main);add("Section depth / CL","main",new List<P2>{new P2(xmin,ymin),new P2(xmin,cy),new P2(xmin,ymax)},new P2(0,1),new P2(-1,0),main);}
  Place(result,scale,clearance,gap);return result;
 }
 public static void Place(List<DimPlan> plans,double scale,double clearance,double gap){
  var placed=new List<DimPlan>();foreach(var p in plans.OrderBy(p=>p.Points.Max(q=>q.Dot(p.Axis))-p.Points.Min(q=>q.Dot(p.Axis)))){
   // Shared section chains can include long projected members whose remote ends
   // are unrelated to the measured local features. Use only the outline near the
   // measured band for placement; retain all original witness/measurement points.
   var region=p.LayoutOutline??p.Points;
   if(p.Rule=="Section upper location"||p.Rule=="Section lower location"){
    double low=p.Points.Min(q=>q.Dot(p.Up)),high=p.Points.Max(q=>q.Dot(p.Up)),band=Math.Max(2*gap,3*clearance)*scale;
    if(region.Max(q=>q.Dot(p.Up))>high+band)region=region.Where(q=>q.Dot(p.Up)>=low-band&&q.Dot(p.Up)<=high+band).Concat(p.Points).ToList();
   }
   double station=region.Concat(p.Points).Max(q=>q.Dot(p.Up))+clearance*scale;
   int lanes=0;while(lanes++<1&&placed.Any(q=>q.Up.Dot(p.Up)>.999999&&Math.Abs(q.PlacementStation-station)<gap*scale&&p.Points.Min(a=>a.Dot(p.Axis))<=q.Points.Max(a=>a.Dot(p.Axis))+3*scale&&p.Points.Max(a=>a.Dot(p.Axis))>=q.Points.Min(a=>a.Dot(p.Axis))-3*scale))station+=gap*scale;
   p.Distance=(station-p.Points[0].Dot(p.Up))/scale;p.PlacementStation=station;placed.Add(p);
  }
 }
}
// Conservative paper-space text envelopes. Witness-line intersections are allowed;
// dimension strokes, numbers and neighbouring dimension strokes reserve space.
// Obstacle coordinates are in view/model units, like native drawing dimensions.
public sealed class AnnotationObstacle {
 public P2 A,B;public bool IsBox;public string Kind;
 public static AnnotationObstacle Box(P2 a,P2 b,string kind){return new AnnotationObstacle{A=a,B=b,IsBox=true,Kind=kind};}
 public static AnnotationObstacle Line(P2 a,P2 b,string kind){return new AnnotationObstacle{A=a,B=b,IsBox=false,Kind=kind};}
}
// Nested relative dimensions sharing a physical datum form one local family.
// Distinct values get distinct rows: smallest nearest the feature, largest outside.
// Independent parts and opposite sides never form one family just because values match.
public static class DimensionLanes {
 static double Span(DimPlan p){return p.Points.Max(q=>q.Dot(p.Axis))-p.Points.Min(q=>q.Dot(p.Axis));}
 static double Station(DimPlan p,double scale){return p.Points[0].Dot(p.Up)+p.Distance*scale;}
 static bool Shared(DimPlan a,DimPlan b){if(a.Axis.Dot(b.Axis)<.999999||a.Up.Dot(b.Up)<.999999)return false;double al=a.Points.Min(p=>p.Dot(a.Axis)),ar=a.Points.Max(p=>p.Dot(a.Axis)),bl=b.Points.Min(p=>p.Dot(a.Axis)),br=b.Points.Max(p=>p.Dot(a.Axis));bool nested=(al<=bl+Geometry.Epsilon&&ar>=br-Geometry.Epsilon)||(bl<=al+Geometry.Epsilon&&br>=ar-Geometry.Epsilon);return nested&&a.Points.Any(p=>b.Points.Any(q=>Math.Abs(p.X-q.X)<Geometry.Epsilon&&Math.Abs(p.Y-q.Y)<Geometry.Epsilon));}
 public static int Order(List<DimPlan> plans,double scale,double gap,double localOffset,bool resetGeometry){
  var before=plans.ToDictionary(p=>p,p=>p.Distance);var pending=plans.Where(p=>p.Local&&!p.Mixed&&p.Points.Count==2).ToList();
  while(pending.Count>0){var group=new List<DimPlan>{pending[0]};pending.RemoveAt(0);bool changed=true;
   while(changed){changed=false;foreach(var p in pending.ToList())if(group.Any(q=>Shared(p,q))){group.Add(p);pending.Remove(p);changed=true;}}
   if(group.Count<2||group.Max(member=>Span(member))-group.Min(member=>Span(member))<.5)continue;
   double minimum=(group.Max(p=>p.FontPaper)+1)*scale,step=Math.Max(gap*scale,minimum),previous=double.NegativeInfinity;
   foreach(var p in group.OrderBy(Span)){
    p.OrderedLane=true;double station=resetGeometry?(p.LayoutOutline??p.Points).Concat(p.Points).Max(q=>q.Dot(p.Up))+localOffset*scale:Station(p,scale);
    if(station<previous+minimum-Geometry.Epsilon)station=previous+step;
    p.Distance=(station-p.Points[0].Dot(p.Up))/scale;p.PlacementStation=station;previous=station;
   }
   var first=group[0];double low=group.Min(p=>p.Points.Min(q=>q.Dot(first.Axis))),high=group.Max(p=>p.Points.Max(q=>q.Dot(first.Axis)));
   foreach(var outer in plans.Where(p=>(!p.Local||p.Mixed)&&p.Axis.Dot(first.Axis)>.999999&&p.Up.Dot(first.Up)>.999999&&Span(p)>group.Max(member=>Span(member))+Geometry.Epsilon&&p.Points.Min(q=>q.Dot(p.Axis))<=low+Geometry.Epsilon&&p.Points.Max(q=>q.Dot(p.Axis))>=high-Geometry.Epsilon)){
    double station=Station(outer,scale);if(station<previous+minimum-Geometry.Epsilon){station=previous+step;outer.Distance=(station-outer.Points[0].Dot(outer.Up))/scale;outer.PlacementStation=station;}
   }
  }return plans.Count(p=>Math.Abs(p.Distance-before[p])>.001);
 }
}
public static class DimensionCollision {
 sealed class Box {public double L,R,B,T;}
 sealed class Shape {public P2 A,B;public List<Box> Text=new List<Box>();}
 static Box TextBox(P2 center,P2 axis,double width,double height){
  double dx=Math.Abs(axis.X)*width/2+Math.Abs(axis.Y)*height/2,dy=Math.Abs(axis.Y)*width/2+Math.Abs(axis.X)*height/2;
  return new Box{L=center.X-dx,R=center.X+dx,B=center.Y-dy,T=center.Y+dy};
 }
 static Shape Footprint(DimPlan p,double scale){
  var pts=Geometry.Unique(p.Points,p.Axis);double station=(p.Points[0].Dot(p.Up)+p.Distance*scale)/scale;
  Func<double,P2> at=t=>p.Axis.Times(t/scale).Plus(p.Up.Times(station));
  var shape=new Shape{A=at(pts.First().Dot(p.Axis)),B=at(pts.Last().Dot(p.Axis))};
  double font=Math.Max(1,p.FontPaper),height=p.OrderedLane?font+1:2*(font+1);
  for(int i=1;i<pts.Count;i++){
   double a=pts[i-1].Dot(p.Axis),b=pts[i].Dot(p.Axis),value=Math.Abs(b-a);
   double width=Math.Max(3,Math.Round(value).ToString("0",System.Globalization.CultureInfo.InvariantCulture).Length*font*.65+2);
   if((b-a)/scale<width)width=2*width+(b-a)/scale;
   shape.Text.Add(TextBox(at((a+b)/2),p.Axis,width,height));
   // Absolute text is rotated above the line, not a large square straddling it.
   if(p.Mixed){double absolute=Math.Abs(b-pts[0].Dot(p.Axis));double w=Math.Max(4,Math.Round(absolute).ToString("0",System.Globalization.CultureInfo.InvariantCulture).Length*font*.65+2);shape.Text.Add(TextBox(at(b).Plus(p.Up.Times(w/2+1)),p.Up,w,font+1));}
  }return shape;
 }
 static bool Overlap(Box a,Box b){return a.L<b.R&&a.R>b.L&&a.B<b.T&&a.T>b.B;}
 static bool Hits(P2 a,P2 b,Box box){double[] c,d;return Geometry.ClipSegment(new[]{a.X,a.Y},new[]{b.X,b.Y},new[]{box.L-.3,box.B-.3},new[]{box.R+.3,box.T+.3},out c,out d);}
 static bool Cross(P2 a,P2 b,P2 c,P2 d){
  double rx=b.X-a.X,ry=b.Y-a.Y,sx=d.X-c.X,sy=d.Y-c.Y,den=rx*sy-ry*sx;
  if(Math.Abs(den)<1e-8){double length=Math.Sqrt(rx*rx+ry*ry);if(length<1e-8)return false;double distance=Math.Abs((c.X-a.X)*ry-(c.Y-a.Y)*rx)/length;if(distance>.6)return false;double t1=((c.X-a.X)*rx+(c.Y-a.Y)*ry)/(length*length),t2=((d.X-a.X)*rx+(d.Y-a.Y)*ry)/(length*length);return Math.Max(Math.Min(t1,t2),0)<Math.Min(Math.Max(t1,t2),1);}
  double t=((c.X-a.X)*sy-(c.Y-a.Y)*sx)/den,u=((c.X-a.X)*ry-(c.Y-a.Y)*rx)/den;return t>=0&&t<=1&&u>=0&&u<=1;
 }
 static bool Collides(Shape a,Shape b){return Cross(a.A,a.B,b.A,b.B)||a.Text.Any(x=>Hits(b.A,b.B,x))||b.Text.Any(x=>Hits(a.A,a.B,x))||a.Text.Any(x=>b.Text.Any(y=>Overlap(x,y)));}
 public static bool Clash(DimPlan a,DimPlan b,double scale){return Collides(Footprint(a,scale),Footprint(b,scale));}
 static bool HitsAnnotation(Shape s,AnnotationObstacle a,double scale){
  P2 lo=new P2(a.A.X/scale,a.A.Y/scale),hi=new P2(a.B.X/scale,a.B.Y/scale);
  if(a.IsBox){var b=new Box{L=Math.Min(lo.X,hi.X)-1,R=Math.Max(lo.X,hi.X)+1,B=Math.Min(lo.Y,hi.Y)-1,T=Math.Max(lo.Y,hi.Y)+1};return Hits(s.A,s.B,b)||s.Text.Any(t=>Overlap(t,b));}
  return Cross(s.A,s.B,lo,hi)||s.Text.Any(t=>Hits(lo,hi,t));
 }
 public static bool ClashAnnotation(DimPlan plan,AnnotationObstacle a,double scale){return HitsAnnotation(Footprint(plan,scale),a,scale);}
 public static int Resolve(List<DimPlan> plans,IEnumerable<DimPlan> fixedPlans,double scale,double gap,out int unresolved){return Resolve(plans,fixedPlans,new List<AnnotationObstacle>(),scale,gap,out unresolved);}
 public static int Resolve(List<DimPlan> plans,IEnumerable<DimPlan> fixedPlans,IEnumerable<AnnotationObstacle> annotations,double scale,double gap,out int unresolved){
  if(scale<=0)throw new Exception("Invalid collision-layout scale");unresolved=0;int moved=0;
  var original=plans.ToDictionary(p=>p,p=>p.Distance);DimensionLanes.Order(plans,scale,gap,0,false);
  var fixedShapes=fixedPlans.Where(p=>p.Points.Count>=2).Select(p=>Footprint(p,scale)).ToList();var occupied=new List<Shape>(fixedShapes);var annotationList=annotations.ToList();
  foreach(var plan in plans.OrderBy(p=>p.Points.Max(q=>q.Dot(p.Axis))-p.Points.Min(q=>q.Dot(p.Axis)))){
   double old=plan.Distance,limit=plan.Local?4:8,step=Math.Min(Math.Max(3,gap),limit),best=old;int bestScore=int.MaxValue;
   // Keep dimensions near their original feature. When nothing within the bounded
   // search clears all obstacles, retain the least-conflicting nearest position and report it.
   for(double shift=0;shift<=limit+.001;shift+=step){plan.Distance=old+shift;var trial=Footprint(plan,scale);int score=3*occupied.Count(other=>Collides(trial,other))+annotationList.Sum(a=>HitsAnnotation(trial,a,scale)?(a.IsBox?2:1):0);
    if(score<bestScore){bestScore=score;best=plan.Distance;}if(score==0)break;
   }
   plan.Distance=best;var shape=Footprint(plan,scale);if(bestScore>0)unresolved++;
   if(Math.Abs(plan.Distance-old)>.001)moved++;
   plan.PlacementStation=plan.Points[0].Dot(plan.Up)+plan.Distance*scale;occupied.Add(shape);
  }
  // Obstacle movement must not reverse a sorted local family or put a short
  // row outside its containing main chain. Recheck the final result honestly.
  DimensionLanes.Order(plans,scale,gap,0,false);unresolved=0;occupied=new List<Shape>(fixedShapes);
  foreach(var p in plans.OrderBy(p=>p.Points.Max(q=>q.Dot(p.Axis))-p.Points.Min(q=>q.Dot(p.Axis)))){var shape=Footprint(p,scale);if(occupied.Any(q=>Collides(shape,q))||annotationList.Any(a=>HitsAnnotation(shape,a,scale)))unresolved++;occupied.Add(shape);}
  return plans.Count(p=>Math.Abs(p.Distance-original[p])>.001);
 }
}
public sealed class Segment2 { public P2 A,B;public Segment2(P2 a,P2 b){A=a;B=b;} }
public sealed class ThicknessOutline {public double Thickness;public List<P2> Points=new List<P2>();}
public static class Geometry {
 public const double Epsilon=0.01; // Geometric coincidence in model mm; NOT fabrication tolerance.
 public static bool SameWholeChain(IEnumerable<P2> existing,IEnumerable<P2> planned,P2 axis){var a=Unique(existing,axis);var b=Unique(planned,axis);if(a.Count!=b.Count||a.Count<2)return false;for(int i=0;i<a.Count;i++){if(Math.Abs(a[i].Dot(axis)-b[i].Dot(axis))>=.5)return false;if(i>0&&Math.Round((a[i].Dot(axis)-a[i-1].Dot(axis)))!=Math.Round((b[i].Dot(axis)-b[i-1].Dot(axis))))return false;}return true;}
 public static SectionFeature SectionEndPlate(SectionFeature host,List<SectionFeature> features,bool above){
  double l=host.Outline.Min(p=>p.X),r=host.Outline.Max(p=>p.X),end=above?host.Outline.Max(p=>p.Y):host.Outline.Min(p=>p.Y);
  return features.Where(p=>p!=host&&p.EdgeX&&p.EdgeMode!=4&&p.PlateThickness>0&&p.Outline.Count>1&&Math.Abs(p.Outline.Max(q=>q.X)-p.Outline.Min(q=>q.X)-p.PlateThickness)<.1&&p.Outline.Max(q=>q.Y)-p.Outline.Min(q=>q.Y)>3*p.PlateThickness&&p.Outline.Min(q=>q.X)>l+Epsilon&&p.Outline.Max(q=>q.X)<r-Epsilon)
   .Where(p=>features.Any(cap=>cap!=p&&cap!=host&&cap.PlateThickness>0&&Math.Abs(cap.Outline.Max(q=>q.Y)-cap.Outline.Min(q=>q.Y)-cap.PlateThickness)<.1&&cap.Outline.Min(q=>q.X)<=l+.1&&cap.Outline.Max(q=>q.X)>=r-.1&&Math.Abs((above?cap.Outline.Min(q=>q.Y):cap.Outline.Max(q=>q.Y))-end)<.1&&Math.Abs((above?cap.Outline.Max(q=>q.Y):cap.Outline.Min(q=>q.Y))-(above?p.Outline.Min(q=>q.Y):p.Outline.Max(q=>q.Y)))<.1)).OrderBy(p=>p.Id).FirstOrDefault();
 }
 public static List<DimPlan> InsetLocations(List<FrameFeature> features,List<Segment2> mainEdges,P2 u,P2 v,int datumMode){
  var pending=features.ToList();var result=new List<DimPlan>();
  while(pending.Count>0){var group=new List<FrameFeature>{pending[0]};pending.RemoveAt(0);bool changed=true;
   while(changed){changed=false;foreach(var p in pending.ToList())if(group.Any(q=>Math.Abs(p.Outline.Max(a=>a.Dot(v))-q.Outline.Max(a=>a.Dot(v)))<Epsilon&&p.Outline.Min(a=>a.Dot(u))<=q.Outline.Max(a=>a.Dot(u))+Epsilon&&p.Outline.Max(a=>a.Dot(u))>=q.Outline.Min(a=>a.Dot(u))-Epsilon)){group.Add(p);pending.Remove(p);changed=true;}}
   var outline=group.SelectMany(p=>p.Outline).ToList();var target=outline.OrderByDescending(p=>p.Dot(v)).ThenByDescending(p=>p.Dot(u)).First();var zero=LocalDatum(mainEdges,new List<P2>{target},u,v,datumMode==0?2:datumMode);if(zero==null)continue;
   foreach(var plan in Plan("Inset attachment location",string.Join(" + ",group.Select(p=>p.Id)),new[]{target,zero},v,false,false,-1)){plan.Local=true;plan.LayoutOutline=outline;plan.DatumLevel=zero.Dot(v);result.Add(plan);}
  }return result;
 }
 public static int ThicknessIntervals(IEnumerable<P2> points,P2 axis,IEnumerable<ThicknessOutline> plates){
  var ordered=Unique(points,axis);int count=0;for(int i=1;i<ordered.Count;i++){var first=ordered[i-1];var last=ordered[i];double a=first.Dot(axis),b=last.Dot(axis);
   if(plates.Any(part=>part.Thickness>0&&part.Points.Count>1&&Math.Abs(b-a-part.Thickness)<.1&&Math.Abs(part.Points.Max(p=>p.Dot(axis))-b)<.1&&Math.Abs(part.Points.Min(p=>p.Dot(axis))-a)<.1&&new[]{first,last}.All(p=>p.X>=part.Points.Min(q=>q.X)-.1&&p.X<=part.Points.Max(q=>q.X)+.1&&p.Y>=part.Points.Min(q=>q.Y)-.1&&p.Y<=part.Points.Max(q=>q.Y)+.1)))count++;
  }return count;
 }
 // The projected short span must equal the model plate thickness. Select a real
 // long physical edge, rather than dimensioning the short end or guessing from a label.
 public static P2 PlateSideLongEdge(List<P2> outline,List<Segment2> edges,double thickness,P2 u,P2 v,double center,bool inside){
  if(thickness<=0||outline.Count<2||Math.Abs(outline.Max(p=>p.Dot(v))-outline.Min(p=>p.Dot(v))-thickness)>.1)return null;
  var candidates=edges.Where(e=>Math.Abs(e.A.Dot(v)-e.B.Dot(v))<.1&&Math.Abs(e.A.Dot(u)-e.B.Dot(u))>3*thickness).Select(e=>e.A.Plus(e.B).Times(.5)).ToList();
  if(candidates.Count==0)return null;return inside?candidates.OrderByDescending(p=>p.Dot(v)).First():candidates.OrderByDescending(p=>Math.Abs(p.Dot(v)-center)).First();
 }
 public static bool LocalWitnessBand(IEnumerable<P2> existing,List<P2> outline,P2 axis,double paperClearance,double scale){var orth=new P2(-axis.Y,axis.X);double low=outline.Min(q=>q.Dot(orth))-paperClearance*scale-Epsilon,high=outline.Max(q=>q.Dot(orth))+paperClearance*scale+Epsilon;return existing.Any(q=>q.Dot(orth)>=low&&q.Dot(orth)<=high);}
 public static string AnchorKey(IEnumerable<P2> pts){return string.Join(";",pts.Select(p=>Math.Round(p.X,2).ToString("F2",CultureInfo.InvariantCulture)+","+Math.Round(p.Y,2).ToString("F2",CultureInfo.InvariantCulture)).Distinct().OrderBy(x=>x));}
 public static List<P2> Unique(IEnumerable<P2> pts,P2 axis){
  var result=new List<P2>();
  foreach(P2 p in pts.OrderBy(x=>x.Dot(axis)).ThenBy(x=>x.X).ThenBy(x=>x.Y)){
   if(result.Count==0||Math.Abs(p.Dot(axis)-result[result.Count-1].Dot(axis))>Epsilon)result.Add(p);
  }return result;
 }
 public static List<P2> Extremes(IEnumerable<P2> pts,P2 axis){var p=Unique(pts,axis);return p.Count<2?p:new List<P2>{p[0],p[p.Count-1]};}
 // Only nearby wall-frame placements may share an identical elevation chain.
 // Compare every absolute measured elevation, never just the displayed length.
 public static List<DimPlan> MergeWallVertical(List<DimPlan> plans,P2 horizontal,double maxGap){
  var result=new List<DimPlan>();
  Func<DimPlan,double> station=p=>!double.IsNaN(p.PlacementStation)?p.PlacementStation:(p.LayoutOutline??new List<P2>()).Concat(p.Points).Average(v=>v.Dot(horizontal));
  foreach(var p in plans.Where(p=>!p.Local||p.Auxiliary||double.IsNaN(p.DatumLevel)))result.Add(p);
  foreach(var p in plans.Where(p=>p.Local&&!p.Auxiliary&&!double.IsNaN(p.DatumLevel)).OrderBy(station)){
   if(!p.Local||p.Auxiliary||double.IsNaN(p.DatumLevel)){result.Add(p);continue;}
   var levels=Unique(p.Points,p.Axis);var same=result.FirstOrDefault(q=>q.Local&&!q.Auxiliary&&!double.IsNaN(q.DatumLevel)&&Math.Abs(station(q)-station(p))<=maxGap&&q.Axis.Dot(p.Axis)>.999999&&q.Up.Dot(p.Up)>.999999&&Math.Abs(q.DatumLevel-p.DatumLevel)<=Epsilon&&q.Points.Count==levels.Count&&Unique(q.Points,q.Axis).Select((v,i)=>Math.Abs(v.Dot(q.Axis)-levels[i].Dot(p.Axis))<=Epsilon).All(v=>v));
   if(same==null){result.Add(p);continue;}
   // Retain a real member's witness points and placement; do not span the whole frame.
   same.Source+=" + "+p.Source;same.Rule="Wall frame shared vertical";
  }return result;
 }
 public static List<DimPlan> MergeNearbyVertical(List<DimPlan> plans,P2 u,double maxWidth){
  Func<DimPlan,double> anchor=p=>!double.IsNaN(p.PlacementStation)?p.PlacementStation:p.Up.Dot(u)<0?p.LayoutOutline.Concat(p.Points).Min(q=>q.Dot(u)):p.LayoutOutline.Concat(p.Points).Max(q=>q.Dot(u));
  var result=plans.Where(p=>!p.Local||p.Auxiliary||double.IsNaN(p.DatumLevel)).ToList();var pending=plans.Where(p=>p.Local&&!p.Auxiliary&&!double.IsNaN(p.DatumLevel)).OrderBy(anchor).ToList();
  while(pending.Count>0){var first=pending[0];pending.RemoveAt(0);var group=new List<DimPlan>{first};bool changed=true;
   while(changed){changed=false;foreach(var p in pending.ToList()){
    if(p.Up.Dot(first.Up)<.999999||p.Axis.Dot(first.Axis)<.999999)continue;
    if(group.Select(anchor).Concat(new[]{anchor(p)}).Max()-group.Select(anchor).Concat(new[]{anchor(p)}).Min()>2*maxWidth)continue;
    bool near=group.Any(q=>Math.Abs(anchor(p)-anchor(q))<=maxWidth&&IntervalGap(p.LayoutOutline,q.LayoutOutline,p.Axis)<=maxWidth&&CompatibleDatum(p,q));
    if(near){group.Add(p);pending.Remove(p);changed=true;}
   }}
   if(group.Count==1){result.Add(first);continue;}
   result.Add(new DimPlan{Rule="Grouped local vertical",Source=string.Join(" + ",group.Select(p=>p.Source)),Axis=first.Axis,Up=first.Up,Points=Unique(group.SelectMany(p=>p.Points),first.Axis),Local=true,DatumLevel=first.DatumLevel,PlacementStation=group.All(p=>!double.IsNaN(p.PlacementStation))?(first.Up.Dot(u)<0?group.Min(anchor):group.Max(anchor)):double.NaN,LayoutOutline=group.SelectMany(p=>p.LayoutOutline).ToList()});
  }return result;
 }
 static double IntervalGap(List<P2> a,List<P2> b,P2 axis){return Math.Max(0,Math.Max(a.Min(p=>p.Dot(axis))-b.Max(p=>p.Dot(axis)),b.Min(p=>p.Dot(axis))-a.Max(p=>p.Dot(axis))));}
 static bool CompatibleDatum(DimPlan a,DimPlan b){if(Math.Abs(a.DatumLevel-b.DatumLevel)<=Epsilon)return true;
  bool validA=a.Points.Any(p=>Math.Abs(p.Dot(a.Axis)-a.DatumLevel)<=Epsilon),validB=b.Points.Any(p=>Math.Abs(p.Dot(b.Axis)-b.DatumLevel)<=Epsilon);
  return validA&&validB&&(a.Points.Any(p=>Math.Abs(p.Dot(a.Axis)-b.DatumLevel)<=Epsilon)||b.Points.Any(p=>Math.Abs(p.Dot(b.Axis)-a.DatumLevel)<=Epsilon));
 }
 // Liang-Barsky clipping. Every output point lies on an actual input edge.
 public static bool ClipSegment(double[] a,double[] b,double[] min,double[] max,out double[] c,out double[] d){
  double t0=0,t1=1;for(int i=0;i<a.Length;i++){double delta=b[i]-a[i];if(Math.Abs(delta)<1e-10){if(a[i]<min[i]||a[i]>max[i]){c=d=null;return false;}continue;}double low=(min[i]-a[i])/delta,high=(max[i]-a[i])/delta;if(low>high){double t=low;low=high;high=t;}t0=Math.Max(t0,low);t1=Math.Min(t1,high);if(t0>t1){c=d=null;return false;}}
  c=new double[a.Length];d=new double[a.Length];for(int i=0;i<a.Length;i++){c[i]=a[i]+(b[i]-a[i])*t0;d[i]=a[i]+(b[i]-a[i])*t1;}return true;
 }
 // Whole-number mode consolidates sub-millimetre stations. Native 2025 rejects
 // some short branches even above 0.5 mm (0.5203 reproduced on the test drawing).
 // Retain actual representative coordinates and report consolidation for review;
 // this is a drawing presentation policy, not a model or fabrication tolerance.
 public const double WholeMinimumSpan=1.0;
 public static List<P2> WholeStations(IEnumerable<P2> points,P2 axis){
  var ordered=Unique(points,axis);var result=new List<P2>();foreach(var point in ordered)if(result.Count==0||Math.Abs(point.Dot(axis)-result.Last().Dot(axis))>=WholeMinimumSpan)result.Add(point);return result;
 }
 public static string NativePlanIssue(DimPlan plan){
  Func<double,bool> finite=q=>!double.IsNaN(q)&&!double.IsInfinity(q);
  if(plan==null||plan.Axis==null||plan.Up==null||plan.Points==null||plan.Points.Count<2)return "Missing dimension axis, direction or witness points.";
  if(!finite(plan.Distance)||!finite(plan.Axis.X)||!finite(plan.Axis.Y)||!finite(plan.Up.X)||!finite(plan.Up.Y)||plan.Points.Any(p=>p==null||!finite(p.X)||!finite(p.Y)))return "Non-finite dimension geometry.";
  if(Math.Abs(plan.Axis.Dot(plan.Axis)-1)>1e-6||Math.Abs(plan.Up.Dot(plan.Up)-1)>1e-6||Math.Abs(plan.Axis.Dot(plan.Up))>1e-6)return "Invalid dimension axis or perpendicular direction.";
  var stations=plan.Points.Select(p=>p.Dot(plan.Axis)).OrderBy(q=>q).ToList();for(int i=1;i<stations.Count;i++)if(stations[i]-stations[i-1]<WholeMinimumSpan-1e-8)return "Sub-millimetre or coincident stations remain in a whole-number dimension.";
  return null;
 }
 public static int NormalizeWholePlans(List<DimPlan> plans){
  int changed=0;foreach(var p in plans){bool reverse=p.Points.Count>1&&p.Points.First().Dot(p.Axis)>p.Points.Last().Dot(p.Axis);var points=WholeStations(p.Points,p.Axis);if(points.Count!=p.Points.Count)changed++;if(reverse)points.Reverse();p.Points=points;}
  plans.RemoveAll(p=>p.Points.Count<2);return changed;
 }
 // Witness coincidence for integer-display dense branches only. This small
 // display comparison never groups separate members merely by equal length.
 public static bool SameDenseWitnesses(DimPlan a,DimPlan b){
  if(a==null||b==null||a.Axis==null||b.Axis==null||a.Up==null||b.Up==null||a.Mixed||b.Mixed||a.Points.Count!=2||b.Points.Count!=2||Math.Abs(a.Axis.Dot(b.Axis))<.999999||a.Up.Dot(b.Up)<.999999)return false;
  var aa=a.Points.OrderBy(p=>p.Dot(a.Axis)).ToList();var bb=b.Points.OrderBy(p=>p.Dot(a.Axis)).ToList();
  if(Math.Round(Math.Abs((aa[1].Dot(a.Axis)-aa[0].Dot(a.Axis))))!=Math.Round(Math.Abs((bb[1].Dot(a.Axis)-bb[0].Dot(a.Axis)))))return false;
  return Enumerable.Range(0,2).All(i=>Math.Pow(aa[i].X-bb[i].X,2)+Math.Pow(aa[i].Y-bb[i].Y,2)<=.1*.1);
 }
 public static int RemoveDuplicateDenseBranches(List<DimPlan> plans){
  var remove=new HashSet<DimPlan>();var keep=new List<DimPlan>();
  foreach(var p in plans.Where(p=>p.Rule=="Dense relative branch"&&!p.Mixed&&p.Points.Count==2).OrderBy(p=>{double value=Math.Abs(p.Points[1].Dot(p.Axis)-p.Points[0].Dot(p.Axis));return Math.Abs(value-Math.Round(value));}).ThenBy(p=>AnchorKey(p.Points),StringComparer.Ordinal)){
   if(keep.Any(q=>SameDenseWitnesses(q,p)))remove.Add(p);else keep.Add(p);
  }plans.RemoveAll(p=>remove.Contains(p));return remove.Count;
 }
 public static List<DimPlan> RelieveDenseHorizontal(DimPlan line,double scale,double gapPaper){
  bool reverse=line.Points.First().Dot(line.Axis)>line.Points.Last().Dot(line.Axis);
  var points=Unique(line.Points,line.Axis);var clusters=new List<List<P2>>();foreach(var p in points){if(clusters.Count==0||p.Dot(line.Axis)-clusters.Last().Last().Dot(line.Axis)>=gapPaper*scale)clusters.Add(new List<P2>());clusters.Last().Add(p);}
  var kept=clusters.Select(c=>c.Contains(points.Last())?c.Last():c.First()).ToList();if(!kept.Contains(points.First()))kept.Insert(0,points.First());
  var result=new List<DimPlan>();foreach(var p in points.Where(p=>!kept.Contains(p))){var anchor=kept.OrderBy(k=>Math.Abs(k.Dot(line.Axis)-p.Dot(line.Axis))).First();result.Add(new DimPlan{Rule="Dense relative branch",Source="nearest retained extreme",Axis=line.Axis,Up=line.Up,Points=Unique(new[]{anchor,p},line.Axis),Local=true,Auxiliary=true,LayoutOutline=new List<P2>{anchor,p}});}
  line.Points=Unique(kept,line.Axis);if(reverse)line.Points.Reverse();if(line.Points.Count>=2)result.Insert(0,line);return result;
 }
 public static List<double> Section(IEnumerable<Segment2> edges,double station,P2 u,P2 v){
  var hits=new List<double>();foreach(var edge in edges){double a=edge.A.Dot(u),b=edge.B.Dot(u);if(station<Math.Min(a,b)-Epsilon||station>Math.Max(a,b)+Epsilon)continue;
   if(Math.Abs(b-a)<Epsilon){if(Math.Abs(station-a)<Epsilon){hits.Add(edge.A.Dot(v));hits.Add(edge.B.Dot(v));}continue;}
   double t=(station-a)/(b-a);hits.Add(edge.A.Dot(v)+t*(edge.B.Dot(v)-edge.A.Dot(v)));
  }return hits.OrderBy(x=>x).ToList();
 }
 // Local datum stays beside the feature, rather than connecting to a distant main-part corner.
 public static P2 LocalDatum(List<Segment2> mainEdges,List<P2> targets,P2 u,P2 v,int mode){
  double station=targets.Average(p=>p.Dot(u));var hit=Section(mainEdges,station,u,v);if(hit.Count==0)return null;
  double low=targets.Min(p=>p.Dot(v)),high=targets.Max(p=>p.Dot(v));
  double center=(hit.First()+hit.Last())/2;
  double zero=mode==1?center:mode==2?hit.Last():mode==3?hit.First():low>hit.Last()+Epsilon?hit.Last():high<hit.First()-Epsilon?hit.First():center;
  return u.Times(station).Plus(v.Times(zero));
 }
 // Replace an unreadably short datum interval using a real edge at the same station.
 public static P2 AutoVerticalEdge(List<P2> outline,P2 v,double center,bool centralPlate){
  return centralPlate?outline.OrderBy(p=>p.Dot(v)).Last():outline.OrderByDescending(p=>Math.Abs(p.Dot(v)-center)).ThenByDescending(p=>p.Dot(v)).First();
 }
 public static P2 ReadableDatum(IEnumerable<Segment2> edges,List<P2> targets,P2 u,P2 v,P2 current,double scale,double minPaper=3){
  if(current==null||targets.Count==0)return current;
  double value=current.Dot(v);if(!targets.Any(p=>Math.Abs(p.Dot(v)-value)>Epsilon&&Math.Abs(p.Dot(v)-value)<scale*minPaper))return current;
  double station=current.Dot(u);var hits=Section(edges,station,u,v);
  var candidates=hits.Where(h=>targets.All(p=>Math.Abs(p.Dot(v)-h)>=scale*minPaper)).OrderByDescending(h=>targets.Min(p=>Math.Abs(p.Dot(v)-h))).ToList();
  return candidates.Count==0?current:u.Times(station).Plus(v.Times(candidates[0]));
 }
 public static List<DimPlan> Plan(string rule,string source,IEnumerable<P2> pts,P2 axis,bool baseline,bool reverse,int side,P2 anchor=null){
  axis=axis.Unit();var list=Unique(pts,axis);
  if(list.Count<2)return new List<DimPlan>();
  if(reverse)list.Reverse();
  P2 up=new P2(-axis.Y*side,axis.X*side);
  var result=new List<DimPlan>();
  if(baseline){P2 datum=anchor??list[0];foreach(P2 target in list)if(Math.Abs(target.Dot(axis)-datum.Dot(axis))>Epsilon)result.Add(new DimPlan{Rule=rule,Source=source,Axis=axis,Up=up,Points=new List<P2>{datum,target}});}
  else result.Add(new DimPlan{Rule=rule,Source=source,Axis=axis,Up=up,Points=list});
  return result;
 }
 // Values along the axis define a linear dimension, not the extension line anchor depth.
 public static string Signature(IEnumerable<P2> pts,P2 axis){
  axis=axis.Unit();if(axis.X < -1e-8||(Math.Abs(axis.X)<1e-8&&axis.Y<0))axis=axis.Times(-1);
  return Math.Round(axis.X,6).ToString("F6",CultureInfo.InvariantCulture)+","+Math.Round(axis.Y,6).ToString("F6",CultureInfo.InvariantCulture)+":"+
   string.Join(";",Unique(pts,axis).Select(p=>Math.Round(p.Dot(axis),2).ToString("F2",CultureInfo.InvariantCulture)));
 }
 // Every planned lane is outside the projected geometry. API Distance is PAPER mm.
 public static void Place(List<DimPlan> plans,List<P2> outline,double scale,double offset,double gap,double localOffset=6){
  if(scale<=0||double.IsNaN(scale)||double.IsInfinity(scale))throw new Exception("Invalid drawing scale.");
  var lanes=new Dictionary<string,int>();
  var auxiliaryPlaced=new List<DimPlan>();
  foreach(DimPlan p in plans){
   if(p.Local){var region=p.LayoutOutline??p.Points;double localBound=region.Concat(p.Points).Max(x=>x.Dot(p.Up));p.Distance=Math.Max(0,(localBound-p.Points[0].Dot(p.Up))/scale)+localOffset;
    if(p.Auxiliary){bool blocked=true;int shifts=0;while(blocked&&shifts++<1){double station=p.Points[0].Dot(p.Up)+p.Distance*scale;blocked=auxiliaryPlaced.Any(q=>q.Up.Dot(p.Up)>.999999&&Math.Abs(q.Points[0].Dot(q.Up)+q.Distance*scale-station)<gap*scale&&p.Points.Min(a=>a.Dot(p.Axis))<=q.Points.Max(a=>a.Dot(p.Axis))+2*scale&&p.Points.Max(a=>a.Dot(p.Axis))>=q.Points.Min(a=>a.Dot(p.Axis))-2*scale);if(blocked)p.Distance+=gap;}auxiliaryPlaced.Add(p);}continue;}
   string key=Math.Round(p.Up.X,5)+","+Math.Round(p.Up.Y,5);int lane=0;lanes.TryGetValue(key,out lane);
   double bound=outline.Max(x=>x.Dot(p.Up));
   p.Distance=Math.Max(0,(bound-p.Points[0].Dot(p.Up))/scale)+offset+lane*gap;
   lanes[key]=lane+1;
  }
  DimensionLanes.Order(plans,scale,gap,localOffset,true);
 }
 // A part may extend beyond several faces. Explicitly return all of them, never choose by centroid.
 public static List<int> Faces(double[] mainMin,double[] mainMax,double[] min,double[] max){
  var faces=new List<int>();
  for(int i=0;i<3;i++){
   if(max[i]>mainMax[i]+Epsilon&&min[i]>=mainMin[i]-Epsilon)faces.Add(2*i+1);
   if(min[i]<mainMin[i]-Epsilon&&max[i]<=mainMax[i]+Epsilon)faces.Add(2*i+2);
  }return faces;
 }
 public static bool MatchFace(int face,List<int> faces){return face==0||faces.Contains(face);}
 public static string FaceName(int id){return new[]{"All","End +X","Start -X","Top +Y","Bottom -Y","Front +Z","Back -Z"}[id];}
}
}
