// TC TSEP batch runner: AssemblyAutoViews (core from the TSEP source, copied - originals untouched).
// usage: av_batch.exe <mark> [<mark>...]   e.g. av_batch.exe [C1.7] [PC2.23] [B3.4]
using System; using System.IO; using System.Linq; using System.Reflection; using TCSteel.AutoViews; using D = Tekla.Structures.Drawing; using M = Tekla.Structures.Model;
class AvBatch {
    [STAThread] static int Main(string[] a) { AppDomain.CurrentDomain.AssemblyResolve += (s, e) => { var p = Path.Combine(@"C:\Program Files\Tekla Structures\2025.0\bin", new AssemblyName(e.Name).Name + ".dll"); return File.Exists(p) ? Assembly.LoadFrom(p) : null; }; try { return Run(a); } catch (Exception e) { Console.WriteLine("ERROR " + e); return 1; } }
    [System.Runtime.CompilerServices.MethodImpl(System.Runtime.CompilerServices.MethodImplOptions.NoInlining)]
    static int Run(string[] args) { var marks = args.SelectMany(x => x.Split(new[] { ',' }, StringSplitOptions.RemoveEmptyEntries)).Select(x => x.Trim()).ToArray();
        var m = new M.Model(); string guard = Environment.GetEnvironmentVariable("TSEP_MODEL_GUARD") ?? @"\_TC_AUTO_RUNS\";
        if (m.GetInfo().ModelPath.IndexOf(guard, StringComparison.OrdinalIgnoreCase) < 0) throw new Exception("Model path does not contain guard " + guard);
        D.DrawingHandler.SetMessageExecutionStatus(D.DrawingHandler.MessageExecutionModeEnum.INSTANT); var h = new D.DrawingHandler(); int fail = 0;
        if (h.GetActiveDrawing() != null) h.CloseActiveDrawing(true);
        foreach (var mark in marks) {
            D.Drawing target = null; var ds = h.GetDrawings(); while (ds.MoveNext()) if (ds.Current.Mark == mark) { target = ds.Current; break; }
            if (target == null) { Console.WriteLine("AV " + mark + " MISSING"); fail++; continue; }
            try {
                if (!h.SetActiveDrawing(target, true)) throw new Exception("cannot open");
                // paper fallback: current sheet (TC.ad, A3) -> A2 -> A1 (TC template frame sizes) when the views do not fit
                var sizes = new[] { new double[] { 0, 0 }, new double[] { 560, 410 }, new double[] { 804, 557 } }; var names = new[] { "current", "A2", "A1" };
                var ad = (D.AssemblyDrawing)h.GetActiveDrawing(); var orig = ad.Layout.SheetSize; string res = null; Exception last = null;
                for (int i = 0; i < sizes.Length && res == null; i++) {
                    if (i > 0) { ad = (D.AssemblyDrawing)h.GetActiveDrawing(); ad.Layout.SheetSize = new D.Size(sizes[i][0], sizes[i][1]); ad.Modify(); ad.CommitChanges(); ad = (D.AssemblyDrawing)h.GetActiveDrawing(); Console.WriteLine("AV " + mark + " sheet now " + ad.GetSheet().Width + " x " + ad.GetSheet().Height + " layout " + ad.Layout.SheetSize.Width + " x " + ad.Layout.SheetSize.Height + " autosize=" + ad.Layout.SizeDefinitionMode); }
                    try { var eng = new Engine(); var plan = eng.Analyze(new Settings()); res = "[" + names[i] + "] " + eng.Apply(plan); }
                    catch (Exception ex) { last = ex; if (ex.Message.IndexOf("fit", StringComparison.OrdinalIgnoreCase) < 0) break; Console.WriteLine("AV " + mark + " " + names[i] + " does not fit, trying next size"); }
                }
                if (res == null) { ad = (D.AssemblyDrawing)h.GetActiveDrawing(); ad.Layout.SheetSize = orig; ad.Modify(); ad.CommitChanges(); throw last; }
                h.SaveActiveDrawing(); Console.WriteLine("AV " + mark + " OK " + res.Replace("\r", " ").Replace("\n", " | "));
            } catch (Exception ex) { fail++; Console.WriteLine("AV " + mark + " FAILED " + ex.Message); }
            finally { if (h.GetActiveDrawing() != null) h.CloseActiveDrawing(true); }
        }
        return fail;
    }
}



