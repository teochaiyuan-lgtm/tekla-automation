#pragma warning disable 1633
#pragma reference "Tekla.Macros.Runtime"
#pragma reference "Tekla.Structures"
#pragma reference "Tekla.Structures.Model"
#pragma reference "Tekla.Structures.Drawing"
#pragma reference "System.Windows.Forms"
#pragma reference "System.Drawing"
#pragma reference "System.Core"
#pragma reference "System.Xml"
#pragma warning restore 1633
namespace TCSteel.AutoDimension {
using System;
using System.Collections;
using System.Collections.Generic;
using System.Drawing;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using System.Windows.Forms;
using System.Xml;
using T=Tekla.Structures;
using G=Tekla.Structures.Geometry3d;
using M=Tekla.Structures.Model;
using D=Tekla.Structures.Drawing;

public class Script {
 [Tekla.Macros.Runtime.MacroEntryPoint]
 public static void Run(Tekla.Macros.Runtime.IMacroRuntime runtime){
  try{using(var form=new DimensionForm())form.ShowDialog();}
  catch(Exception ex){MessageBox.Show(ex.ToString(),"TC Auto Dimension 2025");}
 }
}
public sealed class Options {
 public static Options Reference(int template){return new Options{Template=template,Axes=(template==1||template==2)?1:0,EdgeMode=3,Method=2,Datum=2,Offset=8,Gap=5,LocalOffset=4,Sparse=true,FrontOnly=true,Rules=new[]{false,false,true,true,false,false,true,true,false}};}
 public int Template,Axes,EdgeFace,HoleFace,EdgeMode,Method,Datum,Side;
 public bool[] Rules=new bool[9];
 public double Offset=8,Gap=5;
 public bool Sparse=true,FrontOnly=true,AvoidAnnotations=false;
 public bool Sections=true;
 public double MergeGap=8;
 public double LocalOffset=4;
 public int VerticalDatum=0;
 public Dictionary<int,int> EdgeOverrides=new Dictionary<int,int>();
 public string Attributes="TC_Dim_Plate_Whole",NameFilter="";
 public string Key(){return Template+"|"+Axes+"|"+EdgeFace+"|"+HoleFace+"|"+EdgeMode+"|"+Method+"|"+Datum+"|"+Side+"|"+string.Join(",",Rules.Select(b=>b?"1":"0"))+"|"+Offset.ToString(CultureInfo.InvariantCulture)+"|"+Gap.ToString(CultureInfo.InvariantCulture)+"|"+Attributes+"|"+NameFilter+"|"+Sections+"|"+MergeGap.ToString(CultureInfo.InvariantCulture)+"|"+Sparse+"|"+FrontOnly+"|"+AvoidAnnotations+"|"+LocalOffset.ToString(CultureInfo.InvariantCulture)+"|"+VerticalDatum+"|"+string.Join(";",EdgeOverrides.OrderBy(k=>k.Key).Select(k=>k.Key+"="+k.Value));}
}
public sealed class PartData {
 public int Id;public string Name,Mark="";
 public double PlateThickness;
 public P2 SideLongPoint;public bool SideLongAlongV,CrossViewHoleU;
 public bool CroppedXY;
 public List<G.Point> Global=new List<G.Point>();
 public List<P2> Flat=new List<P2>();
 public List<int> Faces=new List<int>();
 public List<Segment2> Edges=new List<Segment2>();
}
public sealed class HoleData {public int Id;public List<P2> Points=new List<P2>();public List<int> Hosts=new List<int>();public bool Main;}
public sealed class ViewPlan {
 public D.View View;
 public List<DimPlan> Dims=new List<DimPlan>();
 public int ExpectedDimensions,CoveredDimensions;
 public List<P2> Outline=new List<P2>();
 public List<string> Notes=new List<string>();
 public string Hash;
 public List<PartData> Parts=new List<PartData>();
}
public sealed class Batch {
 public D.Drawing Drawing;public string ModelPath,OptionKey;
 public List<ViewPlan> Views=new List<ViewPlan>();
 public List<string> Notes=new List<string>();
 public string Report(){var b=new StringBuilder();b.AppendLine("Drawing: "+Drawing.Mark);b.AppendLine("Model: "+ModelPath);b.AppendLine("Planned dimension sets: "+Views.Sum(v=>v.Dims.Count));
  foreach(string n in Notes)b.AppendLine("! "+n);
  foreach(var v in Views){b.AppendLine("\r\nVIEW "+v.View.Name+" ["+Engine.ViewLabel(v.View)+"]: "+v.Dims.Count+" sets");foreach(string n in v.Notes)b.AppendLine("  ! "+n);foreach(var p in v.Dims)b.AppendLine("  "+p.Rule+" / "+p.Source+" / points="+p.Points.Count+" / paper offset="+p.Distance.ToString("F1"));}
  return b.ToString();}
}
public sealed class Engine {
 List<ViewPlan> crossReferencePlans;
 List<D.View> crossDrawingViews=new List<D.View>();
 sealed class CoverageData {public List<P2> Points;public P2 Axis;public string Signature;public double Distance;public D.DimensionSetBaseAttributes.DimensionTypes Type;}
 readonly Dictionary<D.View,List<D.StraightDimensionSet>> existingByView=new Dictionary<D.View,List<D.StraightDimensionSet>>();
 readonly Dictionary<D.StraightDimensionSet,CoverageData> coverage=new Dictionary<D.StraightDimensionSet,CoverageData>();
 List<D.StraightDimensionSet> Existing(D.View view){var key=view;List<D.StraightDimensionSet> list;if(existingByView.TryGetValue(key,out list))return list;list=new List<D.StraightDimensionSet>();var en=view.GetAllObjects(typeof(D.StraightDimensionSet));while(en.MoveNext()){var set=en.Current as D.StraightDimensionSet;if(set!=null)list.Add(set);}existingByView[key]=list;return list;}
 CoverageData Coverage(D.StraightDimensionSet set){CoverageData data;if(coverage.TryGetValue(set,out data))return data;P2 axis;var points=DimensionPoints(set,out axis);data=new CoverageData{Points=points,Axis=axis,Signature=axis==null?"EMPTY":Geometry.Signature(points,axis),Distance=set.Distance,Type=set.Attributes.DimensionType};coverage[set]=data;return data;}
 sealed class VisibilityData {public HashSet<int> Parts=new HashSet<int>(),Bolts=new HashSet<int>();}
 readonly Dictionary<D.View,VisibilityData> visibility=new Dictionary<D.View,VisibilityData>();
 VisibilityData Visible(D.View view){VisibilityData data;if(visibility.TryGetValue(view,out data))return data;data=new VisibilityData();var parts=view.GetAllObjects(typeof(D.Part));while(parts.MoveNext()){var part=parts.Current as D.Part;if(part!=null&&!part.Hideable.IsHidden)data.Parts.Add(part.ModelIdentifier.ID);}var bolts=view.GetAllObjects(typeof(D.Bolt));while(bolts.MoveNext()){var bolt=bolts.Current as D.Bolt;if(bolt!=null&&!bolt.Hideable.IsHidden)data.Bolts.Add(bolt.ModelIdentifier.ID);}visibility[view]=data;return data;}
 public readonly M.Model Model=new M.Model();
 public readonly D.DrawingHandler Handler=new D.DrawingHandler();
 public D.Drawing Active(){
  if(!Model.GetConnectionStatus()||!Handler.GetConnectionStatus())throw new Exception("Open a Tekla Structures 2025 model and drawing first.");
  var d=Handler.GetActiveDrawing();
  if(d==null)throw new Exception("Open the drawing to dimension.");
  if(!(d is D.AssemblyDrawing)&&!(d is D.SinglePartDrawing)&&!(d is D.GADrawing)&&!(d is D.CastUnitDrawing))throw new Exception("This drawing type is not supported.");
  var singlePart=d as D.SinglePartDrawing;if(singlePart!=null&&!singlePart.Select())throw new Exception("Cannot read the single-part drawing properties.");
  var assemblyPart=d as D.AssemblyDrawing;if(assemblyPart!=null&&!assemblyPart.Select())throw new Exception("Cannot read the assembly drawing properties.");
  var castPart=d as D.CastUnitDrawing;if(castPart!=null&&!castPart.Select())throw new Exception("Cannot read the cast-unit drawing properties.");
  if(d.IsLocked||d.IsFrozen||d.IsIssued||d.IsReadyForIssue)throw new Exception("This drawing is locked, frozen, issued, or ready for issue. Follow the project revision process.");
  return d;
 }
 public List<D.View> AvailableViews(){
  var d=Active();var result=new List<D.View>();var en=d.GetSheet().GetAllViews();
  while(en.MoveNext()){var v=en.Current as D.View;if(v!=null)result.Add(v);}return result;
 }
 public static string HashText(string text){using(var sha=SHA256.Create())return BitConverter.ToString(sha.ComputeHash(Encoding.UTF8.GetBytes(text))).Replace("-","");}
 public static string N(double x){return x.ToString("R",CultureInfo.InvariantCulture);}
 public static string ViewLabel(D.View view){return view.Name+"@"+PointsText(new[]{view.Origin});}
 static string PointsText(IEnumerable<G.Point> pts){return string.Join(";",pts.Select(p=>N(p.X)+","+N(p.Y)+","+N(p.Z)));}
 static List<G.Point> Vertices(M.Part part){
  var pts=new List<G.Point>();var fs=part.GetSolid().GetFaceEnumerator();
  while(fs.MoveNext()){var loops=fs.Current.GetLoopEnumerator();while(loops.MoveNext()){var vs=loops.Current.GetVertexEnumerator();while(vs.MoveNext()){var p=vs.Current as G.Point;if(p!=null)pts.Add(new G.Point(p));}}}
  if(pts.Count<2)throw new Exception("Cannot read the solid outline: "+part.Identifier.ID);return pts;
 }
 static List<Segment2> Segments(M.Part part,G.Matrix display){var result=new List<Segment2>();var en=part.GetSolid().GetEdgeEnumerator();while(en.MoveNext()){var edge=(Tekla.Structures.Solid.Edge)en.Current;result.Add(new Segment2(Flat(display.Transform(edge.StartPoint)),Flat(display.Transform(edge.EndPoint))));}return result;}
 static void Bounds(List<G.Point> pts,out double[] min,out double[] max){min=new[]{pts.Min(p=>p.X),pts.Min(p=>p.Y),pts.Min(p=>p.Z)};max=new[]{pts.Max(p=>p.X),pts.Max(p=>p.Y),pts.Max(p=>p.Z)};}
 static P2 Flat(G.Point p){return new P2(p.X,p.Y);}
 static double ReadThickness(M.Part part){var match=System.Text.RegularExpressions.Regex.Match(part.Profile.ProfileString,@"^PLT?\s*(\d+(?:\.\d+)?)",System.Text.RegularExpressions.RegexOptions.IgnoreCase);double value;return match.Success&&double.TryParse(match.Groups[1].Value,NumberStyles.Float,CultureInfo.InvariantCulture,out value)?value:0;}
 static void TagThickness(List<DimPlan> plans,List<PartData> parts){var plates=parts.Where(p=>p.PlateThickness>0).Select(p=>new ThicknessOutline{Thickness=p.PlateThickness,Points=p.Flat}).ToList();foreach(var plan in plans.Where(p=>p.Local&&!p.Mixed)){
  if(Geometry.ThicknessIntervals(plan.Points,plan.Axis,plates)>0){plan.SuppressPlateSideMarks=true;if(Geometry.Unique(plan.Points,plan.Axis).Count==2)plan.ThicknessOnly=true;}
 }}
 static G.Point TP(G.Matrix matrix,G.Point p){return matrix.Transform(p);}
 static G.Point GlobalOrigin(G.CoordinateSystem cs){return new G.Point(cs.Origin);}
 static Options SingleOptions(Options source){var target=new Options();foreach(var field in typeof(Options).GetFields())field.SetValue(target,field.GetValue(source));target.Rules=(bool[])source.Rules.Clone();if(!target.Rules.Take(6).Any(b=>b)){target.Rules[0]=true;target.Rules[4]=source.Rules[6];target.Rules[5]=source.Rules[7];}else if(!target.Rules[0]&&!target.Rules[1]&&(target.Rules[2]||target.Rules[3])){target.Rules[0]=true;target.Rules[4]|=source.Rules[6];target.Rules[5]|=source.Rules[7];}return target;}
 List<M.Part> AssemblyParts(M.Assembly ass,HashSet<int> seen){var result=new List<M.Part>();if(!seen.Add(ass.Identifier.ID))return result;var main=ass.GetMainPart() as M.Part;if(main!=null)result.Add(main);foreach(object obj in ass.GetSecondaries()){var p=obj as M.Part;if(p!=null)result.Add(p);}foreach(object obj in ass.GetSubAssemblies()){var sub=obj as M.Assembly;if(sub!=null)result.AddRange(AssemblyParts(sub,seen));}return result.GroupBy(p=>p.Identifier.ID).Select(g=>g.First()).ToList();}
 public Batch Preview(List<D.View> views,Options o){
  existingByView.Clear();coverage.Clear();visibility.Clear();D.Drawing drawing=Active();if(views.Count==0)throw new Exception("Select at least one complete assembly view.");
  crossDrawingViews.Clear();var sourceViews=drawing.GetSheet().GetAllViews();while(sourceViews.MoveNext()){var sv=sourceViews.Current as D.View;if(sv!=null)crossDrawingViews.Add(sv);}
  var batch=new Batch{Drawing=drawing,ModelPath=Model.GetInfo().ModelPath,OptionKey=o.Key()};
  var oldPlane=Model.GetWorkPlaneHandler().GetCurrentTransformationPlane();
  try{
   if(!Model.GetWorkPlaneHandler().SetCurrentTransformationPlane(new M.TransformationPlane()))throw new Exception("Cannot switch to the global work plane.");
   var uniqueViews=new List<D.View>();foreach(var view in views)if(!uniqueViews.Any(v=>v.IsSameDatabaseObject(view)))uniqueViews.Add(view);
   var assemblyDrawing=drawing as D.AssemblyDrawing;var single=drawing as D.SinglePartDrawing;var cast=drawing as D.CastUnitDrawing;
   if(single!=null){var main=Model.SelectModelObject(single.PartIdentifier) as M.Part;if(main==null){var candidates=new List<M.Part>();foreach(var view in uniqueViews){var objects=view.GetAllObjects(typeof(D.Part));while(objects.MoveNext()){var dp=objects.Current as D.Part;if(dp==null||dp.Hideable.IsHidden)continue;var part=Model.SelectModelObject(dp.ModelIdentifier) as M.Part;if(part!=null&&!candidates.Any(p=>p.Identifier.ID==part.Identifier.ID))candidates.Add(part);}}
    Func<string,string> key=text=>new string(text.Where(char.IsLetterOrDigit).ToArray()).ToUpperInvariant();var matches=candidates.Where(p=>{string position="";p.GetReportProperty("PART_POS",ref position);return key(position)==key(single.Mark);}).ToList();if(matches.Count==1)main=matches[0];else if(candidates.Count==1)main=candidates[0];
    if(main==null)throw new Exception("The single-part drawing does not identify a unique valid model part. Update the drawing and check the model.");batch.Notes.Add("Single-part identifier unavailable; located the unique visible part or matching part mark.");}var rule=SingleOptions(o);foreach(var view in uniqueViews)batch.Views.Add(Build(view,new List<M.Part>{main},main,rule));batch.Notes.Add("Single-part: default attachment rules use the actual part outline and hole positions.");}
   else if(assemblyDrawing!=null||cast!=null){var ass=Model.SelectModelObject(assemblyDrawing!=null?assemblyDrawing.AssemblyIdentifier:cast.CastUnitIdentifier) as M.Assembly;if(ass==null)throw new Exception("Cannot find the drawing assembly or cast unit.");var main=ass.GetMainPart() as M.Part;if(main==null)throw new Exception("The assembly has no main part to dimension.");var allParts=AssemblyParts(ass,new HashSet<int>());foreach(var view in uniqueViews)batch.Views.Add(Build(view,allParts,main,o));}
   else {foreach(var view in uniqueViews){var visible=new List<M.Part>();foreach(int id in Visible(view).Parts){var mp=Model.SelectModelObject(new T.Identifier(id)) as M.Part;if(mp!=null)visible.Add(mp);}
     var combined=new ViewPlan{View=view};var hashes=new List<string>();foreach(var group in visible.GroupBy(p=>p.GetAssembly().Identifier.ID)){
      var list=group.ToList();var ass=list[0].GetAssembly();var main=ass.GetMainPart() as M.Part;if(main==null||!list.Any(p=>p.Identifier.ID==main.Identifier.ID)){combined.Notes.Add("GA group "+group.Key+" skipped: its main part is not visible.");continue;}
      var plan=Build(view,list,main,list.Count==1?SingleOptions(o):o);combined.Dims.AddRange(plan.Dims);combined.Outline.AddRange(plan.Outline);combined.Parts.AddRange(plan.Parts);combined.ExpectedDimensions+=plan.ExpectedDimensions;combined.CoveredDimensions+=plan.CoveredDimensions;combined.Notes.AddRange(plan.Notes);hashes.Add(plan.Hash);
     }combined.Hash=HashText(string.Join("|",hashes));batch.Views.Add(combined);
    }batch.Notes.Add("GA: dimensions are grouped by assembly. Groups with a missing or cropped main part are skipped. Grid and elevation dimensions are not generated.");}
   batch.Notes.Add("Front and Top faces use the main part local axes; one attachment may belong to multiple faces.");
   batch.Notes.Add("Dimensions are added incrementally. Existing matching projections are skipped; check existing dimensions after model changes.");
   batch.Notes.Add("Geometry comes from visible drawing parts and bolt groups. Check hidden features, hole sizes, slots, openings and truss working points.");
  }finally{if(!Model.GetWorkPlaneHandler().SetCurrentTransformationPlane(oldPlane))throw new Exception("Could not restore the work plane. Reset it in Tekla.");}
  // Resolve references from the completed first pass, so selecting TOP before
  // FRONT gives the same result as selecting FRONT before TOP. Existing source
  // dimensions in unselected views can also provide the locator.
  if(o.Sparse&&crossReferencePlans==null&&batch.Views.Any(p=>p.Parts.Any(part=>part.SideLongPoint!=null))){crossReferencePlans=batch.Views;try{return Preview(views,o);}finally{crossReferencePlans=null;}}
  return batch;
 }
 bool HasCrossViewHoleU(PartData part,D.View current,P2 axis,Dictionary<int,M.BoltGroup> groups){
  var cs=current.DisplayCoordinateSystem;var gx=cs.AxisX.GetNormal();var gy=cs.AxisY.GetNormal();var direction=new G.Vector(gx.X*axis.X+gy.X*axis.Y,gx.Y*axis.X+gy.Y*axis.Y,gx.Z*axis.X+gy.Z*axis.Y);
  foreach(var source in crossDrawingViews){if(source.IsSameDatabaseObject(current)||!Visible(source).Parts.Contains(part.Id))continue;var sc=source.DisplayCoordinateSystem;var sx=sc.AxisX.GetNormal();var sy=sc.AxisY.GetNormal();
   double ax=G.Vector.Dot(direction,sx),ay=G.Vector.Dot(direction,sy);if(ax*ax+ay*ay<.999)continue;
   var sourceAxis=new P2(ax,ay).Unit();var matrix=G.MatrixFactory.ToCoordinateSystem(sc);var normal=G.Vector.Cross(sc.AxisX,sc.AxisY).GetNormal();var holes=new List<P2>();
   foreach(var group in groups.Values){if(!Visible(source).Bolts.Contains(group.Identifier.ID))continue;var b=Model.SelectModelObject(group.Identifier) as M.BoltGroup;if(b==null||b.HoleType==M.BoltGroup.BoltHoleTypeEnum.HOLE_TYPE_NO_HOLE)continue;
    bool host=(b.PartToBeBolted!=null&&b.PartToBeBolted.Identifier.ID==part.Id)||(b.PartToBoltTo!=null&&b.PartToBoltTo.Identifier.ID==part.Id)||b.OtherPartsToBolt.Cast<object>().OfType<M.Part>().Any(p=>p.Identifier.ID==part.Id);if(!host)continue;
    var bc=b.GetCoordinateSystem();if(Math.Abs(G.Vector.Dot(normal,G.Vector.Cross(bc.AxisX,bc.AxisY).GetNormal()))<.999)continue;
    foreach(object point in b.BoltPositions){var pt=point as G.Point;if(pt!=null)holes.Add(Flat(matrix.Transform(pt)));}
   }
   if(holes.Count==0)continue;var known=new List<P2>();foreach(var set in Existing(source)){var c=Coverage(set);if(c.Axis!=null&&Math.Abs(c.Axis.Dot(sourceAxis))>.999999)known.AddRange(c.Points);}
   if(crossReferencePlans!=null)foreach(var plan in crossReferencePlans.Where(p=>p.View.IsSameDatabaseObject(source)).SelectMany(p=>p.Dims))if(Math.Abs(plan.Axis.Dot(sourceAxis))>.999999)known.AddRange(plan.Points);
   if(Geometry.Extremes(holes,sourceAxis).All(p=>known.Any(q=>Math.Abs(p.Dot(sourceAxis)-q.Dot(sourceAxis))<Geometry.Epsilon)))return true;
  }return false;
 }
 ViewPlan Build(D.View view,List<M.Part> all,M.Part main,Options o){
  if(!view.Select())throw new Exception("The view is no longer valid. Refresh the views.");
  var owner=view.GetDrawing();if(owner==null||!owner.IsSameDatabaseObject(Active()))throw new Exception("The selected view does not belong to this drawing. Refresh the views.");
  var result=new ViewPlan{View=view};
  if(view.ViewType==D.View.ViewTypes.SectionView||view.ViewType==D.View.ViewTypes.EndView){if(o.Sections)return BuildSection(view,all,main,o);result.Hash="SECTION_DISABLED";result.Notes.Add("Section/end view dimensioning is disabled.");return result;}
  // Read model geometry only in global plane; transform explicitly after selection.
  G.CoordinateSystem mainCS=main.GetCoordinateSystem();G.Matrix local=G.MatrixFactory.ToCoordinateSystem(mainCS);
  G.Matrix display=G.MatrixFactory.ToCoordinateSystem(view.DisplayCoordinateSystem);
  G.Matrix viewPlane=G.MatrixFactory.ToCoordinateSystem(view.ViewCoordinateSystem);
  var visibilityData=Visible(view);var represented=visibilityData.Parts;var boltsInView=visibilityData.Bolts;
  if(!represented.Contains(main.Identifier.ID)){result.Notes.Add("View skipped: the main part is not visible. Select a complete front or side view.");result.Hash="NO_MAIN";return result;}
  var mainVerts=Vertices(main);double[] min,max;Bounds(mainVerts.Select(p=>TP(local,p)).ToList(),out min,out max);
  var data=new List<PartData>();var hash=new StringBuilder(o.Key());
  hash.Append("|view=").Append(ViewLabel(view)).Append("|scale=").Append(N(view.Attributes.Scale));
  hash.Append("|display=").Append(PointsText(new[]{view.DisplayCoordinateSystem.Origin})).Append("|").Append(view.DisplayCoordinateSystem.AxisX).Append("|").Append(view.DisplayCoordinateSystem.AxisY);
  var restriction=view.RestrictionBox;
  hash.Append("|restriction=").Append(PointsText(new[]{restriction.MinPoint,restriction.MaxPoint}));
  // Full-main requirement avoids falsely dimensioning the extent of a clipped section/detail.
  bool clipped=mainVerts.Select(p=>TP(viewPlane,p)).Any(p=>p.X<restriction.MinPoint.X-0.1||p.X>restriction.MaxPoint.X+0.1||p.Y<restriction.MinPoint.Y-0.1||p.Y>restriction.MaxPoint.Y+0.1||p.Z<restriction.MinPoint.Z-0.1||p.Z>restriction.MaxPoint.Z+0.1);
  if(clipped){result.Notes.Add("View skipped: the main part is cropped by the view restriction.");result.Hash=HashText(hash+"|CLIPPED|"+PointsText(mainVerts));return result;}
  foreach(var part in all){
   if(!represented.Contains(part.Identifier.ID))continue;
   var verts=part.Identifier.ID==main.Identifier.ID?mainVerts:Vertices(part);
   // Parts only partially inside a view must not contribute invisible extent references.
   if(part.Identifier.ID!=main.Identifier.ID&&verts.Select(p=>TP(viewPlane,p)).Any(p=>p.X<restriction.MinPoint.X-0.1||p.X>restriction.MaxPoint.X+0.1||p.Y<restriction.MinPoint.Y-0.1||p.Y>restriction.MaxPoint.Y+0.1||p.Z<restriction.MinPoint.Z-0.1||p.Z>restriction.MaxPoint.Z+0.1)){
    result.Notes.Add("Attachment "+part.Identifier.ID+" is cropped; its edge and holes were skipped.");continue;
   }
   double[] pmin,pmax;Bounds(verts.Select(p=>TP(local,p)).ToList(),out pmin,out pmax);
   var pd=new PartData{Id=part.Identifier.ID,Name=part.Name,Global=verts,Flat=verts.Select(p=>Flat(TP(display,p))).ToList(),Faces=Geometry.Faces(min,max,pmin,pmax),Edges=Segments(part,display)};
   pd.PlateThickness=ReadThickness(part);
   string mark="";part.GetReportProperty("PART_POS",ref mark);pd.Mark=mark;
   data.Add(pd);hash.Append("|part=").Append(pd.Id).Append("|").Append(part.Name).Append("|").Append(part.Profile.ProfileString).Append("|").Append(PointsText(verts));
  }
  var mainData=data.First(p=>p.Id==main.Identifier.ID);result.Outline=data.SelectMany(p=>p.Flat).ToList();result.Parts=data.Where(p=>p.Id!=main.Identifier.ID).ToList();
  P2 u=new P2(1,0),w=new P2(0,1);
  G.Point origin=TP(display,GlobalOrigin(mainCS));G.Point axisEnd=TP(display,new G.Point(mainCS.Origin.X+mainCS.AxisX.X,mainCS.Origin.Y+mainCS.AxisX.Y,mainCS.Origin.Z+mainCS.AxisX.Z));
  var axis2=new P2(axisEnd.X-origin.X,axisEnd.Y-origin.Y);double norm3=Math.Sqrt(mainCS.AxisX.X*mainCS.AxisX.X+mainCS.AxisX.Y*mainCS.AxisX.Y+mainCS.AxisX.Z*mainCS.AxisX.Z);
  double projected=Math.Sqrt(axis2.X*axis2.X+axis2.Y*axis2.Y)/norm3;
  if(o.Axes==1){
   if(projected<0.999){result.Notes.Add("The main-part axis is oblique to the view. Select a complete front view or use View X/Y projection.");result.Hash=HashText(hash+"|OBLIQUE");return result;}
   u=axis2.Unit();w=new P2(-u.Y,u.X);
  }
  result.Notes.Add("U="+u.X.ToString("F3")+","+u.Y.ToString("F3")+"; V="+w.X.ToString("F3")+","+w.Y.ToString("F3")+"; "+(o.Axes==1?"Main-part axis":"View X/Y projection"));
  result.Notes.Add("Main-part local X / Y / Z: "+mainCS.AxisX+" / "+mainCS.AxisY+" / "+G.Vector.Cross(mainCS.AxisX,mainCS.AxisY));
  Action<string,string,IEnumerable<P2>,P2,bool> add=(rule,source,pts,axis,baseline)=>{var ex=Geometry.Extremes(mainData.Flat,axis);P2 datumPoint=o.Datum==0?ex.First():ex.Last();result.Dims.AddRange(Geometry.Plan(rule,source,pts,axis,baseline,o.Datum==1,o.Side==0?1:-1,datumPoint));};
  if(o.Rules[0])add("Main overall U",main.Name,Geometry.Extremes(mainData.Flat,u),u,false);
  if(o.Rules[1]){add("Assembly envelope U","represented direct parts",Geometry.Extremes(result.Outline,u),u,false);add("Assembly envelope V","represented direct parts",Geometry.Extremes(result.Outline,w),w,false);}
  var secondary=data.Where(p=>p.Id!=main.Identifier.ID&&(o.NameFilter.Length==0||p.Name.IndexOf(o.NameFilter,StringComparison.OrdinalIgnoreCase)>=0)).ToList();
  var edges=secondary.Where(p=>Geometry.MatchFace(o.EdgeFace,p.Faces)).ToList();
  foreach(var p in secondary)result.Notes.Add("Part "+p.Id+" "+p.Name+" → "+(p.Faces.Count==0?"Inside main-part envelope / face undetermined":string.Join(", ",p.Faces.Select(Geometry.FaceName))));
  foreach(int ax in new[]{0,1}){
   if(o.Sparse)break;
   if(!o.Rules[2+ax])continue;P2 direction=ax==0?u:w;
   var pts=new List<P2>();pts.Add(o.Datum==0?Geometry.Extremes(mainData.Flat,direction).First():Geometry.Extremes(mainData.Flat,direction).Last());
   foreach(var p in edges){var extreme=Geometry.Extremes(p.Flat,direction);if(extreme.Count>0){pts.Add(extreme[o.EdgeMode==1?extreme.Count-1:0]);if(o.EdgeMode==2&&extreme.Count>1)pts.Add(extreme[1]);}}
   add("Attached physical edge "+(ax==0?"U":"V"),Geometry.FaceName(o.EdgeFace),pts,direction,o.Method==1);
   if(edges.Count==0)result.Notes.Add("Attachment edge "+(ax==0?"U":"V")+": no attachment matches the face and name filter.");
  }
  var allBolts=new Dictionary<int,M.BoltGroup>();
  foreach(M.Part part in all){var bs=part.GetBolts();while(bs.MoveNext()){var b=bs.Current as M.BoltGroup;if(b!=null)allBolts[b.Identifier.ID]=b;}}
  int usable=0,slotted=0;var holeData=new List<HoleData>();
  foreach(int bid in allBolts.Keys.OrderBy(x=>x)){
   var b=Model.SelectModelObject(new T.Identifier(bid)) as M.BoltGroup;if(b==null)continue;
   if(!boltsInView.Contains(bid))continue;
   if(b.HoleType==M.BoltGroup.BoltHoleTypeEnum.HOLE_TYPE_NO_HOLE){result.Notes.Add("Bolt group "+bid+" uses NO_HOLE; the group was skipped.");continue;}
   // A bolt must be normal to the view for this view to express its true 2D pattern.
   var bc=b.GetCoordinateSystem();var z=G.Vector.Cross(bc.AxisX,bc.AxisY);var vn=G.Vector.Cross(view.DisplayCoordinateSystem.AxisX,view.DisplayCoordinateSystem.AxisY);
   double dot=Math.Abs(z.X*vn.X+z.Y*vn.Y+z.Z*vn.Z)/Math.Sqrt((z.X*z.X+z.Y*z.Y+z.Z*z.Z)*(vn.X*vn.X+vn.Y*vn.Y+vn.Z*vn.Z));
   var related=new HashSet<int>();if(b.PartToBeBolted!=null)related.Add(b.PartToBeBolted.Identifier.ID);if(b.PartToBoltTo!=null)related.Add(b.PartToBoltTo.Identifier.ID);foreach(object obj in b.OtherPartsToBolt){var p=obj as M.Part;if(p!=null)related.Add(p.Identifier.ID);}
   var raw=new List<G.Point>();foreach(object x in b.BoltPositions){var p=x as G.Point;if(p!=null)raw.Add(new G.Point(p));}
   hash.Append("|bolt=").Append(bid).Append("|").Append(string.Join(",",related.OrderBy(x=>x))).Append("|").Append(PointsText(raw)).Append("|").Append(N(dot));
   if(raw.Count==0)continue;
   if(dot<0.999){result.Notes.Add("Bolt group "+bid+" is oblique or side-on; hole positioning requires a face-on view.");continue;}
   if(raw.Select(p=>TP(viewPlane,p)).Any(p=>p.X<restriction.MinPoint.X-0.1||p.X>restriction.MaxPoint.X+0.1||p.Y<restriction.MinPoint.Y-0.1||p.Y>restriction.MaxPoint.Y+0.1)){
    result.Notes.Add("Bolt group "+bid+" has hole centers outside the view and was skipped.");continue;
   }
   var pts=raw.Select(p=>Flat(TP(display,p))).ToList();
   var hosts=secondary.Where(p=>related.Contains(p.Id)&&Geometry.MatchFace(o.HoleFace,p.Faces)).ToList();
   bool attached=hosts.Count>0,mainHole=related.Contains(main.Identifier.ID);
   if(!attached&&!mainHole)continue;
   usable++;if(b.HoleType==M.BoltGroup.BoltHoleTypeEnum.HOLE_TYPE_SLOTTED)slotted++;
   if(o.Sparse){if(!o.FrontOnly||view.ViewType==D.View.ViewTypes.FrontView)holeData.Add(new HoleData{Id=bid,Points=pts,Hosts=hosts.Select(p=>p.Id).ToList(),Main=mainHole});continue;}
   for(int ax=0;ax<2;ax++){
    P2 direction=ax==0?u:w;
    bool wantMain=o.Rules[4+ax]&&mainHole,wantAttached=o.Rules[6+ax]&&attached;
    if(wantMain||wantAttached){var loc=new List<P2>(pts);loc.Add(o.Datum==0?Geometry.Extremes(mainData.Flat,direction).First():Geometry.Extremes(mainData.Flat,direction).Last());add(wantAttached?"Attached hole centers "+(ax==0?"U":"V"):"Main hole centers "+(ax==0?"U":"V"),"bolt "+bid,loc,direction,o.Method==1);}
    if(o.Rules[8]&&((o.Rules[4]||o.Rules[5])&&mainHole||(o.Rules[6]||o.Rules[7])&&attached))add("Hole pitch "+(ax==0?"U":"V"),"bolt "+bid,pts,direction,false);
   }
  }
  if(o.Sparse){foreach(var p in secondary){bool inside=p.Flat.Min(q=>q.Dot(w))>=mainData.Flat.Min(q=>q.Dot(w))-Geometry.Epsilon&&p.Flat.Max(q=>q.Dot(w))<=mainData.Flat.Max(q=>q.Dot(w))+Geometry.Epsilon;
    p.SideLongPoint=Geometry.PlateSideLongEdge(p.Flat,p.Edges,p.PlateThickness,u,w,(mainData.Flat.Min(q=>q.Dot(w))+mainData.Flat.Max(q=>q.Dot(w)))/2,inside);
    p.SideLongAlongV=Geometry.PlateSideLongEdge(p.Flat,p.Edges,p.PlateThickness,w,u,(mainData.Flat.Min(q=>q.Dot(u))+mainData.Flat.Max(q=>q.Dot(u)))/2,false)!=null;
    if(p.SideLongPoint!=null){p.CrossViewHoleU=HasCrossViewHoleU(p,view,u,allBolts);hash.Append("|sideplate=").Append(p.Id).Append("|").Append(p.CrossViewHoleU);result.Notes.Add("Plate "+p.Id+": side projection uses its long physical edge; "+(p.CrossViewHoleU?"another view locates the hole extremes, so the short-edge U locator is omitted.":"no other view locates both extreme holes; the U locator is retained."));}
   }SparsePlan(result,mainData,secondary,edges,holeData,u,w,o);}
  if(all.Count==1&&o.Rules[0])result.Dims.AddRange(Geometry.Plan("Single part depth",mainData.Mark,Geometry.Extremes(mainData.Flat,w),w,false,false,1));
  if(usable==0&&o.Rules.Skip(4).Any(x=>x))result.Notes.Add("No face-on bolt group is available. Check visibility, face, name and view direction.");
  if(slotted>0)result.Notes.Add(slotted+" slotted hole groups: only centers are dimensioned; specify slot size and direction separately.");
  int tiny=Geometry.NormalizeWholePlans(result.Dims);if(tiny>0)result.Notes.Add(tiny+" groups of stations under 1 mm apart were consolidated in whole-number mode. REVIEW genuine sub-millimetre offsets separately; model geometry was not moved.");
  int duplicates=Geometry.RemoveDuplicateDenseBranches(result.Dims);if(duplicates>0)result.Notes.Add(duplicates+" duplicate dense branches consolidated: both witness points agree within 0.1 mm and whole-number values match. Separate locations are retained.");
  TagThickness(result.Dims,data);var signatures=new HashSet<string>();result.Dims=result.Dims.Where(p=>signatures.Add(p.Signature())).ToList();
  // Existing sets affect both duplicate detection and snapshot freshness.
  var existing=new HashSet<string>();var existingSets=Existing(view);foreach(var set in existingSets){var cached=Coverage(set);existing.Add(cached.Signature);hash.Append("|existing=set|").Append(cached.Signature).Append("|").Append(N(cached.Distance));}
  int before=result.Dims.Count;result.ExpectedDimensions=before;result.Dims=result.Dims.Where(p=>o.Sparse?!existingSets.Any(s=>Covers(s,p)):!existing.Contains(p.Signature())).ToList();
  result.CoveredDimensions=before-result.Dims.Count;
  if(before!=result.Dims.Count)result.Notes.Add((before-result.Dims.Count)+" dimension chains already exist in projection and were skipped. Check face and depth.");
  Geometry.Place(result.Dims,result.Outline,view.Attributes.Scale,o.Offset,o.Gap,o.LocalOffset);AvoidCollisions(result,existingSets,o);
  foreach(var p in result.Dims)hash.Append("|planned=").Append(p.Rule).Append("|").Append(p.Source).Append("|").Append(p.Signature()).Append("|").Append(N(p.Distance)).Append("|").Append(string.Join(";",p.Points.Select(q=>N(q.X)+","+N(q.Y))));
  result.Hash=HashText(hash.ToString());return result;
 }
 ViewPlan BuildSection(D.View view,List<M.Part> all,M.Part main,Options o){
  var result=new ViewPlan{View=view};var display=G.MatrixFactory.ToCoordinateSystem(view.DisplayCoordinateSystem);var toView=G.MatrixFactory.ToCoordinateSystem(view.ViewCoordinateSystem);var fromView=G.MatrixFactory.FromCoordinateSystem(view.ViewCoordinateSystem);var box=view.RestrictionBox;
  double[] low={box.MinPoint.X,box.MinPoint.Y,box.MinPoint.Z},high={box.MaxPoint.X,box.MaxPoint.Y,box.MaxPoint.Z};double cut=Math.Max(low[2],Math.Min(high[2],0));
  G.Point c0=fromView.Transform(new G.Point(0,0,cut)),cx=fromView.Transform(new G.Point(1000,0,cut)),cy=fromView.Transform(new G.Point(0,1000,cut));
  var visibilityData=Visible(view);var represented=visibilityData.Parts;var representedBolts=visibilityData.Bolts;
  var hash=new StringBuilder(o.Key()+"|section|"+cut+"|"+view.Attributes.Scale+"|"+PointsText(new[]{c0,cx,cy,box.MinPoint,box.MaxPoint,view.DisplayCoordinateSystem.Origin})+"|"+view.DisplayCoordinateSystem.AxisX+"|"+view.DisplayCoordinateSystem.AxisY);
  var data=new List<PartData>();
  foreach(var part in all){if(!represented.Contains(part.Identifier.ID))continue;var pd=new PartData{Id=part.Identifier.ID,Name=part.Name,PlateThickness=ReadThickness(part)};string mark="";part.GetReportProperty("PART_POS",ref mark);pd.Mark=mark;var solid=part.GetSolid();var verts=Vertices(part);hash.Append("|part=").Append(pd.Id).Append("|").Append(part.Profile.ProfileString).Append(PointsText(verts));
   Action<G.Point,G.Point> clip=(a,b)=>{var aa=toView.Transform(a);var bb=toView.Transform(b);double[] cc,dd;if(!Geometry.ClipSegment(new[]{aa.X,aa.Y,aa.Z},new[]{bb.X,bb.Y,bb.Z},low,high,out cc,out dd))return;if(aa.X<low[0]-.01||aa.X>high[0]+.01||aa.Y<low[1]-.01||aa.Y>high[1]+.01||bb.X<low[0]-.01||bb.X>high[0]+.01||bb.Y<low[1]-.01||bb.Y>high[1]+.01)pd.CroppedXY=true;var pa=display.Transform(fromView.Transform(new G.Point(cc[0],cc[1],cc[2])));var pb=display.Transform(fromView.Transform(new G.Point(dd[0],dd[1],dd[2])));pd.Flat.Add(Flat(pa));pd.Flat.Add(Flat(pb));pd.Edges.Add(new Segment2(Flat(pa),Flat(pb)));};
   var faces=solid.IntersectAllFaces(c0,cx,cy);int contours=0;while(faces.MoveNext()){var loops=faces.Current as ArrayList;if(loops==null)continue;foreach(object loop in loops){var polygon=loop as ArrayList;if(polygon==null)continue;var pts=polygon.Cast<object>().OfType<G.Point>().ToList();if(pts.Count<2)continue;contours++;for(int i=0;i<pts.Count;i++)clip(pts[i],pts[(i+1)%pts.Count]);}}
   if(pd.Flat.Count==0){var ee=solid.GetEdgeEnumerator();while(ee.MoveNext()){var edge=(Tekla.Structures.Solid.Edge)ee.Current;clip(edge.StartPoint,edge.EndPoint);}if(pd.Flat.Count>0)result.Notes.Add("Part "+pd.Id+" does not intersect the cut plane; visible projected edges are used.");}
   if(pd.Flat.Count>1){data.Add(pd);result.Notes.Add("Part "+pd.Id+" "+pd.Mark+": "+contours+" solid cut contours, "+pd.Edges.Count+" visible reference edges.");}
  }
  if(data.Count==0){result.Hash=HashText(hash.ToString());result.Notes.Add("No usable section contours or projected edges in this view.");return result;}
  result.Parts=data;result.Outline=data.SelectMany(p=>p.Flat).ToList();var mainData=data.FirstOrDefault(p=>p.Id==main.Identifier.ID);if(mainData==null)mainData=data.OrderByDescending(p=>(p.Flat.Max(q=>q.X)-p.Flat.Min(q=>q.X))*(p.Flat.Max(q=>q.Y)-p.Flat.Min(q=>q.Y))).First();
  if(mainData.CroppedXY){result.Notes.Add("Main section is cropped in X/Y; expand the view restriction.");result.Hash=HashText(hash.ToString());return result;}
  var holes=new Dictionary<int,List<P2>>();var holesX=new Dictionary<int,List<P2>>();var holesY=new Dictionary<int,List<P2>>();
  foreach(var boltId in representedBolts){var bolt=Model.SelectModelObject(new T.Identifier(boltId)) as M.BoltGroup;if(bolt==null||bolt.HoleType==M.BoltGroup.BoltHoleTypeEnum.HOLE_TYPE_NO_HOLE)continue;
    var bc=bolt.GetCoordinateSystem();var normal=G.Vector.Cross(bc.AxisX,bc.AxisY);var vn=G.Vector.Cross(view.DisplayCoordinateSystem.AxisX,view.DisplayCoordinateSystem.AxisY);double dot=Math.Abs(normal.X*vn.X+normal.Y*vn.Y+normal.Z*vn.Z)/Math.Sqrt((normal.X*normal.X+normal.Y*normal.Y+normal.Z*normal.Z)*(vn.X*vn.X+vn.Y*vn.Y+vn.Z*vn.Z));
    var raw=new List<G.Point>();foreach(object obj in bolt.BoltPositions){var p=obj as G.Point;if(p!=null)raw.Add(new G.Point(p));}hash.Append("|bolt=").Append(bolt.Identifier.ID).Append(PointsText(raw)).Append(N(dot));
    double norm=Math.Sqrt(normal.X*normal.X+normal.Y*normal.Y+normal.Z*normal.Z);var dx=view.DisplayCoordinateSystem.AxisX;var dy=view.DisplayCoordinateSystem.AxisY;
    bool allowX=Math.Abs(normal.X*dx.X+normal.Y*dx.Y+normal.Z*dx.Z)/norm<.001,allowY=Math.Abs(normal.X*dy.X+normal.Y*dy.Y+normal.Z*dy.Z)/norm<.001;
    allowY=allowY&&dot>=.999;if(!allowX&&!allowY)continue;
    var visible=raw.Where(p=>{var q=toView.Transform(p);return q.Z>=low[2]-.01&&q.Z<=high[2]+.01;}).ToList();if(visible.Count==0)continue;
    var pts=visible.Where(p=>{var q=toView.Transform(p);return q.X>=low[0]&&q.X<=high[0]&&q.Y>=low[1]&&q.Y<=high[1];}).Select(p=>Flat(display.Transform(p))).ToList();if(pts.Count!=visible.Count){result.Notes.Add("Bolt "+bolt.Identifier.ID+" has holes cropped in X/Y and was skipped.");continue;}
    var hosts=new HashSet<int>();if(bolt.PartToBeBolted!=null)hosts.Add(bolt.PartToBeBolted.Identifier.ID);if(bolt.PartToBoltTo!=null)hosts.Add(bolt.PartToBoltTo.Identifier.ID);foreach(object obj in bolt.OtherPartsToBolt){var p=obj as M.Part;if(p!=null)hosts.Add(p.Identifier.ID);}
    foreach(var host in data.Where(p=>hosts.Contains(p.Id))){var hostPoints=pts.Where(q=>q.X>=host.Flat.Min(a=>a.X)-.1&&q.X<=host.Flat.Max(a=>a.X)+.1&&q.Y>=host.Flat.Min(a=>a.Y)-.1&&q.Y<=host.Flat.Max(a=>a.Y)+.1).ToList();if(hostPoints.Count==0)continue;
     if(!holes.ContainsKey(host.Id))holes[host.Id]=new List<P2>();holes[host.Id].AddRange(hostPoints);
     if(allowX){if(!holesX.ContainsKey(host.Id))holesX[host.Id]=new List<P2>();holesX[host.Id].AddRange(hostPoints);}if(allowY){if(!holesY.ContainsKey(host.Id))holesY[host.Id]=new List<P2>();holesY[host.Id].AddRange(hostPoints);}
    }
   }
  var features=new List<SectionFeature>();
  foreach(var pd in data){if(pd.CroppedXY){result.Notes.Add("Part "+pd.Id+" "+pd.Mark+" is cropped in section; review dimensions manually.");continue;}if(o.NameFilter.Length>0&&pd.Id!=main.Identifier.ID&&pd.Name.IndexOf(o.NameFilter,StringComparison.OrdinalIgnoreCase)<0)continue;
   List<P2> hp,hx,hy;holes.TryGetValue(pd.Id,out hp);holesX.TryGetValue(pd.Id,out hx);holesY.TryGetValue(pd.Id,out hy);bool isMain=pd.Id==main.Identifier.ID;int mode=o.EdgeMode;if(o.EdgeOverrides.ContainsKey(pd.Id))mode=o.EdgeOverrides[pd.Id];
   features.Add(new SectionFeature{Id="part "+pd.Id,PlateThickness=pd.PlateThickness,Outline=pd.Flat,Holes=hp??new List<P2>(),XHoles=hx??new List<P2>(),YHoles=hy??new List<P2>(),EdgeX=!isMain&&o.Rules[2],EdgeY=!isMain&&o.Rules[3],HoleX=o.Rules[isMain?4:6],HoleY=o.Rules[isMain?5:7],EdgeMode=mode});
  }
  result.Dims=SectionLayout.Build(mainData.Flat,features,view.Attributes.Scale,o.LocalOffset,o.Gap);
  int tiny=Geometry.NormalizeWholePlans(result.Dims);if(tiny>0)result.Notes.Add(tiny+" groups of stations under 1 mm apart were consolidated in whole-number mode. REVIEW genuine sub-millimetre offsets separately; model geometry was not moved.");
  TagThickness(result.Dims,data);var signatures=new HashSet<string>();result.Dims=result.Dims.Where(p=>signatures.Add(p.Signature())).ToList();
  var existing=Existing(view);foreach(var set in existing){var cached=Coverage(set);hash.Append("|existing=").Append(cached.Signature).Append(N(cached.Distance));}
  result.ExpectedDimensions=result.Dims.Count;result.Dims=result.Dims.Where(p=>!existing.Any(s=>Covers(s,p))).ToList();result.CoveredDimensions=result.ExpectedDimensions-result.Dims.Count;SectionLayout.Place(result.Dims,view.Attributes.Scale,o.LocalOffset,o.Gap);AvoidCollisions(result,existing,o);foreach(var p in result.Dims)hash.Append(p.Signature()).Append(N(p.Distance));
  result.Hash=HashText(hash.ToString());result.Notes.Add("Section/end views use X/Y, actual cut contours and visible projected attachment edges. Holes must be face-on.");return result;
 }
 static List<P2> DimensionPoints(D.StraightDimensionSet s,out P2 axis){
  var pts=new List<P2>();axis=null;var en=s.GetObjects();while(en.MoveNext()){var d=en.Current as D.StraightDimension;if(d==null)continue;pts.Add(Flat(d.StartPoint));pts.Add(Flat(d.EndPoint));if(axis==null)axis=new P2(d.UpDirection.Y,-d.UpDirection.X).Unit();}return pts;
 }
 bool Covers(D.StraightDimensionSet s,DimPlan p){
  var cached=Coverage(s);var axis=cached.Axis;var points=cached.Points;if(axis==null||Math.Abs(axis.Dot(p.Axis))<.999999)return false;
  // Equal station values on the other side of a frame do not cover this side.
  if(!p.Local&&new P2(-axis.Y,axis.X).Dot(p.Up)<.999999)return false;
  // A mixed chain is not equivalent to a relative-only chain, even with identical points.
  if(p.Mixed&&cached.Type!=D.DimensionSetBaseAttributes.DimensionTypes.RelativeAndAbsolute)return false;
  bool wholeSection=p.Rule=="Section end plate location"&&cached.Type==D.DimensionSetBaseAttributes.DimensionTypes.Relative&&s.Attributes.Format.Precision==D.DimensionSetBaseAttributes.DimensionValuePrecisions.Whole&&s.Attributes.Format.Format==D.DimensionSetBaseAttributes.DimensionValueFormats.NoDecimals&&Geometry.SameWholeChain(points,p.Points,p.Axis);
  bool denseMatch=p.Rule=="Dense relative branch"&&cached.Type==D.DimensionSetBaseAttributes.DimensionTypes.Relative&&s.Attributes.Format.Precision==D.DimensionSetBaseAttributes.DimensionValuePrecisions.Whole&&s.Attributes.Format.Format==D.DimensionSetBaseAttributes.DimensionValueFormats.NoDecimals&&Geometry.SameDenseWitnesses(p,NativePlan(s,1));
  if(!wholeSection&&!denseMatch&&p.Points.Any(pt=>!points.Any(q=>Math.Abs(pt.Dot(p.Axis)-q.Dot(p.Axis))<Geometry.Epsilon)))return false;
  if(!p.Local)return true;
  // Manual projected witness points can sit just outside the member (e.g. an
  // interior width picked on a nearby construction line). Retain that local
  // dimension without treating a distant identical span as coverage.
  var nativeView=s.GetView() as D.View;return Geometry.LocalWitnessBand(points,p.LayoutOutline,p.Axis,4,nativeView==null?1:nativeView.Attributes.Scale);
 }
 static void SparsePlan(ViewPlan result,PartData main,List<PartData> secondary,List<PartData> edgeParts,List<HoleData> holes,P2 u,P2 v,Options o){
  var holesByPart=new Dictionary<int,List<P2>>();
  foreach(var hole in holes){
   foreach(int id in hole.Hosts){if(!o.Rules[6]&&!o.Rules[7])continue;if(!holesByPart.ContainsKey(id))holesByPart[id]=new List<P2>();holesByPart[id].AddRange(hole.Points);}
   if(hole.Hosts.Count==0&&hole.Main&&(o.Rules[4]||o.Rules[5])){if(!holesByPart.ContainsKey(main.Id))holesByPart[main.Id]=new List<P2>();holesByPart[main.Id].AddRange(hole.Points);}
  }
  if(o.Template==0){
   var edgeIdsFrame=new HashSet<int>(edgeParts.Select(p=>p.Id));
   var features=secondary.Concat(new[]{main}).Select(p=>{List<P2> hp;if(!holesByPart.TryGetValue(p.Id,out hp))hp=new List<P2>();int edge;if(!o.EdgeOverrides.TryGetValue(p.Id,out edge))edge=o.EdgeMode;if(!edgeIdsFrame.Contains(p.Id))edge=4;bool isMain=p.Id==main.Id;
    return new FrameFeature{Id="part "+p.Id,Main=isMain,Outline=p.Flat,Holes=hp,EdgeMode=edge,PlateThickness=p.PlateThickness,SideLongPoint=p.SideLongPoint,CrossViewHoleU=p.CrossViewHoleU,EdgeU=!isMain&&o.Rules[2],EdgeV=!isMain&&o.Rules[3],HoleU=o.Rules[isMain?4:6],HoleV=o.Rules[isMain?5:7]};}).ToList();
   var frame=WallFrameLayout.Build(features,u,v,result.View.Attributes.Scale,o.Method,o.Datum,o.VerticalDatum);
   if(frame!=null){result.Dims.AddRange(frame);result.Dims=Geometry.MergeWallVertical(result.Dims,u,result.View.Attributes.Scale*o.MergeGap);result.Dims=Geometry.MergeNearbyVertical(result.Dims,u,result.View.Attributes.Scale*o.MergeGap);
    result.Notes.Add("Wall frame: paired rails determine upper/lower ownership. Overlapping inserts share outer-edge stations; interior members locate locally from the upper rail. Upright height is defined once by the rail relationship.");
    result.Notes.Add("Plate thickness branches omit plate side symbols. Other positioning dimensions retain the selected plate-side style.");return;
   }
   result.Notes.Add("Wall frame: no two separated long rails were found; general sparse rules are used.");
  }
  var insetFeatures=new List<FrameFeature>();var horizontal=new[]{new List<P2>(),new List<P2>()};double mainMid=(main.Flat.Min(p=>p.Dot(v))+main.Flat.Max(p=>p.Dot(v)))/2;
  var partList=secondary.Concat(holesByPart.ContainsKey(main.Id)?new[]{main}:new PartData[0]).ToList();
  var edgeIds=new HashSet<int>(edgeParts.Select(p=>p.Id));
  foreach(var part in partList){
   List<P2> hp;if(!holesByPart.TryGetValue(part.Id,out hp))hp=new List<P2>();
   int edge=o.EdgeMode;o.EdgeOverrides.TryGetValue(part.Id,out edge);if(!o.EdgeOverrides.ContainsKey(part.Id))edge=o.EdgeMode;
   if(!edgeIds.Contains(part.Id))edge=4;bool automatic=edge==3;
   if(edge==3)edge=hp.Count>0?4:0; // Auto: holes locate a pierced part; do not also dimension its edges.
   bool centralPlate=part.Name.IndexOf("PLATE",StringComparison.OrdinalIgnoreCase)>=0&&part.Flat.Min(p=>p.Dot(v))<mainMid-Geometry.Epsilon&&part.Flat.Max(p=>p.Dot(v))>mainMid+Geometry.Epsilon&&part.Flat.Min(p=>p.Dot(v))>=main.Flat.Min(p=>p.Dot(v))-Geometry.Epsilon&&part.Flat.Max(p=>p.Dot(v))<=main.Flat.Max(p=>p.Dot(v))+Geometry.Epsilon;
   bool isMain=part.Id==main.Id;bool hu=isMain?o.Rules[4]:o.Rules[6],hv=isMain?o.Rules[5]:o.Rules[7];
   var local=new List<P2>();int holeSide=o.Side;
   if(hp.Count>0){
    var ends=Geometry.Extremes(hp,u);if(hu)horizontal[holeSide].AddRange(ends);
    if(hv)local.AddRange(Geometry.Extremes(hp,v));
    result.Notes.Add("Part "+part.Id+": combined bolt groups, "+Geometry.Unique(hp,u).Count+" U stations; only "+ends.Count+" extreme hole positions dimensioned.");
   }
   if(automatic&&part.SideLongPoint!=null){
    if(o.Rules[2]&&!part.CrossViewHoleU){int bucket=part.Flat.Average(p=>p.Dot(v))>=mainMid?0:1;horizontal[bucket].Add(Geometry.Extremes(part.Flat,u).First());}
    if(o.Rules[3]){var target=part.SideLongPoint;bool inside=part.Flat.Min(p=>p.Dot(v))>=main.Flat.Min(p=>p.Dot(v))-Geometry.Epsilon&&part.Flat.Max(p=>p.Dot(v))<=main.Flat.Max(p=>p.Dot(v))+Geometry.Epsilon;int mode=o.VerticalDatum==0?(inside?2:1):o.VerticalDatum;var sideDatum=Geometry.LocalDatum(main.Edges,new List<P2>{target},u,v,mode);
     if(sideDatum!=null)foreach(var p in Geometry.Plan("Plate side long edge","part "+part.Id,new[]{target,sideDatum},v,false,false,1)){p.Local=true;p.LayoutOutline=part.Flat;p.DatumLevel=sideDatum.Dot(v);result.Dims.Add(p);}
    }continue;
   }
   if(automatic&&part.SideLongAlongV){if(o.Rules[2]){int bucket=part.Flat.Average(p=>p.Dot(v))>=mainMid?0:1;horizontal[bucket].Add(Geometry.Extremes(part.Flat,u).First());}continue;}
   if(edge!=4){
    int bucket=part.Flat.Average(p=>p.Dot(v))>=mainMid?0:1;
    if(o.Rules[2]){var ex=Geometry.Extremes(part.Flat,u);if(ex.Count>0){horizontal[bucket].Add(ex[edge==1?ex.Count-1:0]);if(edge==2&&ex.Count>1)horizontal[bucket].Add(ex.Last());}}
    bool inside=part.Flat.Min(p=>p.Dot(v))>=main.Flat.Min(p=>p.Dot(v))-Geometry.Epsilon&&part.Flat.Max(p=>p.Dot(v))<=main.Flat.Max(p=>p.Dot(v))+Geometry.Epsilon;
    if(automatic&&inside){if(o.Rules[3])insetFeatures.Add(new FrameFeature{Id="part "+part.Id,Outline=part.Flat});continue;}if(o.Rules[3]&&(!automatic||!inside||centralPlate)){var ex=Geometry.Extremes(part.Flat,v);if(ex.Count>0){local.Add(automatic?Geometry.AutoVerticalEdge(part.Flat,v,mainMid,centralPlate):ex[edge==1?ex.Count-1:0]);if(edge==2&&ex.Count>1)local.Add(ex.Last());}}
   }
   if(local.Count==0)continue;
   int datumMode=o.VerticalDatum==0?(centralPlate?2:1):o.VerticalDatum;
   var datumPoint=Geometry.LocalDatum(main.Edges,local,u,v,datumMode);
   if(datumPoint==null){result.Notes.Add("Part "+part.Id+": no main-part reference edge at this station; vertical dimension skipped.");continue;}
   if(o.VerticalDatum==1){var readable=Geometry.ReadableDatum(main.Edges,local,u,v,datumPoint,result.View.Attributes.Scale);if(Math.Abs(readable.Dot(v)-datumPoint.Dot(v))>Geometry.Epsilon)result.Notes.Add("Part "+part.Id+": short center reference replaced with the farther actual main-part edge.");datumPoint=readable;}
   if(o.VerticalDatum==0)result.Notes.Add("Part "+part.Id+(centralPlate?": center plate is located from the main-part top edge.":": attachment is located from the main-part center to its far edge."));
   local.Add(datumPoint);
   var plan=Geometry.Plan("Local vertical","part "+part.Id,local,v,false,false,1);
   foreach(var p in plan){p.Local=true;p.LayoutOutline=part.Flat;p.Mixed=false;p.DatumLevel=datumPoint.Dot(v);result.Dims.Add(p);}
  }
  result.Dims.AddRange(Geometry.InsetLocations(insetFeatures,main.Edges,u,v,o.VerticalDatum));
  if(o.Rules[2]&&partList.Any(p=>p.SideLongPoint!=null&&p.CrossViewHoleU&&edgeIds.Contains(p.Id)&&(!o.EdgeOverrides.ContainsKey(p.Id)?o.EdgeMode:o.EdgeOverrides[p.Id])==3))foreach(var row in horizontal)row.AddRange(Geometry.Extremes(result.Outline,u));
  for(int side=0;side<2;side++){
   if(horizontal[side].Count==0){if(side==0&&o.Rules[0])horizontal[side].AddRange(Geometry.Extremes(main.Flat,u));else continue;}
   var datumOutline=o.Datum==2?result.Outline:main.Flat;var ends=Geometry.Extremes(datumOutline,u);
   horizontal[side].AddRange(ends);P2 anchor=o.Datum==1?ends.Last():ends.First();
   var plans=Geometry.Plan("Merged horizontal",side==0?"upper key stations":"lower key stations",horizontal[side],u,o.Method==1,o.Datum==1,side==0?1:-1,anchor);
   foreach(var p in plans){p.Mixed=o.Method==2;result.Dims.AddRange(Geometry.RelieveDenseHorizontal(p,result.View.Attributes.Scale,7));}
  }
  if(o.Template==0)result.Dims=Geometry.MergeWallVertical(result.Dims,u,result.View.Attributes.Scale*o.MergeGap);
  result.Dims=Geometry.MergeNearbyVertical(result.Dims,u,result.View.Attributes.Scale*o.MergeGap);
  result.Notes.Add("Long horizontal chains use relative and absolute dimensions. Dense stations use local relative branches. Compatible nearby verticals are merged. Values display as whole numbers.");
  if(o.FrontOnly&&result.View.ViewType!=D.View.ViewTypes.FrontView)result.Notes.Add("Hole dimensions are disabled outside the front view.");
 }
 static string DimensionSignature(D.StraightDimensionSet s){
  var pts=new List<P2>();G.Vector up=null;var children=s.GetObjects();
  while(children.MoveNext()){var dim=children.Current as D.StraightDimension;if(dim==null)continue;pts.Add(Flat(dim.StartPoint));pts.Add(Flat(dim.EndPoint));if(up==null)up=dim.UpDirection;}
  if(up==null||pts.Count<2)return "EMPTY";
  return Geometry.Signature(pts,new P2(up.Y,-up.X));
 }
 // Dimension points remain in model/view coordinates. Native line placement uses
 // the displayed (shortened) view; map the intended line through Tekla's converter.
 public static double DrawingStation(D.View view,DimPlan plan){
  double station=plan.Points[0].Dot(plan.Up)+plan.Distance*view.Attributes.Scale;
  if(!view.Attributes.Shortening.CutParts&&!view.Attributes.Shortening.CutSkewParts)return station;
  var sheet=view.GetDrawing().GetSheet();var origin=D.Tools.DrawingCoordinateConverter.Convert(view,sheet,new G.Point(0,0,0));
  var dx=D.Tools.DrawingCoordinateConverter.Convert(view,sheet,new G.Point(1,0,0));var dy=D.Tools.DrawingCoordinateConverter.Convert(view,sheet,new G.Point(0,1,0));
  var x=new P2(dx.X-origin.X,dx.Y-origin.Y).Unit();var y=new P2(dy.X-origin.X,dy.Y-origin.Y).Unit();
  var point=plan.Points[0].Plus(plan.Up.Times(station-plan.Points[0].Dot(plan.Up)));
  var shown=D.Tools.DrawingCoordinateConverter.Convert(view,sheet,new G.Point(point.X,point.Y,0));
  var first=D.Tools.DrawingCoordinateConverter.Convert(view,sheet,new G.Point(plan.Points[0].X,plan.Points[0].Y,0));var delta=new P2(shown.X-first.X,shown.Y-first.Y);
  return plan.Points[0].Dot(plan.Up)+(delta.Dot(x)*plan.Up.X+delta.Dot(y)*plan.Up.Y)*view.Attributes.Scale;
 }
 public string Apply(Batch old,Options o,List<D.StraightDimensionSet> createdOut=null){
  var d=Active();if(!d.IsSameDatabaseObject(old.Drawing)||!string.Equals(Model.GetInfo().ModelPath,old.ModelPath,StringComparison.OrdinalIgnoreCase)||old.OptionKey!=o.Key())throw new Exception("The model, drawing or settings changed. Run Auto Dimension again.");
  var fresh=Preview(old.Views.Select(v=>v.View).ToList(),o);
  if(old.Views.Count!=fresh.Views.Count||old.Views.Where((v,i)=>v.Hash!=fresh.Views[i].Hash).Any())throw new Exception("Geometry, views or existing dimensions changed. Run Auto Dimension again.");
  foreach(var view in fresh.Views)foreach(var plan in view.Dims){string issue=Geometry.NativePlanIssue(plan);if(issue!=null)throw new Exception("Dimension preflight: "+ViewLabel(view.View)+" / "+plan.Rule+" / "+plan.Source+". "+issue);}
  var attrs=new D.StraightDimensionSet.StraightDimensionSetAttributes();
  if(!LoadStyle(attrs,o.Attributes))throw new Exception("Dimension attributes not found: "+o.Attributes+". Install the supplied dimension attribute file.");
  attrs.DimensionType=D.DimensionSetBaseAttributes.DimensionTypes.Relative;
  if(o.Sparse)attrs.Placing.Placing=D.DimensionSetBaseAttributes.Placings.Fixed;

  var created=new List<D.StraightDimensionSet>();var log=new StringBuilder();string operation="Prepare native dimensions";
  try{
   foreach(var view in fresh.Views)foreach(var p in view.Dims){
    var dimensionAttributes=new D.StraightDimensionSet.StraightDimensionSetAttributes();if(!LoadStyle(dimensionAttributes,p.ThicknessOnly||p.SuppressPlateSideMarks?"TC_Dim_Thickness_Whole":o.Attributes))throw new Exception("Dimension attributes became unavailable.");
    dimensionAttributes.DimensionType=p.Mixed?D.DimensionSetBaseAttributes.DimensionTypes.RelativeAndAbsolute:D.DimensionSetBaseAttributes.DimensionTypes.Relative;
    dimensionAttributes.Arrowhead.Head=(D.ArrowheadTypes)(-1005);
    dimensionAttributes.Format.Precision=D.DimensionSetBaseAttributes.DimensionValuePrecisions.Whole;
    dimensionAttributes.Format.Format=D.DimensionSetBaseAttributes.DimensionValueFormats.NoDecimals;
    dimensionAttributes.Placing.Placing=D.DimensionSetBaseAttributes.Placings.Fixed;
    var pts=new D.PointList();foreach(P2 q in p.Points)pts.Add(new G.Point(q.X,q.Y,0));
    // Calibrated on installed 2025 SP3: create/read child Distance uses VIEW/model units,
    // despite the bundled XML describing paper mm. Keep plan/UI in paper mm.
    double apiDistance=p.Distance*view.View.Attributes.Scale;
    log.AppendLine("ATTEMPT view="+ViewLabel(view.View)+" rule="+p.Rule+" source="+p.Source+" distance="+N(apiDistance)+" up="+p.Up.X+","+p.Up.Y+" points="+string.Join(";",p.Points.Select(q=>N(q.X)+","+N(q.Y))));
    operation="Create "+ViewLabel(view.View)+" / "+p.Rule+" / "+p.Source;var set=new D.StraightDimensionSetHandler().CreateDimensionSet(view.View,pts,new G.Vector(p.Up.X,p.Up.Y,0),apiDistance,dimensionAttributes);
    if(set==null)throw new Exception("Tekla returned no dimension: "+p.Rule+" / "+p.Source);
    created.Add(set);
    if(createdOut!=null)createdOut.Add(set);
    log.AppendLine("CREATE view="+ViewLabel(view.View)+" id="+"new-set"+" rule="+p.Rule+" source="+p.Source+" signature="+p.Signature());
   }
   operation="Commit created dimensions";if(!d.CommitChanges("TC Auto Dimension 2025"))throw new Exception("Drawing CommitChanges returned false.");
   // Tekla may alter the initial line position despite fixed placing. Correct against the
   // read-back child line station, then verify the final position after a second commit.
   var requested=fresh.Views.SelectMany(v=>v.Dims.Select(p=>new {View=v.View,Plan=p})).ToList();
   for(int i=0;i<created.Count;i++){
    var item=requested[i];operation="Position "+ViewLabel(item.View)+" / "+item.Plan.Rule+" / "+item.Plan.Source;var set=created[i];if(!set.Select())throw new Exception("Cannot read created dimension position.");
    var actualPlan=NativePlan(set,item.View.Attributes.Scale);if(actualPlan==null||actualPlan.Up.Dot(item.Plan.Up)<.999999)throw new Exception("Cannot read created dimension direction.");
    double wanted=DrawingStation(item.View,item.Plan);
    double actual=item.Plan.Points[0].Dot(item.Plan.Up)+set.Distance;double delta=wanted-actual;
    if(Math.Abs(delta)/item.View.Attributes.Scale>.01){var a=set.Attributes;a.Placing.Placing=D.DimensionSetBaseAttributes.Placings.Fixed;set.Attributes=a;set.Distance+=delta;if(!set.Modify())throw new Exception("Could not fix created dimension position.");}
   }
   if(!d.CommitChanges("TC Auto Dimension placement correction"))throw new Exception("Could not commit corrected dimension positions.");
   for(int i=0;i<created.Count;i++){var item=requested[i];if(!created[i].Select())throw new Exception("Cannot verify created dimension position.");var actualPlan=NativePlan(created[i],item.View.Attributes.Scale);double wanted=DrawingStation(item.View,item.Plan);double actual=item.Plan.Points[0].Dot(item.Plan.Up)+created[i].Distance;if(Math.Abs(wanted-actual)/item.View.Attributes.Scale>.1)throw new Exception("Dimension placement readback mismatch: "+item.Plan.Rule+" / "+item.Plan.Source);}
   // Re-enumerate actual drawing objects after commit instead of trusting requested values.
   foreach(var v in fresh.Views){var actual=new List<D.StraightDimensionSet>();var en=v.View.GetAllObjects(typeof(D.StraightDimensionSet));while(en.MoveNext()){var s=en.Current as D.StraightDimensionSet;if(s!=null)actual.Add(s);}
    foreach(var p in v.Dims)if(!actual.Any(s=>o.Sparse?Covers(s,p):DimensionSignature(s)==p.Signature()))throw new Exception("Dimension readback mismatch: "+p.Rule+" / "+p.Source);
   }
   log.AppendLine("SUCCESS: "+created.Count+" dimension sets created and geometry signatures read back. Drawing is NOT saved automatically.");
  }catch(Exception ex){
   log.AppendLine("FAILED AT: "+operation);log.AppendLine("FAILED: "+ex.ToString());int failed=0;
   foreach(var s in created){try{if(!s.Delete())failed++;}catch{failed++;}}
   try{d.CommitChanges("TC Auto Dimension failed-run cleanup");}catch{failed++;}
   log.AppendLine("CLEANUP failures="+failed+" (not a database transaction)");
   string path=WriteReport(old.ModelPath,old.Report()+"\r\n"+log);throw new Exception("Dimensioning failed at "+operation+". Cleanup failures="+failed+".\r\n"+ex.Message+"\r\nReport: "+path,ex);
  }
  string report=WriteReport(old.ModelPath,old.Report()+"\r\n"+log);
  return "Created and verified "+created.Count+" Tekla dimension sets. Review and save the drawing.\r\nReport: "+report;
 }
 public static List<D.DrawingObject> CollectDimensions(D.Drawing drawing){
  var result=new List<D.DrawingObject>();var containers=new List<D.ViewBase>{drawing.GetSheet()};var views=drawing.GetSheet().GetAllViews();
  while(views.MoveNext()){var view=views.Current as D.ViewBase;if(view!=null)containers.Add(view);}
  foreach(var container in containers){var objects=container.GetAllObjects();while(objects.MoveNext()){
   var obj=objects.Current as D.DrawingObject;if(obj==null)continue;var dimension=obj as D.DimensionBase;
   if(dimension!=null){var parent=dimension.GetDimensionSet();if(parent!=null)obj=parent;}
   else if(!(obj is D.DimensionSetBase))continue;
   if(!result.Any(item=>item.IsSameDatabaseObject(obj)))result.Add(obj);
  }}return result;
 }
 public string ClearAllDimensions(){
  var drawing=Active();var targets=CollectDimensions(drawing);int deleted=0;var errors=new List<string>();
  foreach(var target in targets){try{if(target.Delete())deleted++;else errors.Add(target.GetType().Name+": Delete returned false");}catch(Exception ex){errors.Add(target.GetType().Name+": "+ex.Message);}}
  bool committed=drawing.CommitChanges("TC clear ALL drawing dimensions including original dimensions");int remaining=CollectDimensions(drawing).Count;
  string message="All drawing views: deleted "+deleted+" dimensions, including existing dimensions; remaining "+remaining+". Drawing not automatically saved.";
  if(!committed||remaining>0||errors.Count>0)message+="\r\nClear incomplete: committed="+committed+"; failures="+errors.Count+".\r\n"+string.Join("\r\n",errors);
  return message;
 }
 public string CheckDimensions(List<D.View> views,Options options){
  var batch=Preview(views,options);var b=new StringBuilder();
  b.AppendLine("DIMENSION CHECK — read only");b.AppendLine("Drawing: "+batch.Drawing.Mark+" | Template: "+new[]{"Wall frame","Rafter","Column","Straight truss","General"}[options.Template]);
  b.AppendLine("Candidates follow the selected template and rules; this is not a complete fabrication certification.");
  foreach(var v in batch.Views){b.AppendLine();b.AppendLine("VIEW "+v.View.Name+" ("+v.View.ViewType+")");
   b.AppendLine("  Expected chains: "+v.ExpectedDimensions+" | Existing coverage: "+v.CoveredDimensions+" | Missing candidates: "+v.Dims.Count);
   foreach(var p in v.Dims)b.AppendLine("  MISSING: "+p.Rule+" / "+p.Source+" | stations: "+string.Join(", ",p.Points.Select(q=>q.Dot(p.Axis).ToString("0.##",CultureInfo.InvariantCulture))));
   foreach(var n in v.Notes.Where(n=>n.IndexOf("skip",StringComparison.OrdinalIgnoreCase)>=0||n.IndexOf("cropped",StringComparison.OrdinalIgnoreCase)>=0||n.IndexOf("not visible",StringComparison.OrdinalIgnoreCase)>=0||n.IndexOf("no main-part reference",StringComparison.OrdinalIgnoreCase)>=0||n.IndexOf("not checked",StringComparison.OrdinalIgnoreCase)>=0||n.IndexOf("review",StringComparison.OrdinalIgnoreCase)>=0))b.AppendLine("  REVIEW: "+n);
   if(v.ExpectedDimensions==0)b.AppendLine("  REVIEW: no eligible dimension candidates; confirm view coverage and settings.");
  }
  b.AppendLine();b.AppendLine("Projected coverage may hide differences in face/depth. Review holes, slots, marks and dimensions outside selected rules. No drawing objects were changed.");return b.ToString();
 }
 public string RunDirect(List<D.View> views,Options options){var plan=Preview(views,options);if(plan.Views.Sum(v=>v.Dims.Count)==0)return "No new dimensions: existing dimensions cover the geometry, or no eligible geometry was found.\r\n"+plan.Report();return Apply(plan,options)+"\r\n"+plan.Report();}
 DimPlan NativePlan(D.StraightDimensionSet set,double scale){
  P2 axis;var points=DimensionPoints(set,out axis);if(axis==null||points.Count<2)return null;var en=set.GetObjects();D.StraightDimension first=null;while(en.MoveNext()){first=en.Current as D.StraightDimension;if(first!=null)break;}if(first==null)return null;
  var up=new P2(first.UpDirection.X,first.UpDirection.Y).Unit();var pts=Geometry.Unique(points,axis);double station=Flat(first.StartPoint).Dot(up)+first.Distance;var attrs=set.Attributes;
  return new DimPlan{Rule="Existing dimension",Source="native",Axis=axis,Up=up,Points=pts,Distance=(station-pts[0].Dot(up))/scale,FontPaper=attrs.Text.Font.Height,Mixed=attrs.DimensionType==D.DimensionSetBaseAttributes.DimensionTypes.RelativeAndAbsolute,Local=pts.Count==2&&attrs.DimensionType==D.DimensionSetBaseAttributes.DimensionTypes.Relative};
 }
 List<AnnotationObstacle> AnnotationObstacles(D.View view,out int failed){
  var result=new List<AnnotationObstacle>();int errors=0;var objects=view.GetAllObjects(new[]{typeof(D.MarkBase),typeof(D.Text)});
  while(objects.MoveNext()){
   var mark=objects.Current as D.MarkBase;var text=objects.Current as D.Text;if(mark==null&&text==null)continue;if(mark!=null&&mark.Hideable.IsHidden)continue;
   try{var box=mark!=null?mark.GetAxisAlignedBoundingBox():text.GetAxisAlignedBoundingBox();if(box!=null&&box.LowerLeft!=null&&box.UpperRight!=null&&box.Width>0&&box.Height>0)result.Add(AnnotationObstacle.Box(Flat(box.LowerLeft),Flat(box.UpperRight),mark!=null?"mark":"text"));else errors++;}catch{errors++;}
   try{var children=mark!=null?mark.GetObjects():text.GetObjects();while(children.MoveNext()){var leader=children.Current as D.LeaderLine;if(leader==null)continue;var points=new List<G.Point>();if(leader.StartPoint!=null)points.Add(leader.StartPoint);foreach(object point in leader.ElbowPoints){var pt=point as G.Point;if(pt!=null)points.Add(pt);}if(leader.EndPoint!=null)points.Add(leader.EndPoint);for(int i=1;i<points.Count;i++)result.Add(AnnotationObstacle.Line(Flat(points[i-1]),Flat(points[i]),"leader"));}}catch{errors++;}
  }failed=errors;return result;
 }
 void AvoidCollisions(ViewPlan result,List<D.StraightDimensionSet> existing,Options options){
  double scale=result.View.Attributes.Scale;var obstacles=existing.Select(s=>NativePlan(s,scale)).Where(p=>p!=null).ToList();
  var style=new D.StraightDimensionSet.StraightDimensionSetAttributes();if(LoadStyle(style,options.Attributes))foreach(var plan in result.Dims)plan.FontPaper=style.Text.Font.Height;
  int failures=0;var annotations=options.AvoidAnnotations?AnnotationObstacles(result.View,out failures):new List<AnnotationObstacle>();int unresolved;int moved=DimensionCollision.Resolve(result.Dims,obstacles,annotations,scale,options.Gap,out unresolved);
  result.Notes.Add("Collision check: "+moved+" dimensions moved; "+unresolved+" unresolved. "+(options.AvoidAnnotations?annotations.Count+" annotation obstacles; "+failures+" unreadable annotation items.":"Mark and leader avoidance is off; review them manually."));
 }
 public string ReflowDimensions(List<D.View> views,Options options,List<D.StraightDimensionSet> only=null){
  var drawing=Active();if(views.Count==0)throw new Exception("Select views to arrange.");existingByView.Clear();coverage.Clear();int moved=0,unresolvedTotal=0,annotationFailures=0;var restore=new List<Action>();
  try{foreach(var view in views){if(!view.Select()||!view.GetDrawing().IsSameDatabaseObject(drawing))throw new Exception("View does not belong to this drawing. Refresh views.");double scale=view.Attributes.Scale;var sets=Existing(view);var map=new Dictionary<DimPlan,D.StraightDimensionSet>();var fixedPlans=new List<DimPlan>();
    foreach(var set in sets){var plan=NativePlan(set,scale);if(plan==null)continue;if(only==null||only.Any(s=>s.IsSameDatabaseObject(set)))map[plan]=set;else fixedPlans.Add(plan);}
    var before=map.ToDictionary(k=>k.Key,k=>k.Key.Distance);int annotationErrors=0;var annotations=options.AvoidAnnotations?AnnotationObstacles(view,out annotationErrors):new List<AnnotationObstacle>();int unresolved;DimensionCollision.Resolve(map.Keys.ToList(),fixedPlans,annotations,scale,options.Gap,out unresolved);unresolvedTotal+=unresolved;annotationFailures+=annotationErrors;
    foreach(var pair in map){double delta=pair.Key.Distance-before[pair.Key];if(Math.Abs(delta)<.001)continue;var set=pair.Value;double distance=set.Distance;var attrs=set.Attributes;var placing=attrs.Placing.Placing;string signature=DimensionSignature(set);
     restore.Add(delegate{set.Distance=distance;var original=set.Attributes;original.Placing.Placing=placing;set.Attributes=original;set.Modify();});
     attrs.Placing.Placing=D.DimensionSetBaseAttributes.Placings.Fixed;set.Attributes=attrs;set.Distance=distance+delta*scale;if(!set.Modify())throw new Exception("Tekla rejected the dimension move.");
     if(!set.Select()||DimensionSignature(set)!=signature)throw new Exception("Dimension points changed after moving.");var read=NativePlan(set,scale);double expected=pair.Key.Points[0].Dot(pair.Key.Up)+pair.Key.Distance*scale,actual=read.Points[0].Dot(read.Up)+read.Distance*scale;if(Math.Abs(actual-expected)/scale>.1)throw new Exception("Dimension line position did not match after moving.");moved++;
    }
   }if(!drawing.CommitChanges("TC dimension collision reflow"))throw new Exception("Could not commit collision reflow.");}
  catch{foreach(var undo in restore.AsEnumerable().Reverse())try{undo();}catch{}drawing.CommitChanges("TC dimension reflow rollback");throw;}
  return "Moved and verified "+moved+" straight dimension sets; measurement points and styles preserved. Drawing not saved.\r\nUnresolved clashes (movement limited): "+unresolvedTotal+". "+(options.AvoidAnnotations?"Unreadable annotation boxes/children: "+annotationFailures+".":"Mark and leader avoidance is off; review manually.")+" Text bounds are estimated; review other symbols.";
 }
 public string CleanThicknessMarks(List<D.View> views,Options options){
  var batch=Preview(views,options);var restore=new List<Action>();int changed=0;
  try{foreach(var view in batch.Views){var plates=view.Parts.Where(p=>p.PlateThickness>0).Select(p=>new ThicknessOutline{Thickness=p.PlateThickness,Points=p.Flat}).ToList();
    foreach(var set in Existing(view.View)){if(set.Attributes.DimensionType!=D.DimensionSetBaseAttributes.DimensionTypes.Relative)continue;P2 axis;var points=DimensionPoints(set,out axis);if(axis==null||Geometry.ThicknessIntervals(points,axis,plates)==0)continue;
     var original=set.Attributes;double distance=set.Distance;string signature=DimensionSignature(set);var before=NativePlan(set,view.View.Attributes.Scale);double station=before.Points[0].Dot(before.Up)+before.Distance*view.View.Attributes.Scale;
     var plain=WithoutPlateSideMarks(original);restore.Add(delegate{set.Attributes=original;set.Distance=distance;set.Modify();});set.Attributes=plain;set.Distance=distance;
     if(!set.Modify()||!set.Select())throw new Exception("Tekla rejected the thickness mark cleanup.");var after=NativePlan(set,view.View.Attributes.Scale);
     if(DimensionSignature(set)!=signature||Math.Abs(set.Distance-distance)>.001||Math.Abs(after.Points[0].Dot(after.Up)+after.Distance*view.View.Attributes.Scale-station)>.001)throw new Exception("Thickness cleanup changed dimension geometry; changes were rolled back.");changed++;
    }
   }if(!batch.Drawing.CommitChanges("TC remove redundant thickness side marks"))throw new Exception("Could not commit thickness mark cleanup.");
  }catch{foreach(var undo in restore.AsEnumerable().Reverse())try{undo();}catch{}batch.Drawing.CommitChanges("TC thickness mark cleanup rollback");throw;}
  return "Cleaned "+changed+" relative dimension chains with verified model plate thickness. Measurement points and line positions preserved. Drawing not saved.\r\nTekla controls side marks per chain: the matching chain uses no side marks; other chains keep their existing styles.";
 }
 static D.StraightDimensionSet.StraightDimensionSetAttributes WithoutPlateSideMarks(D.StraightDimensionSet.StraightDimensionSetAttributes original){
  var result=new D.StraightDimensionSet.StraightDimensionSetAttributes();if(!LoadStyle(result,"TC_Dim_Thickness_Whole"))throw new Exception("Install the supplied no-side-mark thickness style first.");
  // PlateSideMarkType is a native style setting with no public API property.
  // Keep that loaded setting while preserving every exposed managed property.
  foreach(var property in original.GetType().GetProperties(System.Reflection.BindingFlags.Public|System.Reflection.BindingFlags.Instance).Where(p=>p.CanRead&&p.CanWrite&&p.GetIndexParameters().Length==0))property.SetValue(result,property.GetValue(original,null),null);
  return result;
 }
 static bool LoadStyle(D.StraightDimensionSet.StraightDimensionSetAttributes attrs,string name){if(attrs.LoadAttributes(name))return true;foreach(string folder in new[]{AppDomain.CurrentDomain.BaseDirectory,Path.GetFullPath(Path.Combine(AppDomain.CurrentDomain.BaseDirectory,".."))}){string path=Path.Combine(folder,name+".dim");if(File.Exists(path)&&attrs.LoadAttributes(path))return true;}return false;}
 public string MergeSelectedVertical(Options o,List<D.StraightDimensionSet> createdOut=null){
  var drawing=Active();var selection=Handler.GetDrawingObjectSelector().GetSelected();var sets=new List<D.StraightDimensionSet>();
  while(selection.MoveNext()){var set=selection.Current as D.StraightDimensionSet;var child=selection.Current as D.StraightDimension;if(set==null&&child!=null)set=child.GetDimensionSet() as D.StraightDimensionSet;if(set!=null&&!sets.Any(s=>s.IsSameDatabaseObject(set)))sets.Add(set);}
  var plans=new List<DimPlan>();var sources=new Dictionary<string,D.StraightDimensionSet>();D.View view=null;
  for(int i=0;i<sets.Count;i++){var set=sets[i];var currentView=set.GetView() as D.View;if(currentView==null)continue;if(view!=null&&!view.IsSameDatabaseObject(currentView))throw new Exception("Select vertical dimensions in the same view.");view=currentView;
   P2 axis;var points=DimensionPoints(set,out axis);if(axis==null||Math.Abs(axis.Y)<.999999)continue;
   var children=set.GetObjects();D.StraightDimension first=null;while(children.MoveNext()){first=children.Current as D.StraightDimension;if(first!=null)break;}if(first==null)continue;
   var up=new P2(first.UpDirection.X,first.UpDirection.Y).Unit();double lineX=first.StartPoint.X+up.X*first.Distance;string key="s"+i;
   plans.Add(new DimPlan{Rule="Selected vertical",Source=key,Axis=new P2(0,1),Up=up,Points=Geometry.Unique(points,new P2(0,1)),Local=true,DatumLevel=points.Min(p=>p.Y),PlacementStation=lineX,LayoutOutline=new List<P2>{new P2(lineX,points.Min(p=>p.Y)),new P2(lineX,points.Max(p=>p.Y))}});sources[key]=set;
  }
  if(plans.Count<2)throw new Exception("Select at least two vertical dimension sets in Tekla first.");
  if(o.Template==0)plans=Geometry.MergeWallVertical(plans,new P2(1,0),view.Attributes.Scale*o.MergeGap);
  var merged=Geometry.MergeNearbyVertical(plans,new P2(1,0),view.Attributes.Scale*o.MergeGap).Where(p=>p.Source.Contains(" + ")).ToList();if(merged.Count==0)return "No selected verticals meet the proximity and datum rules. Adjust the merge distance if needed.";
  var participating=merged.SelectMany(p=>p.Source.Split(new[]{" + "},StringSplitOptions.None)).Distinct().Select(key=>sources[key]).ToList();
  foreach(var plan in merged)plan.Distance=(plan.PlacementStation*plan.Up.X-plan.Points[0].Dot(plan.Up))/view.Attributes.Scale;
  var obstacles=Existing(view).Where(set=>!participating.Any(source=>source.IsSameDatabaseObject(set))).Select(set=>NativePlan(set,view.Attributes.Scale)).Where(plan=>plan!=null).ToList();int annotationErrorsMerge=0;var annotationMerge=o.AvoidAnnotations?AnnotationObstacles(view,out annotationErrorsMerge):new List<AnnotationObstacle>();int unresolvedMerge;DimensionCollision.Resolve(merged,obstacles,annotationMerge,view.Attributes.Scale,o.Gap,out unresolvedMerge);
  var created=new List<D.StraightDimensionSet>();bool removalStarted=false;int failures=0;
  try{
   foreach(var p in merged){var attributes=new D.StraightDimensionSet.StraightDimensionSetAttributes();if(!LoadStyle(attributes,o.Attributes))throw new Exception("The dimension attribute file was not found.");attributes.DimensionType=D.DimensionSetBaseAttributes.DimensionTypes.Relative;attributes.Arrowhead.Head=(D.ArrowheadTypes)(-1005);attributes.Format.Precision=D.DimensionSetBaseAttributes.DimensionValuePrecisions.Whole;attributes.Format.Format=D.DimensionSetBaseAttributes.DimensionValueFormats.NoDecimals;attributes.Placing.Placing=D.DimensionSetBaseAttributes.Placings.Fixed;
    var pts=new D.PointList();foreach(var point in p.Points)pts.Add(new G.Point(point.X,point.Y,0));double distance=p.Distance*view.Attributes.Scale;
    var set=new D.StraightDimensionSetHandler().CreateDimensionSet(view,pts,new G.Vector(p.Up.X,p.Up.Y,0),distance,attributes);if(set==null)throw new Exception("Could not create the merged dimension; originals retained.");created.Add(set);if(createdOut!=null)createdOut.Add(set);
   }
   if(!drawing.CommitChanges("TC selected vertical merge - create"))throw new Exception("Could not commit the merged dimension.");
   for(int i=0;i<created.Count;i++){if(!created[i].Select()||DimensionSignature(created[i])!=Geometry.Signature(merged[i].Points,merged[i].Axis))throw new Exception("Merged dimension readback mismatch; originals retained.");}
   removalStarted=true;foreach(var key in merged.SelectMany(p=>p.Source.Split(new[]{" + "},StringSplitOptions.None)).Distinct())if(!sources[key].Delete())failures++;
   if(!drawing.CommitChanges("TC selected vertical merge - replace selected sources"))failures++;
   string message="Merged "+merged.Sum(p=>p.Source.Split(new[]{" + "},StringSplitOptions.None).Length)+" selected vertical sets into "+merged.Count+" chains. Unselected dimensions were not changed. Drawing not saved.";
   if(annotationErrorsMerge>0)message+=" Could not read "+annotationErrorsMerge+" annotation boxes/children; review manually.";
   if(unresolvedMerge>0)message+=" Remaining: "+unresolvedMerge+" estimated clashes to review.";
   if(failures>0)message+=" Could not remove or commit "+failures+" originals. Check for duplicates.";WriteReport(Model.GetInfo().ModelPath,message+"\r\n"+string.Join("\r\n",merged.Select(p=>p.Source+" "+p.Signature())));return message;
  }catch{if(!removalStarted){foreach(var s in created){try{s.Delete();}catch{}}drawing.CommitChanges("TC selected merge failed-create cleanup");}throw;}
 }
 public static string WriteReport(string modelPath,string content){
  string folder=Path.Combine(modelPath,"attributes","TC_AutoDimension_Reports");
  try{Directory.CreateDirectory(folder);string f=Path.Combine(folder,DateTime.Now.ToString("yyyyMMdd-HHmmss-fff")+".txt");File.WriteAllText(f,content,Encoding.UTF8);return f;}
  catch(Exception ex){try{string fallback=Path.Combine(Path.GetTempPath(),"TC_AutoDimension_Reports");Directory.CreateDirectory(fallback);string f=Path.Combine(fallback,DateTime.Now.ToString("yyyyMMdd-HHmmss-fff")+".txt");File.WriteAllText(f,content+"\r\nModel report folder unavailable: "+ex.Message,Encoding.UTF8);return f+" (model folder unavailable; saved to temp)";}catch(Exception fallbackError){return "Could not write report: "+fallbackError.Message;}}
 }
}

public sealed class DrawingChoice {public D.Drawing Drawing;public bool Checked;public string Status="",Message="";public string Label {get{return Drawing.Mark+" "+Drawing.Name;}}}
public sealed class DrawingBatchRunner {
 public string LastReportPath="",RestoreMessage="";
 public readonly Engine Engine=new Engine();public string ModelPath {get{return Engine.Model.GetInfo().ModelPath;}}
 static bool Supported(D.Drawing drawing){return drawing is D.AssemblyDrawing||drawing is D.SinglePartDrawing||drawing is D.GADrawing||drawing is D.CastUnitDrawing;}
 public List<DrawingChoice> Load(bool selected,int type){
  if(!Engine.Model.GetConnectionStatus()||!Engine.Handler.GetConnectionStatus())throw new Exception("Open a Tekla Structures 2025 model first.");
  var result=new List<DrawingChoice>();var en=selected?Engine.Handler.GetDrawingSelector().GetSelected():Engine.Handler.GetDrawings();
  while(en.MoveNext()){var d=en.Current as D.Drawing;if(d==null||!Supported(d))continue;if(type==1&&!(d is D.AssemblyDrawing)||type==2&&!(d is D.SinglePartDrawing)||type==3&&!(d is D.GADrawing)||type==4&&!(d is D.CastUnitDrawing))continue;if(selected&&result.Any(x=>x.Drawing.IsSameDatabaseObject(d)))continue;result.Add(new DrawingChoice{Drawing=d,Checked=selected,Status=d.UpToDateStatus.ToString()});}
  return result.OrderBy(x=>x.Drawing.Mark,StringComparer.OrdinalIgnoreCase).ToList();
 }
 public static string BlockedReason(D.Drawing d){if(!Supported(d))return "Unsupported drawing type.";if(d.IsLocked||d.IsFrozen||d.IsIssued||d.IsReadyForIssue)return "Locked, frozen, issued or ready for issue.";if(d.UpToDateStatus!=D.DrawingUpToDateStatus.DrawingIsUpToDate)return "Update/check drawing first: "+d.UpToDateStatus;return null;}
 public static bool IncludeView(D.View view,int scope,bool sections){bool section=view.ViewType==D.View.ViewTypes.SectionView||view.ViewType==D.View.ViewTypes.EndView;if(section&&!sections)return false;return scope==0||scope==1&&(view.ViewType==D.View.ViewTypes.FrontView||view.ViewType==D.View.ViewTypes.TopView)||scope==2&&view.ViewType==D.View.ViewTypes.FrontView||scope==3&&section;}
 public List<DrawingBatchResult> Run(List<DrawingChoice> choices,Options options,int scope,bool continueOnError,Func<bool> cancel,Action<int,int,string> progress,out string reportPath){
  if(choices.Count==0)throw new Exception("Select drawings for the batch.");if(scope<0||scope>3)throw new Exception("Choose a valid batch view scope.");
  var unique=new List<DrawingChoice>();foreach(var c in choices)if(!unique.Any(x=>x.Drawing.IsSameDatabaseObject(c.Drawing)))unique.Add(c);
  LastReportPath="";RestoreMessage="";string model=ModelPath;var handler=Engine.Handler;var original=handler.GetActiveDrawing();bool leaveOpen=false;var log=new StringBuilder("DRAWING BATCH\r\nModel: "+model+"\r\nStarted: "+DateTime.Now.ToString("s")+"\r\nSame settings for all drawings; existing dimensions retained.\r\n");
  var frozen=new Options{Template=options.Template,Axes=options.Axes,EdgeFace=options.EdgeFace,HoleFace=options.HoleFace,EdgeMode=options.EdgeMode,Method=options.Method,Datum=options.Datum,Side=options.Side,Rules=(bool[])options.Rules.Clone(),Offset=options.Offset,Gap=options.Gap,Attributes=options.Attributes,NameFilter=options.NameFilter,Sparse=options.Sparse,FrontOnly=options.FrontOnly,AvoidAnnotations=options.AvoidAnnotations,Sections=options.Sections,MergeGap=options.MergeGap,LocalOffset=options.LocalOffset,VerticalDatum=options.VerticalDatum};
  Action<D.Drawing> guard=expected=>{if(!Engine.Model.GetConnectionStatus()||!handler.GetConnectionStatus()||!string.Equals(ModelPath,model,StringComparison.OrdinalIgnoreCase)){leaveOpen=true;throw new DrawingBatchAbort("Model changed or connection lost. Batch stopped; current drawing left open.");}var active=handler.GetActiveDrawing();if(expected!=null&&(active==null||!active.IsSameDatabaseObject(expected))){leaveOpen=true;throw new DrawingBatchAbort("Active drawing changed unexpectedly. Batch stopped without closing it.");}};
  Action<bool> close=save=>{if(!handler.CloseActiveDrawing(save)){leaveOpen=true;throw new DrawingBatchAbort("Could not close drawing. Batch stopped; current drawing left open.");}};
  var tasks=unique.Select((c,i)=>new DrawingBatchTask{Index=i,Label=c.Label}).ToList();List<DrawingBatchResult> results=null;
  try{
   guard(null);if(original!=null){if(!handler.SaveActiveDrawing()){leaveOpen=true;throw new DrawingBatchAbort("Could not save the open drawing before batch; no drawing was switched.");}guard(null);if(handler.GetActiveDrawing()!=null){guard(original);close(false);}log.AppendLine("Saved the originally open drawing before switching.");}
   results=DrawingBatchQueue.Run(tasks,task=>{
    var item=unique[task.Index];guard(null);if(handler.GetActiveDrawing()!=null){leaveOpen=true;throw new DrawingBatchAbort("A drawing was opened outside this batch. Batch stopped without closing it.");}
    string blocked=BlockedReason(item.Drawing);if(blocked!=null)return new DrawingBatchResult{Label=task.Label,Status="Skipped",Message=blocked};
    if(progress!=null)progress(task.Index,unique.Count,"Opening "+task.Label);guard(null);if(handler.GetActiveDrawing()!=null){leaveOpen=true;throw new DrawingBatchAbort("Active drawing changed while opening a queued drawing.");}
    try{
     if(!handler.SetActiveDrawing(item.Drawing,false))throw new Exception("Tekla could not open this drawing.");guard(item.Drawing);
     var eng=new Engine();var selected=eng.AvailableViews().Where(v=>IncludeView(v,scope,frozen.Sections)).ToList();if(selected.Count==0){close(false);return new DrawingBatchResult{Label=task.Label,Status="Skipped",Message="No views match the batch scope."};}
     var batch=eng.Preview(selected,frozen);int count=batch.Views.Sum(v=>v.Dims.Count);log.AppendLine(batch.Report());if(count==0){guard(item.Drawing);close(false);return new DrawingBatchResult{Label=task.Label,Status="Unchanged",Message="Existing dimensions cover the selected rules, or no eligible geometry."};}
     log.AppendLine(eng.Apply(batch,frozen));guard(item.Drawing);
     if(!handler.SaveActiveDrawing()){leaveOpen=true;throw new DrawingBatchAbort("Dimensions created but SAVE FAILED. Current drawing left open for recovery; batch stopped.");}guard(null);if(handler.GetActiveDrawing()!=null){guard(item.Drawing);close(false);}
     return new DrawingBatchResult{Label=task.Label,Status="Saved",Created=count,Message="Created and verified "+count+" dimension sets; saved."};
    }catch(DrawingBatchAbort){throw;}catch(Exception){guard(null);var active=handler.GetActiveDrawing();if(active!=null){guard(item.Drawing);close(false);}throw;}
   },cancel,continueOnError,(completed,row)=>{var item=unique[completed-1];item.Status=row.Status;item.Message=row.Message;log.AppendLine(row.Label+" | "+row.Status+" | "+row.Message);if(progress!=null)progress(completed,unique.Count,row.Label+": "+row.Status);});
  }finally{
   if(!leaveOpen)try{guard(null);if(handler.GetActiveDrawing()!=null){leaveOpen=true;RestoreMessage="RESTORE: unexpected active drawing left open.";}else if(original!=null){RestoreMessage=handler.SetActiveDrawing(original,true)?"Restored the originally open drawing.":"RESTORE FAILED: could not reopen original drawing.";}else RestoreMessage="Restored model mode (no original drawing was open).";}catch(Exception ex){RestoreMessage="RESTORE FAILED: "+ex.Message;}else RestoreMessage="Original drawing not restored: current state left open for recovery.";
   log.AppendLine(RestoreMessage);log.AppendLine("Finished: "+DateTime.Now.ToString("s"));reportPath=LastReportPath=Engine.WriteReport(model,log.ToString());
  }
  return results;
 }
}

public sealed class DrawingBatchForm:Form {
 readonly Options options;DrawingBatchRunner runner;List<DrawingChoice> choices=new List<DrawingChoice>();bool loading,running,stop;
 readonly DataGridView grid=new DataGridView();readonly ComboBox type=new ComboBox(),scope=new ComboBox();readonly TextBox search=new TextBox(),log=new TextBox();readonly ProgressBar progress=new ProgressBar();readonly Label status=new Label();readonly Button start=new Button(),cancel=new Button();readonly CheckBox continueErrors=new CheckBox();readonly FlowLayoutPanel tools=new FlowLayoutPanel();
 public DrawingBatchForm(Options selectedOptions,bool offline=false){
  options=selectedOptions;Text="TC Auto Dimension | Batch Drawings  v1.16.1";Size=new Size(1120,780);MinimumSize=new Size(920,640);StartPosition=FormStartPosition.CenterParent;Font=new Font("Segoe UI",9);BackColor=Color.FromArgb(248,250,252);
  var panel=new TableLayoutPanel{Dock=DockStyle.Fill,Padding=new Padding(18),ColumnCount=1,RowCount=6};panel.RowStyles.Add(new RowStyle(SizeType.Absolute,76));panel.RowStyles.Add(new RowStyle(SizeType.Absolute,84));panel.RowStyles.Add(new RowStyle(SizeType.Percent,65));panel.RowStyles.Add(new RowStyle(SizeType.Percent,35));panel.RowStyles.Add(new RowStyle(SizeType.Absolute,26));panel.RowStyles.Add(new RowStyle(SizeType.Absolute,52));Controls.Add(panel);
  panel.Controls.Add(new Label{Text="BATCH DIMENSIONING\r\nSame template and global rules for every checked drawing. Per-part overrides are excluded.\r\nBatch saves the open drawing before switching, saves each successful drawing, then restores your starting view.",Dock=DockStyle.Fill,AutoSize=true,ForeColor=Color.FromArgb(26,48,70)},0,0);
  tools.Dock=DockStyle.Fill;tools.WrapContents=true;panel.Controls.Add(tools,0,1);type.DropDownStyle=ComboBoxStyle.DropDownList;type.Width=155;type.Items.AddRange(new[]{"All supported types","Assembly drawings","Single part drawings","GA drawings","Cast unit drawings"});type.SelectedIndex=1;tools.Controls.Add(type);
  var selected=new Button{Text="From Document Manager",AutoSize=true};var model=new Button{Text="Load model drawings",AutoSize=true};var all=new Button{Text="Select all visible",AutoSize=true};var none=new Button{Text="Clear drawing selection",AutoSize=true};tools.Controls.AddRange(new Control[]{selected,model,all,none,new Label{Text="Filter",AutoSize=true,Margin=new Padding(10,8,3,0)},search});search.Width=180;
  scope.DropDownStyle=ComboBoxStyle.DropDownList;scope.Width=190;scope.Items.AddRange(new[]{"All drawing views","Front and top views","Front views only","Section / end views only"});scope.SelectedIndex=0;tools.Controls.Add(scope);continueErrors.Text="Continue after drawing errors";continueErrors.Checked=true;continueErrors.AutoSize=true;tools.Controls.Add(continueErrors);
  grid.Dock=DockStyle.Fill;grid.AllowUserToAddRows=false;grid.AllowUserToDeleteRows=false;grid.RowHeadersVisible=false;grid.AutoSizeColumnsMode=DataGridViewAutoSizeColumnsMode.Fill;grid.BackgroundColor=Color.White;grid.SelectionMode=DataGridViewSelectionMode.FullRowSelect;grid.Columns.Add(new DataGridViewCheckBoxColumn{Name="Use",HeaderText="Use",FillWeight=20});foreach(string name in new[]{"Mark","Type","Name","Status","Result"})grid.Columns.Add(new DataGridViewTextBoxColumn{Name=name,ReadOnly=true,FillWeight=name=="Result"?230:100});panel.Controls.Add(grid,0,2);
  grid.CurrentCellDirtyStateChanged+=delegate{if(grid.IsCurrentCellDirty)grid.CommitEdit(DataGridViewDataErrorContexts.Commit);};grid.CellValueChanged+=(s,e)=>{if(!loading&&e.RowIndex>=0&&e.ColumnIndex==0){var row=grid.Rows[e.RowIndex];((DrawingChoice)row.Tag).Checked=Convert.ToBoolean(row.Cells[0].Value);UpdateCount();}};
  log.Multiline=true;log.ReadOnly=true;log.ScrollBars=ScrollBars.Both;log.WordWrap=false;log.Dock=DockStyle.Fill;log.Font=new Font("Consolas",9);log.Text="Choose drawings from Document Manager or load a drawing list. Existing dimensions are retained.\r\nLocked/frozen/issued/ready drawings and drawings needing updates are skipped. Batch does not force-open or update drawings.";panel.Controls.Add(log,0,3);progress.Dock=DockStyle.Fill;panel.Controls.Add(progress,0,4);
  var actions=new FlowLayoutPanel{Dock=DockStyle.Fill};start.Text="Start batch && save";start.AutoSize=true;start.Height=36;start.BackColor=Color.FromArgb(15,118,110);start.ForeColor=Color.White;cancel.Text="Stop after current drawing";cancel.AutoSize=true;cancel.Enabled=false;status.AutoSize=true;status.Margin=new Padding(10,10,0,0);actions.Controls.AddRange(new Control[]{start,cancel,status});panel.Controls.Add(actions,0,5);
  selected.Click+=delegate{LoadDrawings(true);};model.Click+=delegate{LoadDrawings(false);};all.Click+=delegate{foreach(DataGridViewRow row in grid.Rows)row.Cells[0].Value=true;UpdateCount();};none.Click+=delegate{foreach(var c in choices)c.Checked=false;Render();};search.TextChanged+=delegate{if(!running)Render();};start.Click+=delegate{RunBatch();};cancel.Click+=delegate{stop=true;cancel.Enabled=false;status.Text="Stopping after current drawing...";};
  FormClosing+=(s,e)=>{if(running){stop=true;e.Cancel=true;status.Text="Stopping after current drawing...";}};if(!offline)Shown+=delegate{LoadDrawings(true);};UpdateCount();
 }
 void UpdateCount(){status.Text=choices.Count(c=>c.Checked)+" selected / "+choices.Count+" loaded";}
 void Render(){loading=true;try{grid.Rows.Clear();string term=search.Text.Trim();foreach(var c in choices.Where(c=>term.Length==0||(c.Label+" "+c.Drawing.GetType().Name).IndexOf(term,StringComparison.OrdinalIgnoreCase)>=0)){int i=grid.Rows.Add(c.Checked,c.Drawing.Mark,c.Drawing.GetType().Name,c.Drawing.Name,c.Status,c.Message);grid.Rows[i].Tag=c;}}finally{loading=false;}UpdateCount();}
 void LoadDrawings(bool selected){try{UseWaitCursor=true;if(runner==null)runner=new DrawingBatchRunner();choices=runner.Load(selected,type.SelectedIndex);Render();log.Text="Loaded "+choices.Count+" drawings from "+(selected?"Document Manager selection":"model")+". "+(selected&&choices.Count==0?"Select rows in Document Manager and click From Document Manager, or use Load model drawings.":"Check the drawings to process, then click Start batch & save.");}catch(Exception ex){log.Text=ex.Message;}finally{UseWaitCursor=false;}}
 void RunBatch(){
  grid.EndEdit();var selected=choices.Where(c=>c.Checked).ToList();if(selected.Count==0){log.Text="Select at least one drawing.";return;}if(runner==null)runner=new DrawingBatchRunner();running=true;stop=false;tools.Enabled=false;grid.Enabled=false;start.Enabled=false;cancel.Enabled=true;progress.Maximum=selected.Count;progress.Value=0;log.Clear();
  try{string path;var results=runner.Run(selected,options,scope.SelectedIndex,continueErrors.Checked,()=>stop,(done,total,message)=>{progress.Value=Math.Min(done,total);status.Text=done+" / "+total+"  "+message;foreach(DataGridViewRow row in grid.Rows){var c=(DrawingChoice)row.Tag;row.Cells["Status"].Value=c.Status;row.Cells["Result"].Value=c.Message;}log.AppendText(message+"\r\n");Application.DoEvents();},out path);log.AppendText("\r\nSaved: "+results.Count(r=>r.Status=="Saved")+" | Unchanged: "+results.Count(r=>r.Status=="Unchanged")+" | Skipped: "+results.Count(r=>r.Status=="Skipped")+" | Failed: "+results.Count(r=>r.Status=="Failed")+" | Not run: "+results.Count(r=>r.Status=="Not run")+"\r\n"+runner.RestoreMessage+"\r\nReport: "+path+"\r\nReview saved drawings before fabrication.");}
  catch(Exception ex){log.AppendText("\r\nBatch stopped: "+ex.Message+"\r\n"+runner.RestoreMessage+"\r\nReport: "+runner.LastReportPath);}finally{running=false;tools.Enabled=true;grid.Enabled=true;start.Enabled=true;cancel.Enabled=false;status.Text=stop?"Stopped":"Batch finished";}
 }
}

public sealed class ViewItem { public D.View View;public override string ToString(){return View.ViewType+" "+View.Name+"  ["+Engine.ViewLabel(View)+"]  1:"+View.Attributes.Scale;} }
public sealed class DimensionForm:Form {
 readonly ComboBox template=new ComboBox(),axes=new ComboBox(),edgeFace=new ComboBox(),holeFace=new ComboBox(),edgeMode=new ComboBox(),method=new ComboBox(),datum=new ComboBox(),side=new ComboBox();
 readonly CheckBox custom=new CheckBox(),sparse=new CheckBox(),frontOnly=new CheckBox(),sections=new CheckBox(),avoidAnnotations=new CheckBox();readonly CheckedListBox rules=new CheckedListBox(),views=new CheckedListBox();
 readonly ComboBox verticalDatum=new ComboBox();readonly NumericUpDown localOffset=new NumericUpDown(),mergeGap=new NumericUpDown();
 readonly Dictionary<int,int> edgeOverrides=new Dictionary<int,int>();List<PartData> partRows=new List<PartData>();
 readonly TextBox attributes=new TextBox(),filter=new TextBox(),report=new TextBox();
 readonly NumericUpDown offset=new NumericUpDown(),gap=new NumericUpDown();
 readonly Button refresh=new Button(),apply=new Button();
 Engine engine;bool loading;
 static readonly string[] Labels={"Main part overall length (U)","Assembly envelope (U + V)","Attached part edges (U)","Attached part edges (V)","Main part hole centers (U)","Main part hole centers (V)","Attached part hole centers (U)","Attached part hole centers (V)","Bolt group pitch (U + V)"};
 public DimensionForm(bool offline=false){
  Text="TC Auto Dimension | Fabrication Drawings  v1.16.1";Size=new Size(1220,900);MinimumSize=new Size(1000,740);StartPosition=FormStartPosition.CenterScreen;Font=new Font("Segoe UI",9);AutoScaleMode=AutoScaleMode.Dpi;
  var split=new SplitContainer{Dock=DockStyle.Fill,FixedPanel=FixedPanel.Panel1};Controls.Add(split);split.SplitterDistance=480;split.BackColor=Color.FromArgb(228,233,238);split.SplitterWidth=1;split.Panel1.BackColor=Color.FromArgb(248,250,252);split.Panel2.BackColor=Color.White;
  var left=new TableLayoutPanel{Dock=DockStyle.Fill,ColumnCount=2,AutoScroll=true,Padding=new Padding(18,14,18,20)};left.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute,180));left.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,100));split.Panel1.Controls.Add(left);
  Action<string,Control> row=(label,c)=>{int n=left.RowCount++;left.RowStyles.Add(new RowStyle(SizeType.AutoSize));var l=new Label{Text=label,AutoSize=true,ForeColor=Color.FromArgb(71,85,105),Margin=new Padding(0,8,5,4)};c.Dock=DockStyle.Top;c.Margin=new Padding(0,4,0,4);left.Controls.Add(l,0,n);left.Controls.Add(c,1,n);};
  Action<Control> full=c=>{int n=left.RowCount++;left.RowStyles.Add(new RowStyle(SizeType.AutoSize));c.Dock=DockStyle.Top;left.Controls.Add(c,0,n);left.SetColumnSpan(c,2);};
  full(new Label{Text="DIMENSION SETTINGS",AutoSize=true,Font=new Font("Segoe UI",10,FontStyle.Bold),ForeColor=Color.FromArgb(26,48,70),Margin=new Padding(0,2,0,14)});
  Setup(template,new[]{"Wall frame","Rafter","Column","Straight truss","General"});row("Template",template);
  sparse.Text="Sparse dimensioning";sparse.AutoSize=true;sparse.Checked=true;full(sparse);
  frontOnly.Text="Hole dimensions only in front view";frontOnly.AutoSize=true;frontOnly.Checked=true;full(frontOnly);sections.Text="Dimension section and end views";sections.AutoSize=true;sections.Checked=true;full(sections);avoidAnnotations.Text="Avoid marks and leaders (extra spacing)";avoidAnnotations.AutoSize=true;avoidAnnotations.Checked=false;full(avoidAnnotations);
  full(new Label{Text="DIMENSION RULES",AutoSize=true,Font=new Font("Segoe UI",9,FontStyle.Bold),ForeColor=Color.FromArgb(30,89,108),Margin=new Padding(0,18,0,6)});
  custom.Text="Custom rules (override template)";custom.AutoSize=true;full(custom);
  rules.CheckOnClick=true;rules.Height=205;rules.Items.AddRange(Labels);full(rules);
  var ruleButtons=new FlowLayoutPanel{AutoSize=true};var allRules=new Button{Text="Select all rules",AutoSize=true};var noRules=new Button{Text="Clear rules",AutoSize=true};allRules.Click+=delegate{custom.Checked=true;for(int i=0;i<rules.Items.Count;i++)rules.SetItemChecked(i,true);sparse.Checked=false;};noRules.Click+=delegate{custom.Checked=true;for(int i=0;i<rules.Items.Count;i++)rules.SetItemChecked(i,false);};ruleButtons.Controls.AddRange(new Control[]{allRules,noRules});full(ruleButtons);
  full(new Label{Text="GEOMETRY && PLACEMENT",AutoSize=true,Font=new Font("Segoe UI",9,FontStyle.Bold),ForeColor=Color.FromArgb(30,89,108),Margin=new Padding(0,18,0,6)});
  Setup(axes,new[]{"View X / Y projection","Main-part axis / true length"});row("U / V direction",axes);
  Setup(edgeFace,Enumerable.Range(0,7).Select(Geometry.FaceName).ToArray());row("Attachment edge face",edgeFace);
  Setup(holeFace,Enumerable.Range(0,7).Select(Geometry.FaceName).ToArray());row("Attachment hole face",holeFace);
  Setup(edgeMode,new[]{"Leading edge","Trailing edge","Both edges","Auto / avoid edges when holes exist","None"});row("Edge points",edgeMode);
  var perPart=new Button{Text="Part edge overrides…",AutoSize=true};perPart.Click+=delegate{EditPartEdges();};full(perPart);
  Setup(method,new[]{"Relative","Baseline","Relative and absolute"});row("Horizontal style",method);
  Setup(datum,new[]{"Main part minimum U/V","Main part maximum U/V","Assembly minimum"});row("Horizontal datum",datum);
  Setup(verticalDatum,new[]{"Auto / inset from top; outside from center","Main part centerline","Main part upper edge (+V)","Main part lower edge (-V)"});row("Vertical datum",verticalDatum);
  Setup(side,new[]{"+V / -U side","-V / +U side"});row("Dimension side",side);
  offset.Minimum=3;offset.Maximum=100;offset.Value=8;row("First offset (paper mm)",offset);
  gap.Minimum=3;gap.Maximum=40;gap.Value=5;row("Line spacing (paper mm)",gap);
  mergeGap.Minimum=1;mergeGap.Maximum=40;mergeGap.Value=8;row("Merge distance (paper mm)",mergeGap);mergeGap.ValueChanged+=delegate{InvalidatePlan();};sections.CheckedChanged+=delegate{InvalidatePlan();};localOffset.Minimum=3;localOffset.Maximum=40;localOffset.Value=4;row("Local offset (paper mm)",localOffset);
  attributes.Text="TC_Dim_Plate_Whole";row("Dimension attributes",attributes);row("Part name contains",filter);
  full(new Label{Text="Faces use the main part local axes: Front +Z, Top +Y. A part can match more than one face.",AutoSize=true,MaximumSize=new Size(355,0),ForeColor=Color.DarkSlateGray,Margin=new Padding(0,12,0,8)});
  var right=new TableLayoutPanel{Dock=DockStyle.Fill,Padding=new Padding(22,18,22,16),ColumnCount=1,RowCount=4};right.RowStyles.Add(new RowStyle(SizeType.Absolute,52));right.RowStyles.Add(new RowStyle(SizeType.Absolute,142));right.RowStyles.Add(new RowStyle(SizeType.Percent,100));right.RowStyles.Add(new RowStyle(SizeType.Absolute,110));split.Panel2.Controls.Add(right);
  right.Controls.Add(new Label{Text="DRAWING VIEWS\r\nSelect views, then run Auto Dimension.",AutoSize=true,Dock=DockStyle.Fill,Font=new Font("Segoe UI",10,FontStyle.Bold),ForeColor=Color.FromArgb(26,48,70)},0,0);
  var viewPanel=new Panel{Dock=DockStyle.Fill};var viewButtons=new FlowLayoutPanel{Dock=DockStyle.Top,Height=38};var allViews=new Button{Text="Select all views",AutoSize=true};var noViews=new Button{Text="Clear selection",AutoSize=true};allViews.Click+=delegate{for(int i=0;i<views.Items.Count;i++)views.SetItemChecked(i,true);};noViews.Click+=delegate{for(int i=0;i<views.Items.Count;i++)views.SetItemChecked(i,false);};viewButtons.Controls.AddRange(new Control[]{allViews,noViews});views.CheckOnClick=true;views.Dock=DockStyle.Fill;viewPanel.Controls.Add(views);viewPanel.Controls.Add(viewButtons);right.Controls.Add(viewPanel,0,1);
  report.Multiline=true;report.ReadOnly=true;report.ScrollBars=ScrollBars.Both;report.WordWrap=false;report.BackColor=Color.FromArgb(248,250,252);report.ForeColor=Color.FromArgb(50,65,80);report.BorderStyle=BorderStyle.FixedSingle;report.Font=new Font("Consolas",9);report.Dock=DockStyle.Fill;right.Controls.Add(report,0,2);
  var buttons=new FlowLayoutPanel{Dock=DockStyle.Fill,AutoScroll=true,WrapContents=true};var audit=new Button{Text="Check dimensions",AutoSize=true};audit.Click+=delegate{Safe(delegate{if(engine==null)engine=new Engine();report.Text=engine.CheckDimensions(views.CheckedItems.Cast<ViewItem>().Select(v=>v.View).ToList(),Read());});};var mergeSelected=new Button{Text="Merge selected verticals",AutoSize=true};mergeSelected.Click+=delegate{Safe(delegate{if(engine==null)engine=new Engine();string message=engine.MergeSelectedVertical(Read());InvalidatePlan();report.AppendText("\r\n"+message);});};var clear=new Button{Text="Clear all dimensions (incl. existing)",AutoSize=true,ForeColor=Color.DarkRed};clear.Click+=delegate{Safe(delegate{if(engine==null)engine=new Engine();string message=engine.ClearAllDimensions();InvalidatePlan();report.Text=message;});};refresh.Text="Refresh views";refresh.AutoSize=true;apply.Text="Auto dimension";apply.Width=150;apply.Height=36;apply.Enabled=true;apply.BackColor=Color.FromArgb(15,118,110);apply.ForeColor=Color.White;apply.FlatStyle=FlatStyle.Flat;apply.FlatAppearance.BorderSize=0;var reflow=new Button{Text="Arrange dimensions",AutoSize=true};reflow.Click+=delegate{Safe(delegate{if(engine==null)engine=new Engine();report.Text=engine.ReflowDimensions(views.CheckedItems.Cast<ViewItem>().Select(v=>v.View).ToList(),Read());InvalidatePlan();});};var cleanThickness=new Button{Text="Clean thickness marks",AutoSize=true};cleanThickness.Click+=delegate{Safe(delegate{if(engine==null)engine=new Engine();report.Text=engine.CleanThicknessMarks(views.CheckedItems.Cast<ViewItem>().Select(v=>v.View).ToList(),Read());InvalidatePlan();});};var batchButton=new Button{Text="Batch drawings...",AutoSize=true};batchButton.Click+=delegate{Safe(delegate{using(var batch=new DrawingBatchForm(Read()))batch.ShowDialog(this);RefreshViews();});};buttons.Controls.AddRange(new Control[]{refresh,apply,batchButton,audit,mergeSelected,reflow,cleanThickness,clear});right.Controls.Add(buttons,0,3);
  foreach(Control button in buttons.Controls){button.Margin=new Padding(0,8,8,0);if(button!=apply){button.Height=36;button.BackColor=Color.White;}}
  template.SelectedIndexChanged+=delegate{Defaults();};custom.CheckedChanged+=delegate{rules.Enabled=custom.Checked;InvalidatePlan();};
  foreach(var c in new[]{axes,edgeFace,holeFace,edgeMode,method,datum,side})c.SelectedIndexChanged+=delegate{InvalidatePlan();};
  verticalDatum.SelectedIndexChanged+=delegate{InvalidatePlan();};localOffset.ValueChanged+=delegate{InvalidatePlan();};sparse.CheckedChanged+=delegate{InvalidatePlan();};frontOnly.CheckedChanged+=delegate{InvalidatePlan();};avoidAnnotations.CheckedChanged+=delegate{InvalidatePlan();};
  offset.ValueChanged+=delegate{InvalidatePlan();};gap.ValueChanged+=delegate{InvalidatePlan();};attributes.TextChanged+=delegate{InvalidatePlan();};filter.TextChanged+=delegate{InvalidatePlan();};
  rules.ItemCheck+=delegate{InvalidatePlan();};views.ItemCheck+=delegate{InvalidatePlan();};
  refresh.Click+=delegate{Safe(RefreshViews);};apply.Click+=delegate{Safe(DoApply);};
  template.SelectedIndex=0;Defaults();if(!offline)Shown+=delegate{Safe(RefreshViews);};
 }
 static void Setup(ComboBox c,string[] items){c.DropDownStyle=ComboBoxStyle.DropDownList;c.Items.AddRange(items);c.SelectedIndex=0;}
 void Defaults(){loading=true;custom.Checked=false;int t=template.SelectedIndex<0?2:template.SelectedIndex;bool[] selected={false,false,true,true,false,false,true,true,false};for(int i=0;i<9;i++)rules.SetItemChecked(i,selected[i]);axes.SelectedIndex=(t==1||t==2)?1:0;edgeMode.SelectedIndex=3;method.SelectedIndex=2;datum.SelectedIndex=2;sparse.Checked=true;frontOnly.Checked=true;rules.Enabled=false;loading=false;InvalidatePlan();}
 void InvalidatePlan(){if(loading)return;apply.Enabled=true;partRows.Clear();}
 Options Read(){var o=new Options{Template=template.SelectedIndex,Axes=axes.SelectedIndex,EdgeFace=edgeFace.SelectedIndex,HoleFace=holeFace.SelectedIndex,EdgeMode=edgeMode.SelectedIndex,Method=method.SelectedIndex,Datum=datum.SelectedIndex,Side=side.SelectedIndex,Offset=(double)offset.Value,Gap=(double)gap.Value,Attributes=attributes.Text.Trim(),NameFilter=filter.Text.Trim(),Sparse=sparse.Checked,FrontOnly=frontOnly.Checked,AvoidAnnotations=avoidAnnotations.Checked,Sections=sections.Checked,MergeGap=(double)mergeGap.Value,VerticalDatum=verticalDatum.SelectedIndex,LocalOffset=(double)localOffset.Value,EdgeOverrides=new Dictionary<int,int>(edgeOverrides)};for(int i=0;i<9;i++)o.Rules[i]=rules.GetItemChecked(i);if(o.Attributes.Length==0)throw new Exception("Enter a dimension attribute name.");if(o.Sparse&&o.Rules[8])throw new Exception("Sparse mode does not dimension individual bolt pitch. Disable bolt pitch or turn off sparse mode.");return o;}
 void RefreshViews(){if(engine==null)engine=new Engine();InvalidatePlan();views.Items.Clear();if(engine.Handler.GetActiveDrawing()==null){report.Text="Open a drawing for single-drawing mode, or use Batch drawings... to dimension multiple drawings from the model.";return;}foreach(var v in engine.AvailableViews())views.Items.Add(new ViewItem{View=v},false);report.Text="Loaded "+views.Items.Count+" views. Select the views to dimension.\r\nAuto Dimension adds dimensions directly. Review and save the drawing in Tekla.\r\nClear All Dimensions removes existing dimensions from every view.";}
 void LoadParts(){if(engine==null)engine=new Engine();var selected=views.CheckedItems.Cast<ViewItem>().Select(v=>v.View).ToList();var plan=engine.Preview(selected,Read());partRows=plan.Views.SelectMany(v=>v.Parts).GroupBy(p=>p.Id).Select(g=>g.First()).ToList();}
 void EditPartEdges(){
  Safe(LoadParts);if(partRows.Count==0)return;
  using(var f=new Form{Text="Part edge overrides (current session)",Size=new Size(680,480),StartPosition=FormStartPosition.CenterParent}){
   var grid=new DataGridView{Dock=DockStyle.Fill,AllowUserToAddRows=false,AllowUserToDeleteRows=false,RowHeadersVisible=false,AutoSizeColumnsMode=DataGridViewAutoSizeColumnsMode.Fill};
   grid.Columns.Add(new DataGridViewTextBoxColumn{Name="Part",ReadOnly=true});var col=new DataGridViewComboBoxColumn{Name="Edge",DataSource=new[]{"Leading edge","Trailing edge","Both edges","Auto / follow holes","None","Use global setting"}};grid.Columns.Add(col);
   foreach(var p in partRows){int mode;string text=edgeOverrides.TryGetValue(p.Id,out mode)?((string[])col.DataSource)[mode]:"Use global setting";int r=grid.Rows.Add(p.Mark+" "+p.Name+" ["+p.Id+"]",text);grid.Rows[r].Tag=p.Id;}
   var ok=new Button{Text="Apply overrides",Dock=DockStyle.Bottom,Height=38};ok.Click+=delegate{grid.EndEdit();foreach(DataGridViewRow r in grid.Rows){int id=(int)r.Tag;int mode=Array.IndexOf((string[])col.DataSource,(string)r.Cells[1].Value);if(mode==5)edgeOverrides.Remove(id);else edgeOverrides[id]=mode;}InvalidatePlan();f.Close();};f.Controls.Add(grid);f.Controls.Add(ok);f.ShowDialog(this);
  }
 }
 void DoApply(){if(engine==null)engine=new Engine();var selected=views.CheckedItems.Cast<ViewItem>().Select(v=>v.View).ToList();string result=engine.RunDirect(selected,Read());report.Text=result;InvalidatePlan();}
 void Safe(Action action){UseWaitCursor=true;try{action();}catch(Exception ex){InvalidatePlan();report.AppendText("\r\nERROR: "+ex.Message);MessageBox.Show(ex.Message,Text,MessageBoxButtons.OK,MessageBoxIcon.Warning);}finally{UseWaitCursor=false;}}
}
public sealed class PreviewCanvas:Control {
 public ViewPlan Plan;
 public PreviewCanvas(){DoubleBuffered=true;BackColor=Color.White;}
 protected override void OnPaint(PaintEventArgs e){base.OnPaint(e);var g=e.Graphics;g.SmoothingMode=System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
  if(Plan==null||Plan.Outline.Count==0){g.DrawString("Geometry preview\nProjection only; Tekla controls final text placement.",Font,Brushes.SlateGray,12,12);return;}
  var outline=Plan.Outline;var all=new List<P2>(outline);double scale=Plan.View.Attributes.Scale;
  foreach(var p in Plan.Dims){double station=p.Points[0].Dot(p.Up)+p.Distance*scale;foreach(var pt in p.Points)all.Add(pt.Plus(p.Up.Times(station-pt.Dot(p.Up))));}
  double minX=all.Min(p=>p.X),maxX=all.Max(p=>p.X),minY=all.Min(p=>p.Y),maxY=all.Max(p=>p.Y);double zoom=Math.Min((Width-40)/Math.Max(1,maxX-minX),(Height-50)/Math.Max(1,maxY-minY));
  Func<P2,PointF> map=p=>new PointF((float)(20+(p.X-minX)*zoom),(float)(Height-20-(p.Y-minY)*zoom));
  using(var partPen=new Pen(Color.FromArgb(90,115,130),2))foreach(var p in outline){var q=map(p);g.DrawEllipse(partPen,q.X-1,q.Y-1,2,2);}
  using(var dimPen=new Pen(Color.Teal,1))using(var extPen=new Pen(Color.LightGray,1))foreach(var p in Plan.Dims){double station=p.Points[0].Dot(p.Up)+p.Distance*scale;var ends=new List<PointF>();foreach(var pt in p.Points){var end=map(pt.Plus(p.Up.Times(station-pt.Dot(p.Up))));g.DrawLine(extPen,map(pt),end);g.DrawLine(dimPen,end.X-3,end.Y-3,end.X+3,end.Y+3);ends.Add(end);}g.DrawLine(dimPen,ends.First(),ends.Last());}
  g.DrawString(Plan.View.Name+" · "+Plan.Dims.Count+" dimension sets (schematic)",Font,Brushes.DarkSlateGray,8,5);
 }
}
}
