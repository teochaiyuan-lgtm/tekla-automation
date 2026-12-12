// TC TSEP batch runner: AutoDimension (DrawingBatchRunner from the TSEP source, copied - originals untouched), TC reference options.
// usage: ad_batch.exe <mark> [<mark>...]
using System; using System.IO; using System.Linq; using System.Reflection; using TCSteel.AutoDimension; using M = Tekla.Structures.Model;
class AdBatch {
    [STAThread] static int Main(string[] a) { AppDomain.CurrentDomain.AssemblyResolve += (s, e) => { var p = Path.Combine(@"C:\Program Files\Tekla Structures\2025.0\bin", new AssemblyName(e.Name).Name + ".dll"); return File.Exists(p) ? Assembly.LoadFrom(p) : null; }; try { return Run(a); } catch (Exception e) { Console.WriteLine("ERROR " + e); return 1; } }
    [System.Runtime.CompilerServices.MethodImpl(System.Runtime.CompilerServices.MethodImplOptions.NoInlining)]
    static int Run(string[] args) { var marks = args.SelectMany(x => x.Split(new[] { ',' }, StringSplitOptions.RemoveEmptyEntries)).Select(x => x.Trim()).ToArray();
        var r = new DrawingBatchRunner(); string guard = Environment.GetEnvironmentVariable("TSEP_MODEL_GUARD") ?? @"\_TC_AUTO_RUNS\";
        if (r.ModelPath.IndexOf(guard, StringComparison.OrdinalIgnoreCase) < 0) throw new Exception("Model path does not contain guard " + guard);
        if (r.Engine.Handler.GetActiveDrawing() != null) r.Engine.Handler.CloseActiveDrawing(true);
        var choices = r.Load(false, 0).Where(c => marks.Contains(c.Drawing.Mark)).ToList(); foreach (var c in choices) c.Checked = true;
        Console.WriteLine("AD queue " + string.Join(", ", choices.Select(c => c.Label)));
        string report; var res = r.Run(choices, Options.Reference(0), 0, true, () => false, (d, t, msg) => Console.WriteLine("AD progress " + d + "/" + t + " " + msg), out report);
        foreach (var x in res) Console.WriteLine("AD " + x.Label + " " + x.Status + " created=" + x.Created + " " + x.Message);
        Console.WriteLine("AD report " + report); return res.Count(x => x.Status == "Failed" || x.Status == "Not run");
    }
}

