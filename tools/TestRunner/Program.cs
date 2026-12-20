// Minimal NUnit-compatible runner: finds [TestFixture] classes and [Test] methods by attribute name,
// so it works with both the shim and real NUnit. Usage: TestRunner.exe <tests.dll> [--quick] [--filter text]
using System;
using System.Diagnostics;
using System.Linq;
using System.Reflection;
using System.Threading;

internal static class Program
{
    private static int Main(string[] args)
    {
        if (args.Length < 1) { Console.WriteLine("usage: TestRunner <tests.dll> [--quick] [--filter x]"); return 2; }
        bool quick = args.Contains("--quick");
        int fi = Array.IndexOf(args, "--filter");
        string filter = fi >= 0 && fi + 1 < args.Length ? args[fi + 1] : null;
        var asm = Assembly.LoadFrom(args[0]);
        int pass = 0, fail = 0, skip = 0;
        var total = Stopwatch.StartNew();
        foreach (var type in asm.GetTypes().Where(t => t.GetCustomAttributes(false).Any(a => a.GetType().Name == "TestFixtureAttribute")).OrderBy(t => t.FullName))
        {
            foreach (var m in type.GetMethods(BindingFlags.Public | BindingFlags.Instance).Where(mm => mm.GetCustomAttributes(false).Any(a => a.GetType().Name == "TestAttribute")).OrderBy(mm => mm.Name))
            {
                string name = type.Name + "." + m.Name;
                if (filter != null && name.IndexOf(filter, StringComparison.OrdinalIgnoreCase) < 0) continue;
                bool isLong = m.GetCustomAttributes(false).Concat(type.GetCustomAttributes(false))
                    .Any(a => a.GetType().Name == "CategoryAttribute" && (string)a.GetType().GetProperty("Name").GetValue(a) == "Long");
                if (quick && isLong) { skip++; continue; }
                Exception error = null;
                var sw = Stopwatch.StartNew();
                var th = new Thread(() =>
                {
                    try { var inst = Activator.CreateInstance(type); m.Invoke(inst, null); (inst as IDisposable)?.Dispose(); }
                    catch (TargetInvocationException ex) { error = ex.InnerException ?? ex; }
                    catch (Exception ex) { error = ex; }
                }, 64 * 1024 * 1024);
                th.SetApartmentState(ApartmentState.STA);
                th.Start();
                if (!th.Join(isLong ? 600000 : 120000)) error = new TimeoutException("test timed out");
                if (error == null) { pass++; Console.WriteLine("  PASS " + name + " (" + sw.ElapsedMilliseconds + " ms)"); }
                else { fail++; Console.WriteLine("  FAIL " + name + ": " + error.GetType().Name + ": " + error.Message); Console.WriteLine(error.StackTrace); }
            }
        }
        Console.WriteLine(string.Format("RESULT {0}: passed {1}, failed {2}, skipped {3}, {4:0.0} s", System.IO.Path.GetFileName(args[0]), pass, fail, skip, total.Elapsed.TotalSeconds));
        return fail == 0 && pass > 0 ? 0 : 1;
    }
}
