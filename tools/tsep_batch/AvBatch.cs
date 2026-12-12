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
                var eng = new Engine(); var plan = eng.Analyze(new Settings()); string res = eng.Apply(plan);
                h.SaveActiveDrawing(); Console.WriteLine("AV " + mark + " OK " + res.Replace("\r", " ").Replace("\n", " | "));
            } catch (Exception ex) { fail++; Console.WriteLine("AV " + mark + " FAILED " + ex.Message); }
            finally { if (h.GetActiveDrawing() != null) h.CloseActiveDrawing(true); }
        }
        return fail;
    }
}

