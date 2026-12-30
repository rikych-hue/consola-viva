// Prueba completa y aislada: solo toca/escucha a sus propios procesos, muy bajito. PruebaDemucs.exe cancion.wav carpetaDemucs
using System; using System.Diagnostics; using System.IO; using System.Threading; using System.Collections.Generic;
static class PruebaDemucs {
    static Process P(string a) { return Process.Start(new ProcessStartInfo(Process.GetCurrentProcess().MainModule.FileName, a) { UseShellExecute = false, CreateNoWindow = true, RedirectStandardInput = true }); }
    static void Main(string[] a) {
        if (a[0] == "toca") { new System.Media.SoundPlayer(a[1]).PlaySync(); return; }
        if (a[0] == "anfitrion") { string l; while ((l = Console.ReadLine()) != null) P("toca \"" + l + "\""); return; }
        DemucsVivo.Carpeta = a[1]; var yo = Process.GetCurrentProcess(); var h = P("anfitrion"); var d = new DemucsVivo { SoloPid = h.Id, Prueba = 0.05f }; d.Vol.Toca = pid => { try { return pid != 0 && Process.GetProcessById((int)pid).ProcessName == yo.ProcessName; } catch (Exception) { return false; } };
        var t = Stopwatch.StartNew(); d.Enciende(); while (d.Situacion == "cargando...") Thread.Sleep(50); Console.WriteLine("situacion: " + d.Situacion + " a los " + t.Elapsed.TotalSeconds.ToString("0.0") + " s"); if (d.Situacion != "en vivo") return;
        Action<string, int> ve = (n, ms) => { d.PicoSalida = 0; d.PicoCrudo = 0; int c0 = d.Cortes; Thread.Sleep(ms); Console.WriteLine("{0,-26} salida {1:0.000}  crudo {2:0.00000}  cortes {3}  golpes {4}", n, d.PicoSalida / d.Prueba, d.PicoCrudo, d.Cortes - c0, d.Golpes); };
        h.StandardInput.WriteLine(a[0]); ve("entra una cancion", 2500); ve("voz y musica normal", 5000); d.Musica = 0; Thread.Sleep(300); ve("solo voz", 4000); d.Musica = 1; d.Voz = 0; Thread.Sleep(300); ve("solo musica", 4000); d.Voz = 2; Thread.Sleep(300); ve("voz +6 dB", 3000); d.Voz = 1;
        h.StandardInput.WriteLine(a[0]); ve("entra otro programa", 3000); var z = Stopwatch.StartNew(); d.Apaga(true); Console.WriteLine("apagado en " + z.ElapsedMilliseconds + " ms, activo " + d.Activo + ", pendientes por restaurar " + d.Vol.Pendiente);
        foreach (var p in Process.GetProcessesByName(yo.ProcessName)) if (p.Id != yo.Id) try { p.Kill(); } catch (Exception) { }
    }
}
