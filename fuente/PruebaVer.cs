// Muestra el volumen de cada programa y el nivel de salida durante 1.5 s. No cambia nada.
using System; using System.Diagnostics; using System.Threading; using System.Runtime.InteropServices;
static class PruebaVer { [MTAThread] static void Main() {
    IDev d; object o; var g = typeof(ISesiones).GUID; ((IDevEnum)new DevEnumCo()).GetDefault(0, 1, out d); d.Activate(ref g, 23, IntPtr.Zero, out o); ISesEnum en; ((ISesiones)o).Enum(out en); int n; en.Count(out n); string t = "";
    for (int i = 0; i < n; i++) { object s; en.Get(i, out s); uint p; ((ISesion)s).Pid(out p); float v; ((IVolumen)s).Get(out v); string q = "sistema"; try { if (p != 0) q = Process.GetProcessById((int)p).ProcessName; } catch (Exception) { q = "cerrado"; } t += q + "=" + v.ToString("0.####") + "  "; }
    var m = new Medidor(); float mx = 0; for (int i = 0; i < 60; i++) { m.Leer(); mx = Math.Max(mx, m.Pico); Thread.Sleep(25); } Console.WriteLine(t + "| salida " + mx.ToString("0.000")); } }
