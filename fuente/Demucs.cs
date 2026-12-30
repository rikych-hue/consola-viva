// Demucs en vivo: captura a los demas programas, separa voz y musica en la grafica y toca el resultado.
// Para que no se oiga el original, los programas quedan a -60 dB y aqui se les devuelve el nivel (32 bits flotante: sin perdida).
using System; using System.Collections.Concurrent; using System.Collections.Generic; using System.Diagnostics; using System.Globalization; using System.IO; using System.Runtime.InteropServices; using System.Threading;
[ComVisible(true), Guid("41D949AB-9862-444A-80F6-C261334DA5EB"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)] public interface IFin { void Listo(IntPtr op); }
[ComVisible(true), Guid("94ea2b94-e9cc-49e0-c0ff-ee64ca8f5b90"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)] public interface IAgil { }
[ComVisible(true)] public class Fin : IFin, IAgil { public ManualResetEvent Ev = new ManualResetEvent(false); public void Listo(IntPtr op) { Ev.Set(); } }
[ComVisible(true), Guid("72A22D78-CDE4-431D-B8CC-843A71199B6D"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)] public interface IOper { [PreserveSig] int Resultado(out int hr, [MarshalAs(UnmanagedType.IUnknown)] out object o); }
[Guid("77AA99A0-1BD6-484F-8BC7-2C654C9A9B6F"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)] interface ISesiones { int a(out IntPtr p); int b(out IntPtr p); [PreserveSig] int Enum(out ISesEnum e); }
[Guid("E2F5BB11-0570-40CA-ACDD-3AA01277DEE8"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)] interface ISesEnum { [PreserveSig] int Count(out int n); [PreserveSig] int Get(int i, [MarshalAs(UnmanagedType.IUnknown)] out object s); }
[Guid("bfb7ff88-7239-4fc9-8fa2-07c950be9c6d"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)] interface ISesion { void a(); void b(); void c(); void d(); void e(); void f(); void g(); void h(); void i(); [PreserveSig] int Id([MarshalAs(UnmanagedType.LPWStr)] out string s); [PreserveSig] int IdUnico([MarshalAs(UnmanagedType.LPWStr)] out string s); [PreserveSig] int Pid(out uint p); }
[Guid("87CE5498-68D6-44E5-9215-6DA47EF883D8"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)] interface IVolumen { [PreserveSig] int Set(float v, IntPtr c); [PreserveSig] int Get(out float v); }
[Guid("F294ACFC-3146-4483-A7BF-ADDCA7C260E2"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)] interface IRender { [PreserveSig] int Get(uint n, out IntPtr p); [PreserveSig] int Rel(uint n, int f); }

// Baja y devuelve el volumen de los programas. Lo original queda escrito en disco antes de tocar nada.
class Volumenes {
    public const float Baja = 0.001f; static string Archivo { get { return Path.Combine(Estado.Carpeta, "volumenes.txt"); } }
    readonly Dictionary<string, float> porPrograma = new Dictionary<string, float>(), porSesion = new Dictionary<string, float>(); public Func<uint, bool> Toca;
    public Volumenes() { try { foreach (var l in File.ReadAllLines(Archivo)) { int k = l.IndexOf('\t'); float v; if (k > 0 && float.TryParse(l.Substring(0, k), NumberStyles.Float, CultureInfo.InvariantCulture, out v)) porPrograma[l.Substring(k + 1)] = v; } } catch (IOException) { } catch (UnauthorizedAccessException) { } }
    public bool Pendiente { get { return porPrograma.Count > 0; } }
    void Guarda() { Directory.CreateDirectory(Estado.Carpeta); var l = new List<string>(); foreach (var p in porPrograma) l.Add(p.Value.ToString("R", CultureInfo.InvariantCulture) + "\t" + p.Key); string t = Archivo + ".tmp"; File.WriteAllLines(t, l); if (File.Exists(Archivo)) File.Replace(t, Archivo, null); else File.Move(t, Archivo); }
    static void Recorre(Action<ISesion, IVolumen> f) {
        IDev d; object o; var g = typeof(ISesiones).GUID; if (((IDevEnum)new DevEnumCo()).GetDefault(0, 1, out d) != 0 || d.Activate(ref g, 23, IntPtr.Zero, out o) != 0) return; ISesEnum en; if (((ISesiones)o).Enum(out en) != 0) return; int n; en.Count(out n);
        for (int i = 0; i < n; i++) { object s; if (en.Get(i, out s) != 0) continue; try { f((ISesion)s, (IVolumen)s); } catch (InvalidCastException) { } catch (COMException) { } Marshal.ReleaseComObject(s); }
        Marshal.ReleaseComObject(en); Marshal.ReleaseComObject(o); Marshal.ReleaseComObject(d);
    }
    // Devuelve true si aparecio un programa nuevo o alguien movio un volumen (ese instante de audio no es confiable).
    public bool Atenua() {
        bool cambio = false, escribe = false; int yo = Process.GetCurrentProcess().Id; var pon = new List<KeyValuePair<string, float>>();
        Recorre((s, v) => {
            uint pid; s.Pid(out pid); if (pid == yo || (Toca != null && !Toca(pid))) return; string id, u; float x, b; if (s.Id(out id) != 0 || s.IdUnico(out u) != 0 || v.Get(out x) != 0) return;
            bool visto = porSesion.TryGetValue(u, out b); if (visto && Math.Abs(x - b * Baja) < 2e-6f) return;
            float previo; if (!visto && porPrograma.TryGetValue(id, out previo) && Math.Abs(x - previo * Baja) < 2e-6f) { porSesion[u] = previo; return; }
            porSesion[u] = x; if (!porPrograma.TryGetValue(id, out previo) || previo != x) { porPrograma[id] = x; escribe = true; } cambio = true; if (escribe) { Guarda(); escribe = false; } v.Set(x * Baja, IntPtr.Zero);
        });
        return cambio;
    }
    // Un programa que se cerro mientras tanto se corrige cuando vuelve a abrir: por eso sigue anotado hasta verlo.
    public void Restaura() {
        if (porPrograma.Count == 0) return; var hechos = new List<string>();
        Recorre((s, v) => { string id; float x, b; if (s.Id(out id) != 0 || !porPrograma.TryGetValue(id, out b) || v.Get(out x) != 0) return; if (Math.Abs(x - b * Baja) < 2e-6f) v.Set(b, IntPtr.Zero); hechos.Add(id); });
        porSesion.Clear(); if (hechos.Count == 0) return; foreach (var h in hechos) porPrograma.Remove(h); Guarda();
    }
}

class DemucsVivo {
    [DllImport("Mmdevapi.dll", CharSet = CharSet.Unicode)] static extern int ActivateAudioInterfaceAsync(string id, ref Guid iid, IntPtr prm, IFin f, out IOper op);
    const int SR = 48000, HOP = 24000; const float Sube = 1000f;
    public volatile string Situacion = ""; public volatile float Voz = 1, Musica = 1; public volatile bool Activo; public float PicoCrudo, PicoSalida; public int Cortes, Golpes;
    public Volumenes Vol = new Volumenes(); public int SoloPid; public float Prueba = 1; volatile bool fin; Thread hilo; Process py; static string Raiz { get { return Path.GetDirectoryName(Process.GetCurrentProcess().MainModule.FileName); } }
    public static string Carpeta = null; static string Dir { get { return Carpeta ?? Path.Combine(Raiz, "demucs"); } }
    public static bool Instalado { get { return File.Exists(Path.Combine(Dir, "motor.py")) && File.Exists(Path.Combine(Dir, @"entorno\Scripts\python.exe")); } }
    public void Enciende() { if (Activo) return; if (hilo != null) hilo.Join(4000); fin = false; Activo = true; Situacion = "cargando..."; hilo = new Thread(Corre) { IsBackground = true, Priority = ThreadPriority.Highest }; hilo.SetApartmentState(ApartmentState.MTA); hilo.Start(); }
    public void Apaga(bool espera) { fin = true; if (espera && hilo != null) hilo.Join(5000); }

    readonly object llave = new object(); readonly Queue<float[]> cola = new Queue<float[]>(); int enCola; DateTime primera; BlockingCollection<byte[]> manda;
    readonly List<long[]> dudoso = new List<long[]>(); // tramos (en muestras) que no se deben oir
    IAudio cc, cr; ICaptura cap; IRender ren; uint tam; long nIn, nOut; float[] bloque; int pos; bool corre; float gv = 1, gm = 1, abre = 0;
    void Dudoso(long a, long b) { lock (llave) { int k = dudoso.Count - 1; if (k >= 0 && a <= dudoso[k][1]) dudoso[k][1] = Math.Max(dudoso[k][1], b); else dudoso.Add(new[] { a, b }); } }

    void Corre() {
        try {
            string yo = Process.GetCurrentProcess().MainModule.FileName;
            py = Process.Start(new ProcessStartInfo(Path.Combine(Dir, @"entorno\Scripts\python.exe"), "-u motor.py" + (SoloPid == 0 ? " \"" + yo + "\"" : "")) { WorkingDirectory = Dir, UseShellExecute = false, CreateNoWindow = true, RedirectStandardInput = true, RedirectStandardOutput = true, RedirectStandardError = true });
            string err = ""; py.ErrorDataReceived += (o, a) => { if (!string.IsNullOrEmpty(a.Data)) err = a.Data; }; py.BeginErrorReadLine();
            var ent = py.StandardOutput.BaseStream; bool listo = false; var lee = new Thread(() => Lector(ent, () => listo = true)) { IsBackground = true, Priority = ThreadPriority.AboveNormal }; lee.Start();
            var t0 = Stopwatch.StartNew(); while (!listo && !fin) { if (py.HasExited) throw new Exception(err == "" ? "Demucs no arrancó" : err); if (t0.Elapsed.TotalSeconds > 120) throw new Exception("Demucs tardó demasiado"); Thread.Sleep(50); }
            if (fin) return;
            manda = new BlockingCollection<byte[]>(); var esc = new Thread(() => { try { foreach (var b in manda.GetConsumingEnumerable()) { py.StandardInput.BaseStream.Write(b, 0, b.Length); py.StandardInput.BaseStream.Flush(); } } catch (Exception) { } }) { IsBackground = true, Priority = ThreadPriority.AboveNormal }; esc.Start();
            lock (llave) { cola.Clear(); enCola = 0; dudoso.Clear(); } nIn = nOut = 0; bloque = null; pos = 0; corre = false; abre = 0; gv = Voz; gm = Musica;
            AbreSalida(); AbreCaptura(); Vol.Atenua(); Dudoso(0, SR / 4); Situacion = "en vivo"; var reloj = Stopwatch.StartNew(); long vig = 0, ult = 0, cambioDev = 2000; string dev = Dispositivo();
            while (!fin) {
                if (py.HasExited) throw new Exception(err == "" ? "Demucs se cerró" : err);
                long ms = reloj.ElapsedMilliseconds; if (Captura()) ult = ms;
                if (ms - ult > 60) { long debe = ms * SR / 1000 - nIn; if (debe > 480) Entra(new float[debe * 2], (int)debe); } // nadie suena: se rellena con silencio
                if (ms - vig >= 40) { vig = ms; if (Vol.Atenua()) Dudoso(Math.Max(0, nIn - SR / 4), nIn + SR / 10); }
                if (ms > cambioDev) { cambioDev = ms + 1000; if (Dispositivo() != dev) throw new Exception("cambió la salida de audio"); }
                Salida(); Thread.Sleep(4);
            }
        } catch (Exception x) { Situacion = "error: " + x.Message; fin = true; }
        finally {
            try { Vol.Restaura(); } catch (Exception) { }
            try { if (cr != null) cr.Stop(); if (cc != null) cc.Stop(); } catch (Exception) { }
            foreach (object o in new object[] { cap, ren, cc, cr }) if (o != null) try { Marshal.ReleaseComObject(o); } catch (Exception) { } cap = null; ren = null; cc = cr = null;
            if (manda != null) manda.CompleteAdding(); try { if (py != null && !py.HasExited) { py.StandardInput.Close(); if (!py.WaitForExit(2500)) py.Kill(); } } catch (Exception) { }
            if (!Situacion.StartsWith("error")) Situacion = ""; Activo = false;
        }
    }
    static string Dispositivo() { IDev d; string s = ""; if (((IDevEnum)new DevEnumCo()).GetDefault(0, 1, out d) == 0) { d.GetId(out s); Marshal.ReleaseComObject(d); } return s; }
    static IntPtr Fmt() { IntPtr f = Marshal.AllocHGlobal(18); Marshal.WriteInt16(f, 0, 3); Marshal.WriteInt16(f, 2, 2); Marshal.WriteInt32(f, 4, SR); Marshal.WriteInt32(f, 8, SR * 8); Marshal.WriteInt16(f, 12, 8); Marshal.WriteInt16(f, 14, 32); Marshal.WriteInt16(f, 16, 0); return f; }
    static void Ok(int hr, string q) { if (hr != 0) throw new Exception(q + " (" + hr.ToString("x") + ")"); }
    void AbreCaptura() {
        IntPtr b = Marshal.AllocHGlobal(12), pv = Marshal.AllocHGlobal(24), f = Fmt(); for (int i = 0; i < 24; i += 4) Marshal.WriteInt32(pv, i, 0);
        Marshal.WriteInt32(b, 0, 1); Marshal.WriteInt32(b, 4, SoloPid != 0 ? SoloPid : Process.GetCurrentProcess().Id); Marshal.WriteInt32(b, 8, SoloPid != 0 ? 0 : 1); Marshal.WriteInt16(pv, 0, 65); Marshal.WriteInt32(pv, 8, 12); Marshal.WriteIntPtr(pv, 16, b);
        var g = typeof(IAudio).GUID; var l = new Fin(); IOper op; Ok(ActivateAudioInterfaceAsync("VAD\\Process_Loopback", ref g, pv, l, out op), "no se pudo escuchar"); if (!l.Ev.WaitOne(5000)) throw new Exception("no se pudo escuchar"); object o; int hr; op.Resultado(out hr, out o); Ok(hr, "no se pudo escuchar"); cc = (IAudio)o;
        Ok(cc.Initialize(0, 0x20000, 5000000, 0, f, IntPtr.Zero), "captura"); g = typeof(ICaptura).GUID; Ok(cc.Service(ref g, out o), "captura"); cap = (ICaptura)o; Ok(cc.Start(), "captura"); GC.KeepAlive(l); Marshal.FreeHGlobal(b); Marshal.FreeHGlobal(pv); Marshal.FreeHGlobal(f);
    }
    void AbreSalida() {
        IDev d; object o; var g = typeof(IAudio).GUID; Ok(((IDevEnum)new DevEnumCo()).GetDefault(0, 1, out d), "sin salida"); Ok(d.Activate(ref g, 23, IntPtr.Zero, out o), "salida"); cr = (IAudio)o; IntPtr f = Fmt();
        Ok(cr.Initialize(0, unchecked((int)0x88000000), 1500000, 0, f, IntPtr.Zero), "salida"); g = typeof(IRender).GUID; Ok(cr.Service(ref g, out o), "salida"); ren = (IRender)o; cr.Size(out tam); Marshal.FreeHGlobal(f); Ok(cr.Start(), "salida");
    }
    bool Captura() {
        uint n, fl; IntPtr p; ulong q, r; bool algo = false; int hr;
        while ((hr = cap.Next(out n)) == 0 && n > 0) { Ok(cap.Get(out p, out n, out fl, out q, out r), "captura"); var b = new float[n * 2]; if ((fl & 2) == 0) Marshal.Copy(p, b, 0, b.Length); cap.Release(n); Entra(b, (int)n); algo = true; }
        Ok(hr, "captura"); return algo;
    }
    void Entra(float[] b, int n) {
        // A -60 dB nada puede pasar de 0.004. Si pasa, un programa aun no esta atenuado: ese tramo se calla, no se amplifica.
        for (int i = 0; i < b.Length; i++) { float v = Math.Abs(b[i]); if (v > PicoCrudo) PicoCrudo = v; if (v > 0.004f || float.IsNaN(v)) { Golpes++; Dudoso(Math.Max(0, nIn + i / 2 - SR / 20), nIn + n + SR / 20); b[i] = 0; } else b[i] *= Sube; }
        nIn += n; var x = new byte[b.Length * 4]; Buffer.BlockCopy(b, 0, x, 0, x.Length); manda.Add(x);
    }
    void Lector(Stream s, Action listo) {
        try {
            int c; while ((c = s.ReadByte()) != '\n') if (c < 0) return; listo(); var b = new byte[HOP * 16];
            while (true) { int k = 0; while (k < b.Length) { int t = s.Read(b, k, b.Length - k); if (t <= 0) return; k += t; } var f = new float[HOP * 4]; Buffer.BlockCopy(b, 0, f, 0, b.Length); lock (llave) { if (cola.Count == 0 && !corre) primera = DateTime.Now; cola.Enqueue(f); enCola += HOP; if (enCola > SR * 3 / 2) { cola.Dequeue(); enCola -= HOP; nOut += HOP; } } }
        } catch (Exception) { }
    }
    void Salida() {
        uint pad; Ok(cr.Pad(out pad), "salida"); int n = (int)(tam - pad); if (n < 240) return; var o = new float[n * 2]; float paso = 1 / 480f;
        for (int i = 0; i < n; i++) {
            if (bloque == null || pos == HOP) { bloque = null; lock (llave) { if (!corre && cola.Count > 0 && (DateTime.Now - primera).TotalMilliseconds > 120) corre = true; if (corre) { if (cola.Count > 0) { bloque = cola.Dequeue(); enCola -= HOP; pos = 0; } else { corre = false; Cortes++; } } } if (bloque == null) break; }
            bool calla = false; if ((nOut & 31) == 0 || abre < 1) lock (llave) { while (dudoso.Count > 0 && dudoso[0][1] < nOut) dudoso.RemoveAt(0); calla = dudoso.Count > 0 && nOut + 480 >= dudoso[0][0]; callado = calla; }
            abre = Math.Max(0, Math.Min(1, abre + (callado ? -paso : paso))); float mayor = Math.Max(1, Math.Max(Voz, Musica)); gv += (Voz / mayor - gv) * 0.002f; gm += (Musica / mayor - gm) * 0.002f; // subir uno baja el otro: asi no satura
            for (int c = 0; c < 2; c++) { float v = (bloque[pos * 4 + c] * gv + bloque[pos * 4 + 2 + c] * gm) * abre * Prueba; v = Math.Max(-1, Math.Min(1, v)); if (Math.Abs(v) > PicoSalida) PicoSalida = Math.Abs(v); o[i * 2 + c] = v; }
            pos++; nOut++;
        }
        IntPtr p; Ok(ren.Get((uint)n, out p), "salida"); Marshal.Copy(o, 0, p, o.Length); ren.Rel((uint)n, 0);
    }
    bool callado;
}
