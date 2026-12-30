// Consola Viva: consola grafica que controla Equalizer APO (procesa el audio de Windows antes de la tarjeta).
using System; using System.Collections.Generic; using System.Drawing; using System.Drawing.Drawing2D; using System.Globalization;
using System.IO; using System.Runtime.InteropServices; using System.Text; using System.Threading; using System.Windows.Forms; using Microsoft.Win32;
[assembly: System.Reflection.AssemblyTitle("Consola Viva")]

[ComImport, Guid("BCDE0395-E52F-467C-8E3D-C4579291692E")] class DevEnumCo { }
[Guid("A95664D2-9614-4F35-A746-DE8DB63617E6"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
interface IDevEnum { int NoUsar(int f, int m, out IntPtr p); [PreserveSig] int GetDefault(int flow, int role, out IDev d); [PreserveSig] int GetDevice([MarshalAs(UnmanagedType.LPWStr)] string id, out IDev d); }
[Guid("D666063F-1587-4E43-81F1-B948E807363F"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
interface IDev { [PreserveSig] int Activate(ref Guid id, int ctx, IntPtr p, [MarshalAs(UnmanagedType.IUnknown)] out object o); int OpenPS(int a, out IntPtr p); [PreserveSig] int GetId([MarshalAs(UnmanagedType.LPWStr)] out string s); }
[Guid("C02216F6-8C67-4B5B-9D00-D008E73E0064"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
interface IMeter { [PreserveSig] int Peak(out float f); [PreserveSig] int Count(out int n); [PreserveSig] int Channels(int n, [Out, MarshalAs(UnmanagedType.LPArray, SizeParamIndex = 0)] float[] v); }

[Guid("2A07407E-6497-4A18-9787-32F79BD0D98F"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
interface ITopo { [PreserveSig] int ConnCount(out uint n); [PreserveSig] int GetConn(uint i, out IConn c); }
[Guid("9c2c4058-23f5-41de-877a-df3af236a09e"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
interface IConn { int T(out int t); int F(out int f); int To(IConn c); int Dis(); int Is(out int b); [PreserveSig] int Connected(out IConn c); }
[Guid("AE2DE0E4-5BCA-4F2D-AA46-5D13F8FDB3A9"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
interface IPart { int N(out IntPtr s); int L(out uint i); int G(out IntPtr s); int P(out int t); int S(out Guid g); int C(out uint n); int I(uint i, out IntPtr p); int In(out IntPtr l); int Out(out IntPtr l); int Topo(out IntPtr t); [PreserveSig] int Activate(int c, ref Guid g, [MarshalAs(UnmanagedType.IUnknown)] out object o); }
[StructLayout(LayoutKind.Sequential)] struct JackDesc { public uint Mask, Color; public int Tipo, Geo, Gen, Puerto, Conectado; }
[Guid("4509F757-2D46-4637-8E62-CE7DB944F57B"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
interface IJack { [PreserveSig] int Count(out uint n); [PreserveSig] int Desc(uint i, out JackDesc d); }

// Sabe si hay audifonos en el conector. Ante cualquier duda responde "no", para que la bocina quede protegida.
class Conector {
    static string Marca { get { return Path.Combine(Estado.Carpeta, "conector-confirmado.txt"); } }
    public bool Manual; // elegida a mano: no se guarda, y se cancela sola si se ve el conector vacio
    public bool Confirmado = File.Exists(Marca); IJack jack; DateTime prox = DateTime.MinValue;
    public bool Audifonos() {
        try {
            if (DateTime.Now > prox) { prox = DateTime.Now.AddSeconds(5); jack = Abrir(); }
            uint n; if (jack == null || jack.Count(out n) != 0) return false;
            bool externo = false, enchufado = false;
            for (uint i = 0; i < n; i++) { JackDesc d; if (jack.Desc(i, out d) != 0) return false; if (d.Puerto == 0) { externo = true; if (d.Conectado != 0) enchufado = true; } }
            // Solo se confia en el conector despues de haberlo visto vacio: prueba que el controlador si detecta.
            if (externo && !enchufado && !Confirmado) { Confirmado = true; Directory.CreateDirectory(Estado.Carpeta); File.WriteAllText(Marca, "Se vio el conector sin audifonos: la deteccion funciona."); }
            if (externo && !enchufado) Manual = false;
            return enchufado && (Confirmado || Manual);
        } catch (Exception) { jack = null; return false; }
    }
    static IJack Abrir() {
        foreach (var id in Apo.Salidas()) {
            IDev d; object o; var g = typeof(ITopo).GUID; IConn c, c2;
            if (((IDevEnum)new DevEnumCo()).GetDevice("{0.0.0.00000000}." + id, out d) != 0 || d.Activate(ref g, 23, IntPtr.Zero, out o) != 0) continue;
            if (((ITopo)o).GetConn(0, out c) != 0 || c.Connected(out c2) != 0) continue;
            g = typeof(IJack).GUID; if (((IPart)c2).Activate(23, ref g, out o) == 0) return (IJack)o;
        }
        return null;
    }
}

class Estado {
    public static readonly double[] Fc = { 31, 62, 125, 250, 500, 1000, 2000, 4000, 8000, 16000 };
    public const double Min = -60;
    public double Izq = 0, Der = 0, Master = 0, Voz = 0, Musica = 0; public double[] Eq = new double[10];
    public bool Encendido = true, Mono = true, Bass = false, Ia = false; public double[] IaEq = new double[10]; public double IaGrave; public readonly bool Interna; bool Proteger { get { return Interna; } }
    public Estado(bool interna) { Interna = interna; Mono = !interna; }
    static CultureInfo C = CultureInfo.InvariantCulture;
    public static string Carpeta { get { return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "MezcladoraMono"); } }
    string Ini { get { return Path.Combine(Carpeta, Interna ? "bocina-interna.ini" : "audifonos.ini"); } }

    public static Estado Leer(bool interna) {
        var e = new Estado(interna);
        try {
            foreach (var l in File.ReadAllLines(e.Ini)) {
                int k = l.IndexOf('='); if (k < 0) continue; string n = l.Substring(0, k), v = l.Substring(k + 1); double d;
                if (n == "encendido") e.Encendido = v != "0"; else if (n == "mono") e.Mono = v != "0"; else if (n == "bass") e.Bass = v == "1"; else if (n == "ia") e.Ia = v == "1";
                else if (double.TryParse(v, NumberStyles.Float, C, out d)) {
                    if (n == "izq") e.Izq = Lim(d, Min, 0); else if (n == "der") e.Der = Lim(d, Min, 0); else if (n == "master") e.Master = Lim(d, Min, 0); else if (n == "voz") e.Voz = Lim(d, Min, 6); else if (n == "musica") e.Musica = Lim(d, Min, 6);
                    else if (n.StartsWith("eq")) { int i; if (int.TryParse(n.Substring(2), out i) && i >= 0 && i < 10) e.Eq[i] = Lim(d, -12, 12); }
                }
            }
        } catch (IOException) { } catch (UnauthorizedAccessException) { }
        return e;
    }
    public static double Lim(double v, double a, double b) { return double.IsNaN(v) ? 0 : Math.Max(a, Math.Min(b, v)); }
    public void Guardar() {
        Directory.CreateDirectory(Carpeta); var s = new StringBuilder();
        s.AppendLine("encendido=" + (Encendido ? 1 : 0)).AppendLine("mono=" + (Mono ? 1 : 0)).AppendLine("bass=" + (Bass ? 1 : 0)).AppendLine("ia=" + (Ia ? 1 : 0));
        s.AppendLine("izq=" + N(Izq)).AppendLine("der=" + N(Der)).AppendLine("master=" + N(Master)).AppendLine("voz=" + N(Voz)).AppendLine("musica=" + N(Musica));
        for (int i = 0; i < 10; i++) s.AppendLine("eq" + i + "=" + N(Eq[i]));
        File.WriteAllText(Ini, s.ToString());
    }
    static string N(double d) { return d.ToString("0.######", C); }
    public static double Lin(double db) { return db <= Min ? 0 : Math.Pow(10, db / 20); }

    // Con la bocina protegida, las bandas de 250 Hz para abajo solo pueden bajar, nunca subir.
    public double EqReal(int i) { return Proteger && Fc[i] <= 250 ? Math.Min(0, Eq[i]) : Eq[i]; }
    struct F { public string T; public double Fc, G, Q; }
    // Las bandas vecinas se empalman. Se resuelven las 10 juntas para que la curva pase por cada control sin crestas ni valles.
    // En los extremos se usan repisas: asi la curva no regresa a 0 despues de 31 Hz ni de 16 kHz.
    public static double QBanda = 0.9;
    static F Banda(int i, double g) { return i == 0 ? new F { T = "LSC", Fc = 44, G = g, Q = 0.7 } : i == 9 ? new F { T = "HSC", Fc = 11300, G = g, Q = 0.7 } : new F { T = "PK", Fc = Fc[i], G = g, Q = QBanda }; }
    double[] metaCache, bandaCache;
    double[] Bandas(double[] meta) {
        if (metaCache != null) { bool igual = true; for (int i = 0; i < 10; i++) if (metaCache[i] != meta[i]) igual = false; if (igual) return bandaCache; }
        var g = (double[])meta.Clone();
        for (int v = 0; v < 6; v++) {
            var a = new double[10, 11]; double peor = 0;
            for (int i = 0; i < 10; i++) { double t = 0; for (int j = 0; j < 10; j++) { t += Resp(Banda(j, g[j]), Fc[i]); double p = Math.Abs(g[j]) < 1 ? 1 : g[j]; a[i, j] = Resp(Banda(j, p), Fc[i]) / p; } a[i, 10] = meta[i] - t; peor = Math.Max(peor, Math.Abs(a[i, 10])); }
            if (peor < 0.02) break;
            for (int k = 0; k < 10; k++) { int m = k; for (int i = k + 1; i < 10; i++) if (Math.Abs(a[i, k]) > Math.Abs(a[m, k])) m = i; for (int j = 0; j <= 10; j++) { double t = a[k, j]; a[k, j] = a[m, j]; a[m, j] = t; } for (int i = 0; i < 10; i++) if (i != k) { double q = a[i, k] / a[k, k]; for (int j = k; j <= 10; j++) a[i, j] -= q * a[k, j]; } }
            for (int i = 0; i < 10; i++) g[i] = Lim(g[i] + a[i, 10] / a[i, i], -24, 24);
        }
        metaCache = (double[])meta.Clone(); bandaCache = g; return g;
    }
    List<F> Filtros() {
        var l = new List<F>();
        if (Encendido) {
            var meta = new double[10]; bool hay = false;
            for (int i = 0; i < 10; i++) { meta[i] = EqReal(i) + (Ia && !(Proteger && Fc[i] <= 250) ? IaEq[i] : 0); if (Math.Abs(meta[i]) > 0.05) hay = true; }
            if (hay) { var b = Bandas(meta); for (int i = 0; i < 10; i++) if (Math.Abs(b[i]) > 0.02) l.Add(Banda(i, b[i])); }
            double g = Proteger ? 0 : (Ia ? IaGrave : 0) + (Bass ? (Ia ? 3 : 7) : 0);
            if (g > 0.05) { // graves con cuerpo: quita lo que la bocina no reproduce, sube el golpe y limpia el retumbe
                l.Add(new F { T = "HPQ", Fc = 32, Q = 0.7 }); l.Add(new F { T = "LSC", Fc = 105, G = g, Q = 0.7 }); l.Add(new F { T = "PK", Fc = 290, G = -Math.Min(2, g * 0.25), Q = 1 });
            }
        }
        if (Proteger) { l.Add(new F { T = "HPQ", Fc = 300, Q = 0.541 }); l.Add(new F { T = "HPQ", Fc = 300, Q = 1.307 }); }
        return l;
    }
    static double Resp(F x, double f) {
        double fs = 48000, w0 = 2 * Math.PI * x.Fc / fs, cs = Math.Cos(w0), al = Math.Sin(w0) / (2 * x.Q), A = Math.Pow(10, x.G / 40), b0, b1, b2, a0, a1, a2;
        if (x.T == "PK") { b0 = 1 + al * A; b1 = -2 * cs; b2 = 1 - al * A; a0 = 1 + al / A; a1 = -2 * cs; a2 = 1 - al / A; }
        else if (x.T == "LSC") {
            double r = 2 * Math.Sqrt(A) * al;
            b0 = A * ((A + 1) - (A - 1) * cs + r); b1 = 2 * A * ((A - 1) - (A + 1) * cs); b2 = A * ((A + 1) - (A - 1) * cs - r);
            a0 = (A + 1) + (A - 1) * cs + r; a1 = -2 * ((A - 1) + (A + 1) * cs); a2 = (A + 1) + (A - 1) * cs - r;
        } else if (x.T == "HSC") {
            double r = 2 * Math.Sqrt(A) * al;
            b0 = A * ((A + 1) + (A - 1) * cs + r); b1 = -2 * A * ((A - 1) + (A + 1) * cs); b2 = A * ((A + 1) + (A - 1) * cs - r);
            a0 = (A + 1) - (A - 1) * cs + r; a1 = 2 * ((A - 1) - (A + 1) * cs); a2 = (A + 1) - (A - 1) * cs - r;
        } else { b0 = (1 + cs) / 2; b1 = -(1 + cs); b2 = b0; a0 = 1 + al; a1 = -2 * cs; a2 = 1 - al; }
        double w = 2 * Math.PI * f / fs, c1 = Math.Cos(w), s1 = Math.Sin(w), c2 = Math.Cos(2 * w), s2 = Math.Sin(2 * w);
        double nr = b0 + b1 * c1 + b2 * c2, ni = b1 * s1 + b2 * s2, dr = a0 + a1 * c1 + a2 * c2, di = a1 * s1 + a2 * s2;
        return 10 * Math.Log10((nr * nr + ni * ni + 1e-20) / (dr * dr + di * di));
    }
    public bool Refuerza() { foreach (double d in Curva(120)) if (d > 0.1) return true; return false; }
    public double RespEn(double f) { double t = 0; foreach (var x in Filtros()) t += Resp(x, f); return t; }
    public static double FreqDe(double t) { return 20 * Math.Pow(1000, t); }
    public double[] Curva(int n) {
        var l = Filtros(); var r = new double[n];
        for (int i = 0; i < n; i++) foreach (var x in l) r[i] += Resp(x, FreqDe(i / (double)(n - 1)));
        return r;
    }
    // Baja el nivel lo mismo que suben los filtros, para que nunca sature.
    public double Reserva() { double m = 0; foreach (double d in Curva(240)) m = Math.Max(m, d); if (m > 0.1) m += 1 + Margen; return Math.Max(m, (Proteger ? 3 : 0) + Margen); }
    public double Margen; // dB extra que se bajan solos si la salida llega al tope

    // ForzarMono: cuando no se sabe si es bocina o audifonos (sin mono, en audifonos se cancela la voz).
    public string Texto(string dispositivos, bool forzarMono) {
        bool mono = forzarMono || !Interna || Mono;
        var s = new StringBuilder();
        s.AppendLine("# Generado por Consola Viva. Se reescribe solo: haz los cambios desde la mezcladora.");
        s.AppendLine("Device: " + dispositivos);
        double gi = Encendido ? Lin(Izq) : 1, gd = Encendido ? Lin(Der) : 1, gm = Encendido ? Lin(Master) : 1;
        if (mono) { s.AppendLine("Copy: MEZCLA=" + N(gi * gm / 2) + "*L+" + N(gd * gm / 2) + "*R"); s.AppendLine("Copy: L=MEZCLA R=MEZCLA"); }
        else s.AppendLine("Copy: L=" + N(gi * gm) + "*L R=" + N(gd * gm) + "*R");
        s.AppendLine("Channel: L R");
        s.AppendLine("Preamp: " + N(-Reserva()) + " dB");
        foreach (var x in Filtros()) s.AppendLine("Filter: ON " + x.T + " Fc " + N(x.Fc) + " Hz" + (x.T == "HPQ" ? "" : " Gain " + N(x.G) + " dB") + " Q " + N(x.Q));
        return s.ToString();
    }
}

static class Apo {
    const string Archivo = "mezcladora-mono.txt", Incluye = "Include: mezcladora-mono.txt";
    static string dir, disp;
    public static string[] Salidas() { if (disp == null) Buscar(); return disp.Split(new[] { "; " }, StringSplitOptions.None); }
    // Formato real con el que Windows manda el audio a la tarjeta, por ejemplo "32 BIT · 48 kHz".
    public static string Formato() {
        try {
            using (var lm = RegistryKey.OpenBaseKey(RegistryHive.LocalMachine, RegistryView.Registry64))
            using (var k = lm.OpenSubKey(@"SOFTWARE\Microsoft\Windows\CurrentVersion\MMDevices\Audio\Render\" + Salidas()[0] + @"\Properties")) {
                var b = k == null ? null : k.GetValue("{f19f064d-082c-4e27-bc73-6882a1bb8e4c},0") as byte[]; if (b == null || b.Length < 24) return "";
                return BitConverter.ToUInt16(b, 22) + " BIT · " + (BitConverter.ToUInt32(b, 12) / 1000.0).ToString("0.#", CultureInfo.InvariantCulture) + " kHz";
            }
        } catch (Exception) { return ""; }
    }
    static void Escribir(string ruta, string txt) {
        string tmp = ruta + ".tmp"; File.WriteAllText(tmp, txt, new UTF8Encoding(false));
        for (int i = 0; ; i++) {
            try { if (File.Exists(ruta)) File.Replace(tmp, ruta, null); else File.Move(tmp, ruta); return; }
            catch (IOException) { if (i >= 8) throw; Thread.Sleep(15); }
        }
    }
    static void Buscar() {
        using (var lm = RegistryKey.OpenBaseKey(RegistryHive.LocalMachine, RegistryView.Registry64)) {
            using (var k = lm.OpenSubKey(@"SOFTWARE\EqualizerAPO")) { if (k == null) throw new Exception("Equalizer APO no está instalado"); dir = (string)k.GetValue("ConfigPath"); }
            var l = new List<string>();
            using (var r = lm.OpenSubKey(@"SOFTWARE\Microsoft\Windows\CurrentVersion\MMDevices\Audio\Render"))
            using (var h = lm.OpenSubKey(@"SOFTWARE\EqualizerAPO\Child APOs"))
                if (r != null && h != null) { var hijos = new HashSet<string>(h.GetSubKeyNames(), StringComparer.OrdinalIgnoreCase); foreach (var g in r.GetSubKeyNames()) if (hijos.Contains(g)) l.Add(g); }
            if (l.Count == 0) throw new Exception("Activa tus altavoces en el Device Selector de Equalizer APO");
            disp = string.Join("; ", l.ToArray());
        }
    }
    public static void Aplicar(Estado e, bool forzarMono) {
        if (dir == null || disp == null) Buscar();
        Escribir(Path.Combine(dir, Archivo), e.Texto(disp, forzarMono));
        string cfg = Path.Combine(dir, "config.txt"), act = File.Exists(cfg) ? File.ReadAllText(cfg) : "";
        if (act.Trim() != Incluye) {
            if (act.Trim() != "") File.WriteAllText(Path.Combine(dir, "config-respaldo-" + DateTime.Now.ToString("yyyyMMdd-HHmmss") + ".txt"), act);
            Escribir(cfg, Incluye + "\r\n");
        }
    }
}

class Medidor {
    IMeter m; int n; DateTime prox = DateTime.MinValue; public float L, R, Pico;
    public void Leer() {
        float a = 0, b = 0;
        try {
            if (DateTime.Now > prox) { // cada 3 s por si cambia la salida
                prox = DateTime.Now.AddSeconds(3); m = null; IDev d; object o; var g = typeof(IMeter).GUID;
                if (((IDevEnum)new DevEnumCo()).GetDefault(0, 1, out d) == 0 && d.Activate(ref g, 23, IntPtr.Zero, out o) == 0) { m = (IMeter)o; m.Count(out n); }
            }
            if (m != null && n > 0) { var v = new float[n]; if (m.Channels(n, v) == 0) { a = v[0]; b = n > 1 ? v[1] : v[0]; } }
        } catch (COMException) { m = null; } catch (InvalidCastException) { m = null; }
        Pico = Math.Max(a, b); L = Math.Max(a, L * 0.86f); R = Math.Max(b, R * 0.86f);
    }
}

[Guid("1CB9AD4C-DBFA-4c32-B178-C2F568A703B2"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
interface IAudio { [PreserveSig] int Initialize(int modo, int flags, long dur, long per, IntPtr fmt, IntPtr ses); int Size(out uint n); int Lat(out long l); int Pad(out uint n); int Sup(int m, IntPtr f, out IntPtr c); [PreserveSig] int Mix(out IntPtr f); int Per(out long a, out long b); [PreserveSig] int Start(); [PreserveSig] int Stop(); int Reset(); int Ev(IntPtr h); [PreserveSig] int Service(ref Guid g, [MarshalAs(UnmanagedType.IUnknown)] out object o); }
[Guid("C8ADBD64-E71E-48a0-A4DE-185C395CD317"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
interface ICaptura { [PreserveSig] int Get(out IntPtr d, out uint n, out uint fl, out ulong p, out ulong q); [PreserveSig] int Release(uint n); [PreserveSig] int Next(out uint n); }

// Optimizador: mide el balance de lo que suena por octavas y decide correcciones suaves. No guarda ni graba audio.
class Optimizador {
    const int N = 8192;
    // balance aproximado de una mezcla musical equilibrada, en dB por octava (31 Hz a 16 kHz)
    static readonly double[] Meta = { -6, 0, 0, -2, -3.5, -6, -8.5, -11, -15, -22 };
    readonly double[] re = new double[N], im = new double[N], pot = new double[10], resp = new double[10]; double ganancia; int n, tira; public int Bloques; public int Sr = 48000;
    public void Olvida() { Bloques = 0; n = 0; Array.Clear(pot, 0, 10); }
    // Se descuenta lo que el propio panel ya cambio, para juzgar la cancion original y no perseguirse la cola.
    public void Filtros(Estado e) { for (int i = 0; i < 10; i++) resp[i] = e.RespEn(Estado.Fc[i]); ganancia = e.Master - e.Reserva(); n = 0; tira = Sr / 3; }
    public void Muestra(double v) { if (tira > 0) { tira--; return; } re[n++] = v; if (n == N) { n = 0; Analiza(); } }
    void Analiza() {
        for (int i = 0; i < N; i++) { re[i] *= 0.5 - 0.5 * Math.Cos(2 * Math.PI * i / N); im[i] = 0; }
        for (int i = 1, j = 0; i < N; i++) { int b = N >> 1; for (; (j & b) != 0; b >>= 1) j ^= b; j ^= b; if (i < j) { double t = re[i]; re[i] = re[j]; re[j] = t; } }
        for (int L = 2; L <= N; L <<= 1) {
            double w = -2 * Math.PI / L, cw = Math.Cos(w), sw = Math.Sin(w);
            for (int i = 0; i < N; i += L) { double c = 1, s = 0; for (int k = i, h = L / 2; k < i + h; k++) { double a = re[k + h] * c - im[k + h] * s, b = re[k + h] * s + im[k + h] * c; re[k + h] = re[k] - a; im[k + h] = im[k] - b; re[k] += a; im[k] += b; double t = c * cw - s * sw; s = c * sw + s * cw; c = t; } }
        }
        var p = new double[10]; double total = 0;
        for (int i = 0; i < 10; i++) { int a = Math.Max(1, (int)(Estado.Fc[i] / 1.414 * N / Sr + 0.5)), b = Math.Min(N / 2, (int)(Estado.Fc[i] * 1.414 * N / Sr + 0.5)); for (int k = a; k < b; k++) p[i] += re[k] * re[k] + im[k] * im[k]; p[i] *= 16.0 / 3 / ((double)N * N) * Math.Pow(10, -Math.Max(-30, resp[i]) / 10); total += p[i]; }
        if (10 * Math.Log10(total + 1e-20) - ganancia < -58) return; // pausa o silencio: no se aprende de eso
        double alfa = Math.Max(0.028, 1.0 / (Bloques + 1)); for (int i = 0; i < 10; i++) pot[i] += (p[i] - pot[i]) * alfa; Bloques++;
    }
    static double Cae(double v, double a, double b) { return Estado.Lim((b - v) / (b - a), 0, 1); }
    // Devuelve true si movio algo. Cada paso es de 1 dB como maximo para que no se note el cambio.
    public bool Decide(Estado e) {
        if (Bloques < 12) return false; var falta = new double[10]; double r = 0;
        for (int i = 0; i < 10; i++) falta[i] = Meta[i] - 10 * Math.Log10(pot[i] + 1e-20);
        for (int i = 3; i <= 6; i++) r += falta[i] / 4; for (int i = 0; i < 10; i++) falta[i] -= r;
        int ini = e.Interna ? 4 : 3; var q = new double[10]; var d = new double[10];
        // si en una zona casi no hay sonido (voz sola, grabacion vieja) no se inventa: subirla solo traeria ruido
        for (int i = ini; i < 10; i++) q[i] = Estado.Lim(0.5 * falta[i], i == 9 ? -3 : -4, i == 9 ? 2 : 3) * Cae(falta[i], 10, 15);
        for (int i = ini; i < 10; i++) { double a = i > ini ? q[i - 1] : q[i], b = i < 9 ? q[i + 1] : q[i]; d[i] = 0.6 * q[i] + 0.2 * a + 0.2 * b; }
        double fg = (falta[1] + falta[2]) / 2, g = e.Interna ? 0 : Estado.Lim(3 + 0.4 * fg, 1, 5) * Cae(fg, 12, 18), dif = Math.Abs(g - e.IaGrave);
        for (int i = 0; i < 10; i++) dif = Math.Max(dif, Math.Abs(d[i] - e.IaEq[i])); if (dif < 0.7) return false;
        for (int i = 0; i < 10; i++) e.IaEq[i] = Math.Round((e.IaEq[i] + Estado.Lim(d[i] - e.IaEq[i], -1, 1)) * 10) / 10; e.IaGrave = Math.Round((e.IaGrave + Estado.Lim(g - e.IaGrave, -1, 1)) * 10) / 10; return true;
    }
}

// Escucha la salida de Windows solo mientras hay sonido; en silencio se cierra para no impedir la suspension de la PC.
class Escucha {
    IAudio c; ICaptura cap; int ch; DateTime ultimo = DateTime.MinValue, prox = DateTime.MinValue; float[] buf = new float[0];
    public void Cierra() { if (cap != null) Marshal.ReleaseComObject(cap); if (c != null) { c.Stop(); Marshal.ReleaseComObject(c); } cap = null; c = null; }
    public void Lee(Optimizador o, float pico) {
        if (pico > 0.0003f) ultimo = DateTime.Now; if ((DateTime.Now - ultimo).TotalSeconds > 10) { if (c != null) Cierra(); return; }
        try {
            if (c == null) { if (DateTime.Now < prox) return; prox = DateTime.Now.AddSeconds(3); if (!Abre(o)) { Cierra(); return; } }
            uint n, fl; IntPtr d; ulong p, q; int hr;
            while ((hr = cap.Next(out n)) == 0 && n > 0) {
                if ((hr = cap.Get(out d, out n, out fl, out p, out q)) != 0) break; int t = (int)n * ch; if (buf.Length < t) buf = new float[t]; Marshal.Copy(d, buf, 0, t); cap.Release(n); if ((fl & 2) != 0) continue;
                for (int i = 0; i < t; i += ch) o.Muestra(ch > 1 ? (buf[i] + buf[i + 1]) * 0.5 : buf[i]);
            }
            if (hr != 0) Cierra();
        } catch (Exception) { try { Cierra(); } catch (Exception) { } c = null; cap = null; }
    }
    bool Abre(Optimizador o) {
        IDev d; object x; var g = typeof(IAudio).GUID; if (((IDevEnum)new DevEnumCo()).GetDefault(0, 1, out d) != 0 || d.Activate(ref g, 23, IntPtr.Zero, out x) != 0) return false; c = (IAudio)x;
        IntPtr f; if (c.Mix(out f) != 0) return false; ch = Marshal.ReadInt16(f, 2); o.Sr = Marshal.ReadInt32(f, 4); bool ok = Marshal.ReadInt16(f, 14) == 32 && c.Initialize(0, 0x20000, 10000000, 0, f, IntPtr.Zero) == 0; Marshal.FreeCoTaskMem(f); if (!ok) return false;
        g = typeof(ICaptura).GUID; if (c.Service(ref g, out x) != 0) return false; cap = (ICaptura)x; return c.Start() == 0;
    }
}

class Consola : Form {
    public static EventWaitHandle Mostrar; Conector con = new Conector(); NotifyIcon bandeja; bool salir, visible; DateTime proxJack = DateTime.MinValue;
    const int W = 1564, H = 680, M = 1180; // M: ancho de la consola; a su derecha va la bocina
    Estado e = Estado.Leer(true); Medidor med = new Medidor(); bool sucio = true; string error = null; int arrastra = -1; float agarre;
    System.Windows.Forms.Timer reloj = new System.Windows.Forms.Timer();
    // faders: 0 izq, 1 der, 2..11 ecualizador, 12 master, 13 voz, 14 musica
    static readonly RectangleF[] Fad = CrearFaders();
    static readonly RectangleF BOn = new RectangleF(978, 24, 128, 38), BMono = new RectangleF(62, 566, 112, 58), BBass = new RectangleF(186, 566, 150, 58), BIa = new RectangleF(348, 566, 150, 58), BDem = new RectangleF(510, 566, 122, 58), BProt = new RectangleF(644, 566, 172, 58), BPlano = new RectangleF(828, 566, 98, 58);
    static readonly string[] Nom = { "31", "62", "125", "250", "500", "1K", "2K", "4K", "8K", "16K" };
    // VOZ y MUSICA solo existen en pantalla mientras Demucs esta en vivo
    static bool conDemucs; static int NFad { get { return conDemucs ? 15 : 13; } }
    static void PonDemucs(bool si) { conDemucs = si; int[] q = { 0, 1, 13, 14 }; for (int i = 0; i < 4; i++) Fad[q[i]] = si ? new RectangleF(65 + i * 46, 290, 46, 210) : i < 2 ? new RectangleF(76 + i * 86, 290, 66, 210) : new RectangleF(-999, 0, 1, 100); }
    static RectangleF[] CrearFaders() {
        var r = new RectangleF[15]; r[13] = r[14] = new RectangleF(-999, 0, 1, 100); r[0] = new RectangleF(76, 290, 66, 210); r[1] = new RectangleF(162, 290, 66, 210);
        for (int i = 0; i < 10; i++) r[2 + i] = new RectangleF(288 + i * 63, 290, 58, 210);
        r[12] = new RectangleF(964, 180, 76, 390); return r;
    }
    public Consola(bool oculta) {
        visible = !oculta; LeeLado();
        Text = "Consola Viva"; BackColor = Color.FromArgb(150, 154, 162); DoubleBuffered = true; ResizeRedraw = true; StartPosition = FormStartPosition.CenterScreen;
        float k; using (var g = CreateGraphics()) k = g.DpiX / 96f;
        var a = Screen.PrimaryScreen.WorkingArea; k = Math.Min(k, Math.Min(a.Width * 0.95f / W, a.Height * 0.88f / H));
        ClientSize = new Size((int)(W * k), (int)(H * k)); MinimumSize = new Size(700, 440);
        try { Icon = Icon.ExtractAssociatedIcon(Application.ExecutablePath); } catch (ArgumentException) { }
        reloj.Interval = 40; reloj.Tick += delegate { Paso(); };
        SystemEvents.SessionEnding += delegate { Proteger(); };
    }
    public void Iniciar() {
        var m = new ContextMenu(); m.MenuItems.Add("Abrir panel", delegate { Abrir(); });
        m.MenuItems.Add("Salir (deja la bocina protegida)", delegate { salir = true; Close(); Application.Exit(); });
        bandeja = new NotifyIcon { Icon = Icon, Text = "Consola Viva", ContextMenu = m, Visible = true }; bandeja.MouseClick += delegate(object o, MouseEventArgs a) { if (a.Button == MouseButtons.Left) Abrir(); };
        reloj.Start();
    }
    void Abrir() { visible = true; Show(); if (WindowState == FormWindowState.Minimized) WindowState = FormWindowState.Normal; Activate(); }
    protected override void SetVisibleCore(bool v) { if (v && !visible) { if (!IsHandleCreated) CreateHandle(); v = false; } base.SetVisibleCore(v); }
    Optimizador opt = new Optimizador(); Escucha escucha = new Escucha(); DateTime proxIa = DateTime.MinValue, proxTope = DateTime.MinValue;
    DemucsVivo demucs = new DemucsVivo(); DateTime proxVol = DateTime.MinValue; public static EventWaitHandle PideDemucs;
    void AlternaDemucs() { if (demucs.Activo) demucs.Apaga(false); else if (DemucsVivo.Instalado) demucs.Enciende(); else demucs.Situacion = "error: falta la carpeta demucs junto al programa"; }
    void PasoDemucs() {
        if (PideDemucs != null && PideDemucs.WaitOne(0)) AlternaDemucs();
        demucs.Voz = (float)Estado.Lin(e.Voz); demucs.Musica = (float)Estado.Lin(e.Musica);
        bool vivo = demucs.Activo && demucs.Situacion == "en vivo"; if (vivo != conDemucs) { if (arrastra > 12 || arrastra < 2) arrastra = -1; PonDemucs(vivo); }
        // un programa cerrado mientras estaba atenuado recupera su volumen en cuanto vuelve a sonar
        if (!demucs.Activo && demucs.Vol.Pendiente && DateTime.Now > proxVol) { proxVol = DateTime.Now.AddMilliseconds(500); try { demucs.Vol.Restaura(); } catch (Exception) { } }
    }
    void Paso() {
        PasoDemucs();
        if (Mostrar != null && Mostrar.WaitOne(0)) Abrir();
        if (DateTime.Now > proxJack) {
            proxJack = DateTime.Now.AddMilliseconds(200); bool antes = con.Confirmado, interna = !con.Audifonos(); if (antes != con.Confirmado) sucio = true;
            if (interna != e.Interna) { if (sucio) try { e.Guardar(); } catch (Exception) { } e = Estado.Leer(interna); arrastra = -1; sucio = true; }
        }
        bool ve = Visible && WindowState != FormWindowState.Minimized, piensa = e.Ia && e.Encendido; med.Leer();
        if (med.Pico > 0.98f && e.Margen < 6 && DateTime.Now > proxTope && e.Refuerza()) { e.Margen += 1; sucio = true; proxTope = DateTime.Now.AddMilliseconds(700); }
        if (piensa) {
            escucha.Lee(opt, Math.Max(med.L, med.R));
            if (DateTime.Now > proxIa) { proxIa = DateTime.Now.AddSeconds(1); if (opt.Decide(e)) { sucio = true; proxIa = DateTime.Now.AddSeconds(3); } }
        } else { escucha.Cierra(); if (opt.Bloques > 0) opt.Olvida(); }
        if (sucio && DateTime.Now > proxAplicar) { Aplicar(); opt.Filtros(e); }
        if (ve) Invalidate();
    }
    // Sin la mezcladora abierta nadie vigila el conector: se deja siempre el perfil de la bocina.
    public void Proteger() { demucs.Apaga(true); if (sucio) try { e.Guardar(); sucio = false; } catch (Exception) { } try { Apo.Aplicar(Estado.Leer(true), true); } catch (Exception) { } reloj.Stop(); }
    protected override void OnFormClosing(FormClosingEventArgs a) {
        if (!salir && a.CloseReason == CloseReason.UserClosing) { a.Cancel = true; Hide(); return; }
        Proteger(); if (bandeja != null) bandeja.Visible = false; base.OnFormClosing(a);
    }
    public void ElegirExterna() { con.Manual = true; }
    public void Vista(bool interna) { e = Estado.Leer(interna); if (!interna) { e.Bass = true; e.Ia = true; e.IaGrave = 3.5; e.IaEq = new double[] { 0, 0, 0, -1, -0.6, 0, 0.8, 1.2, 1.5, 1 }; } }
    public void VistaDemucs() { PonDemucs(true); demucs.Situacion = "en vivo"; e.Voz = -20; e.Musica = 0; }
    void Aplicar() { sucio = false; try { Apo.Aplicar(e, !con.Confirmado); e.Guardar(); error = null; } catch (Exception x) { error = x.Message; proxAplicar = DateTime.Now.AddSeconds(2); sucio = true; } }
    DateTime proxAplicar = DateTime.MinValue;
    bool EsMono { get { return !e.Interna || e.Mono || !con.Confirmado; } }
    double Val(int i) { return i == 0 ? e.Izq : i == 1 ? e.Der : i == 12 ? e.Master : i == 13 ? e.Voz : i == 14 ? e.Musica : e.Eq[i - 2]; }
    void Pon(int i, double v) {
        bool eq = i >= 2 && i < 12; v = Estado.Lim(Math.Round(v * 2) / 2, eq ? -12 : -60, eq ? 12 : i > 12 ? 6 : 0);
        if (eq && Math.Abs(v) < 0.6) v = 0;
        if (i == 0) e.Izq = v; else if (i == 1) e.Der = v; else if (i == 12) e.Master = v; else if (i == 13) e.Voz = v; else if (i == 14) e.Musica = v; else e.Eq[i - 2] = v; sucio = true;
    }
    static bool EsEq(int i) { return i >= 2 && i < 12; }
    // posicion 0 (abajo) a 1 (arriba); volumen con curva para mas precision cerca de 0 dB
    static double APos(int i, double v) { return EsEq(i) ? (v + 12) / 24 : Math.Pow((v + 60) / (i > 12 ? 66 : 60), 2); }
    static double AVal(int i, double p) { p = Estado.Lim(p, 0, 1); return EsEq(i) ? p * 24 - 12 : Math.Sqrt(p) * (i > 12 ? 66 : 60) - 60; }
    static float YDe(int i, double v) { var r = Fad[i]; return (float)(r.Bottom - 28 - APos(i, v) * (r.Height - 56)); }
    void Escala(out float k, out float ox, out float oy) { k = Math.Min(ClientSize.Width / (float)W, ClientSize.Height / (float)H); ox = (float)Math.Round((ClientSize.Width - W * k) / 2); oy = (float)Math.Round((ClientSize.Height - H * k) / 2); }
    PointF Pt(Point p) { float k, x, y; Escala(out k, out x, out y); return k <= 0 ? PointF.Empty : new PointF((p.X - x) / k - OX, (p.Y - y) / k); }
    int Sobre(PointF p) { for (int i = 0; i < NFad; i++) if (Fad[i].Contains(p)) return i; return -1; }
    protected override void OnMouseDown(MouseEventArgs a) {
        var p = Pt(a.Location); int i = Sobre(p);
        if (i >= 0) {
            if (a.Button == MouseButtons.Right || a.Clicks == 2) { Pon(i, 0); return; }
            if (a.Button != MouseButtons.Left) return;
            float y = YDe(i, Val(i)); agarre = Math.Abs(p.Y - y) < 24 ? p.Y - y : 0; arrastra = i; Mover(p); return;
        }
        if (a.Button != MouseButtons.Left) return;
        if (EnBocina(p)) { if (a.Clicks == 2) { izq = !izq; GuardaLado(); } else { mueveBoc = true; agarreBoc = p.X - BX; } return; }
        if (BOn.Contains(p)) e.Encendido = !e.Encendido; else if (BMono.Contains(p) && e.Interna) e.Mono = !e.Mono; else if (BBass.Contains(p) && !e.Interna) { e.Bass = !e.Bass; e.Margen = 0; }
        else if (BDem.Contains(p)) { AlternaDemucs(); return; }
        else if (BIa.Contains(p)) { e.Ia = !e.Ia; e.Margen = 0; e.IaEq = new double[10]; e.IaGrave = 0; }
        else if (BProt.Contains(p)) {
            if (con.Confirmado) { MessageBox.Show(this, "La mezcladora cambia sola: conecta o desconecta el cable y verás el cambio aquí.", "Salida"); return; }
            if (con.Manual) con.Manual = false;
            else if (MessageBox.Show(this, "¿Tienes conectada la bocina externa o los audífonos?\n\nSe quitará la protección de graves. Antes de desconectar el cable, vuelve a tocar este botón para proteger tu bocina interna.", "Usar salida externa", MessageBoxButtons.YesNo, MessageBoxIcon.Question) == DialogResult.Yes) con.Manual = true;
            proxJack = DateTime.MinValue; return;
        }
        else if (BPlano.Contains(p)) { e.Eq = new double[10]; e.Margen = 0; }
        else return;
        sucio = true;
    }
    void Mover(PointF p) { var r = Fad[arrastra]; Pon(arrastra, AVal(arrastra, (r.Bottom - 28 - (p.Y - agarre)) / (r.Height - 56))); }
    protected override void OnMouseMove(MouseEventArgs a) { var p = Pt(a.Location); if (mueveBoc) { ArrastraBocina(p.X); Cursor = Cursors.SizeWE; return; } if (arrastra >= 0) Mover(p); Cursor = EnBocina(p) ? Cursors.SizeWE : Sobre(p) >= 0 || BProt.Contains(p) || BIa.Contains(p) || BDem.Contains(p) || BOn.Contains(p) || (BMono.Contains(p) && e.Interna) || (BBass.Contains(p) && !e.Interna) || BPlano.Contains(p) ? Cursors.Hand : Cursors.Default; }
    protected override void OnMouseUp(MouseEventArgs a) { arrastra = -1; if (mueveBoc) { mueveBoc = false; GuardaLado(); Invalidate(); } }
    protected override void OnMouseWheel(MouseEventArgs a) { int i = Sobre(Pt(a.Location)); if (i >= 0) Pon(i, Val(i) + Math.Sign(a.Delta)); }

    // ---------- dibujo ----------
    static readonly Color Silk = Color.FromArgb(28, 36, 58), Gris = Color.FromArgb(96, 103, 116), Ambar = Color.FromArgb(255, 176, 52), Verde = Color.FromArgb(66, 214, 108), Rojo = Color.FromArgb(255, 84, 70), Azul = Color.FromArgb(120, 230, 170);
    static GraphicsPath Redondo(RectangleF r, float d) { var p = new GraphicsPath(); p.AddArc(r.X, r.Y, d, d, 180, 90); p.AddArc(r.Right - d, r.Y, d, d, 270, 90); p.AddArc(r.Right - d, r.Bottom - d, d, d, 0, 90); p.AddArc(r.X, r.Bottom - d, d, d, 90, 90); p.CloseFigure(); return p; }
    static void Llena(Graphics g, RectangleF r, float d, Color a, Color b, Color borde) { using (var p = Redondo(r, d)) using (var br = new LinearGradientBrush(RectangleF.Inflate(r, 1, 1), a, b, 90f)) using (var pe = new Pen(borde)) { g.FillPath(br, p); g.DrawPath(pe, p); } }
    static void Txt(Graphics g, string s, float tam, FontStyle f, Color c, RectangleF r) { using (var fo = new Font("Arial", tam, f, GraphicsUnit.Pixel)) using (var b = new SolidBrush(c)) using (var sf = new StringFormat { Alignment = StringAlignment.Center, LineAlignment = StringAlignment.Center, FormatFlags = StringFormatFlags.NoWrap }) g.DrawString(s, fo, b, r, sf); }
    static byte B(double v) { return (byte)Math.Max(0, Math.Min(255, v)); }

    // ----- texturas procedurales -----
    static double Azar(int x, int y, int s) { unchecked { uint h = (uint)(x * 374761393 + y * 668265263 + s * 1274126177); h = (h ^ (h >> 13)) * 1274126177; return ((h ^ (h >> 16)) & 0xffff) / 65535.0; } }
    // ruido suave que se repite sin costuras cada "celdas"
    static double Ruido(double x, double y, int celdas, int s) {
        int a = (int)x, b = (int)y; double u = x - a, v = y - b; u = u * u * (3 - 2 * u); v = v * v * (3 - 2 * v); int a0 = a % celdas, b0 = b % celdas, a1 = (a + 1) % celdas, b1 = (b + 1) % celdas;
        double p = Azar(a0, b0, s), q = Azar(a1, b0, s), r = Azar(a0, b1, s), t = Azar(a1, b1, s); return (p + (q - p) * u) * (1 - v) + (r + (t - r) * u) * v;
    }
    static Bitmap DePixeles(int w, int h, int[] px) {
        var b = new Bitmap(w, h, System.Drawing.Imaging.PixelFormat.Format32bppArgb); var d = b.LockBits(new Rectangle(0, 0, w, h), System.Drawing.Imaging.ImageLockMode.WriteOnly, b.PixelFormat);
        Marshal.Copy(px, 0, d.Scan0, px.Length); b.UnlockBits(d); return b;
    }
    // superficie rugosa: se calcula el relieve y se ilumina desde arriba a la izquierda
    static Bitmap Rugosa(Color c, int grano, double relieve, double mancha, int s) {
        const int n = 512; var h = new double[n * n]; var px = new int[n * n]; int fino = n / grano, medio = Math.Max(4, fino / 3);
        for (int y = 0; y < n; y++) for (int x = 0; x < n; x++) h[y * n + x] = Ruido(x * fino / (double)n, y * fino / (double)n, fino, s) + 0.7 * Ruido(x * medio / (double)n, y * medio / (double)n, medio, s + 1);
        for (int y = 0; y < n; y++) for (int x = 0; x < n; x++) {
            double z = h[y * n + x], dz = 2 * z - h[y * n + (x + 1) % n] - h[(y + 1) % n * n + x];
            double l = 1 - relieve * dz + mancha * (Ruido(x * 7 / (double)n, y * 7 / (double)n, 7, s + 2) - 0.5) + 0.05 * (Azar(x, y, s + 3) - 0.5), brillo = Math.Max(0, -dz * relieve - 0.16) * 90;
            px[y * n + x] = 255 << 24 | B(c.R * l + brillo) << 16 | B(c.G * l + brillo) << 8 | B(c.B * l + brillo);
        }
        return DePixeles(n, n, px);
    }
    // tapa de fader moldeada: orillas biseladas, hueco para el dedo, estrias y linea central
    static Bitmap Tapa(int an, int al, Color c, Color linea) {
        const int k = 4; int w = an * k, h = al * k; var px = new int[w * h];
        for (int y = 0; y < h; y++) for (int x = 0; x < w; x++) {
            double u = (x + 0.5) / w * 2 - 1, v = (y + 0.5) / h * 2 - 1, av = Math.Abs(v), au = Math.Abs(u), rad = 4 * k;
            double qx = Math.Max(0, au * w / 2 - (w / 2.0 - rad)), qy = Math.Max(0, av * h / 2 - (h / 2.0 - rad)), alfa = Math.Max(0, Math.Min(1, (rad - Math.Sqrt(qx * qx + qy * qy)) / k + 0.5));
            double l = 0.80;
            if (av > 0.8) l += v < 0 ? 0.24 : -0.36 * (av - 0.6) / 0.4; else { l += 0.26 * v / 0.8; if (av > 0.13) l += 0.13 * Math.Sin(v * Math.PI * 2 * 7.5); }
            if (au > 0.86) l += u < 0 ? 0.10 : -0.24; l -= 0.10 * u * u; l += 0.05 * (Azar(x / 2, y / 2, 5) - 0.5); double sp = Math.Exp(-Math.Pow((v + 0.86) / 0.06, 2)) * 34;
            Color q = av < 0.055 ? linea : c; if (av >= 0.055 && av < 0.10) l *= 0.62;
            px[y * w + x] = (int)(alfa * 255) << 24 | B(q.R * l + sp) << 16 | B(q.G * l + sp) << 8 | B(q.B * l + sp);
        }
        return DePixeles(w, h, px);
    }
    static readonly Bitmap TxLamina = Rugosa(Color.FromArgb(238, 237, 231), 3, 0.045, 0.02, 11), TxPlastico = Rugosa(Color.FromArgb(42, 47, 58), 4, 0.16, 0.05, 23);
    static readonly Bitmap TpBlanca = Tapa(36, 46, Color.FromArgb(246, 246, 242), Color.FromArgb(24, 24, 26)), TpEq = Tapa(34, 46, Color.FromArgb(54, 60, 74), Color.FromArgb(250, 250, 250)), TpMaster = Tapa(52, 50, Color.FromArgb(206, 46, 40), Color.FromArgb(255, 255, 255)), TpVerde = Tapa(34, 46, Color.FromArgb(44, 176, 86), Color.FromArgb(255, 255, 255)), TpApagada = Tapa(34, 46, Color.FromArgb(158, 161, 167), Color.FromArgb(224, 225, 228));
    static void Textura(Graphics g, GraphicsPath p, Bitmap t) { using (var b = new TextureBrush(t)) { float k = g.Transform.Elements[0]; b.ScaleTransform(1 / k, 1 / k); g.FillPath(b, p); } }
    static void Disco(Graphics g, float x, float y, float r, Color a, Color b) { using (var br = new LinearGradientBrush(new RectangleF(x - r - 1, y - r - 1, 2 * r + 2, 2 * r + 2), a, b, 55f)) g.FillEllipse(br, x - r, y - r, 2 * r, 2 * r); }
    static void Sombra(Graphics g, RectangleF r, float d, int n, int alfa, float baja) { for (int i = n; i > 0; i--) { var q = RectangleF.Inflate(r, i, i); q.Offset(0, baja); using (var p = Redondo(q, d + i * 2)) using (var b = new SolidBrush(Color.FromArgb(alfa, 0, 0, 0))) g.FillPath(b, p); } }
    // metal torneado: el brillo cambia con el angulo, como en un tornillo real
    static void Metal(Graphics g, float x, float y, float r, int s) {
        for (int i = 0; i < 90; i++) { double a = i * 4 * Math.PI / 180, l = 128 + 62 * Math.Cos(2 * a + 0.9) + 22 * Math.Cos(5 * a + s) + 16 * (Azar(i, s, 9) - 0.5); using (var b = new SolidBrush(Color.FromArgb(B(l), B(l + 2), B(l + 6)))) g.FillPie(b, x - r, y - r, 2 * r, 2 * r, i * 4, 5.2f); }
        using (var p = new Pen(Color.FromArgb(70, 0, 0, 0), 0.6f)) for (float q = r - 2; q > 2; q -= 2) g.DrawEllipse(p, x - q, y - q, 2 * q, 2 * q);
        using (var p = new Pen(Color.FromArgb(20, 20, 22), 1.2f)) g.DrawEllipse(p, x - r, y - r, 2 * r, 2 * r);
    }
    static void Tornillo(Graphics g, float x, float y, int s, float r = 9) { // cabeza Allen en su hueco, como los de la bocina
        Disco(g, x, y, r + 1.6f, Color.FromArgb(120, 122, 124), Color.FromArgb(250, 250, 248)); Metal(g, x, y, r, s); Disco(g, x, y, r * 0.72f, Color.FromArgb(206, 206, 204), Color.FromArgb(104, 104, 106));
        var h = new PointF[6]; for (int i = 0; i < 6; i++) h[i] = new PointF(x + r * 0.46f * (float)Math.Cos(i * Math.PI / 3 + s), y + r * 0.46f * (float)Math.Sin(i * Math.PI / 3 + s));
        using (var b = new SolidBrush(Color.FromArgb(34, 34, 37))) g.FillPolygon(b, h); using (var p = new Pen(Color.FromArgb(150, 235, 235, 235), 0.7f)) g.DrawPolygon(p, h);
    }
    static void Conector(Graphics g, float x, float y, int s) { // entrada de 1/4 con tuerca
        Sombra(g, new RectangleF(x - 21, y - 21, 42, 42), 41, 6, 22, 3);
        var h = new PointF[6]; for (int i = 0; i < 6; i++) h[i] = new PointF(x + 22 * (float)Math.Cos(i * Math.PI / 3 + 0.2), y + 22 * (float)Math.Sin(i * Math.PI / 3 + 0.2));
        using (var b = new LinearGradientBrush(new RectangleF(x - 23, y - 23, 46, 46), Color.FromArgb(72, 74, 79), Color.FromArgb(18, 18, 20), 60f)) g.FillPolygon(b, h); using (var p = new Pen(Color.FromArgb(120, 150, 154, 162), 1)) g.DrawPolygon(p, h);
        Metal(g, x, y, 14.5f, s); Disco(g, x, y, 9.5f, Color.FromArgb(4, 4, 5), Color.FromArgb(40, 41, 45)); Disco(g, x + 0.8f, y + 1, 7, Color.Black, Color.FromArgb(14, 14, 16));
    }
    static void Seccion(Graphics g, RectangleF r, string t) { // recuadro serigrafiado con su etiqueta blanca
        using (var p = Redondo(r, 16)) using (var b = new SolidBrush(Color.FromArgb(16, 40, 70, 130))) using (var pe = new Pen(Color.FromArgb(215, Silk), 1.8f)) { g.FillPath(b, p); g.DrawPath(pe, p); }
        float w; using (var f = new Font("Arial", 13, FontStyle.Bold, GraphicsUnit.Pixel)) w = g.MeasureString(t, f).Width + 18;
        var q = new RectangleF(r.X + (r.Width - w) / 2, r.Y - 10, w, 20); using (var p = Redondo(q, 6)) using (var b = new SolidBrush(Silk)) g.FillPath(b, p); Txt(g, t, 13, FontStyle.Bold, Color.White, q);
    }
    static void Ranura(Graphics g, int i) {
        var r = Fad[i]; float x = r.X + r.Width / 2; bool eq = EsEq(i); double[] m = eq ? new double[] { 12, 9, 6, 3, 0, -3, -6, -9, -12 } : i > 12 ? new double[] { 6, 0, -5, -10, -20, -30, -60 } : new double[] { 0, -5, -10, -15, -20, -30, -40, -60 }; float a = i == 12 ? 26 : 18;
        foreach (double d in m) {
            float y = YDe(i, d); bool f = d == 0 || (eq && d % 6 == 0) || (!eq && d % 10 == 0); using (var p = new Pen(Color.FromArgb(f ? 235 : 130, Silk), d == 0 ? 2.2f : 1.1f)) { g.DrawLine(p, x - a, y, x - 8, y); g.DrawLine(p, x + 8, y, x + a, y); }
            if (!eq && f && (i == 12 || i == 0 || !conDemucs)) Txt(g, d == -60 ? "∞" : (-d).ToString("0"), d == -60 ? 14 : 10, FontStyle.Bold, Silk, new RectangleF(x - a - 19, y - 8, 18, 16));
            if (i == 2 && f) Txt(g, d > 0 ? "+" + d : d.ToString(), 10, FontStyle.Bold, Silk, new RectangleF(x - a - 26, y - 8, 26, 16));
        }
        var s = new RectangleF(x - 4.5f, r.Y + 8, 9, r.Height - 16); using (var p = Redondo(RectangleF.Inflate(s, 1.5f, 1.5f), 9)) using (var b = new LinearGradientBrush(RectangleF.Inflate(s, 3, 3), Color.FromArgb(110, 114, 122), Color.FromArgb(255, 255, 255), 90f)) g.FillPath(b, p);
        using (var p = Redondo(s, 8)) using (var b = new LinearGradientBrush(RectangleF.Inflate(s, 1, 1), Color.Black, Color.FromArgb(30, 31, 34), 0f)) g.FillPath(b, p);
        using (var p = new Pen(Color.FromArgb(96, 99, 106), 1.6f)) g.DrawLine(p, x, s.Y + 5, x, s.Bottom - 5);
    }
    // ----- monitor de estudio blanco, calculado pixel por pixel (medidas en unidades de la ventana) -----
    static float BX = 1194; const float BY = 62, BW = 350, BH = 556, CX = 175, TY = 112, WY = 352;
    // La bocina va a la izquierda o a la derecha. Las medidas de la consola no cambian: solo se recorre su origen (OX).
    bool izq, mueveBoc; float agarreBoc; float OX { get { return izq ? W - M : 0; } }
    static string ArchivoVista { get { return Path.Combine(Estado.Carpeta, "vista.ini"); } }
    void Acomoda() { BX = izq ? 20 - OX : 1194; }
    void LeeLado() { try { izq = File.ReadAllText(ArchivoVista).Trim() == "bocina=izquierda"; } catch (Exception) { izq = false; } Acomoda(); }
    void GuardaLado() { Acomoda(); try { Directory.CreateDirectory(Estado.Carpeta); File.WriteAllText(ArchivoVista, izq ? "bocina=izquierda" : "bocina=derecha"); } catch (Exception) { } }
    void ArrastraBocina(float x) { float a = Math.Max(4, Math.Min(W - BW - 4, x + OX - agarreBoc)); izq = a + BW / 2 < W / 2; BX = a - OX; Invalidate(); }
    static bool EnBocina(PointF p) { return new RectangleF(BX, BY, BW, BH).Contains(p); }
    static double Paso01(double a, double b, double x) { x = Math.Max(0, Math.Min(1, (x - a) / (b - a))); return x * x * (3 - 2 * x); }
    static Bitmap PintaBocina(bool soloCono) {
        const int k = 2; int w = (int)BW * k, h = (int)BH * k; var px = new int[w * h];
        for (int j = 0; j < h; j++) for (int i = 0; i < w; i++) {
            double x = (i + 0.5) / k, y = (j + 0.5) / k, dx = x - CX, dt = Math.Sqrt(dx * dx + (y - TY) * (y - TY)), dw = Math.Sqrt(dx * dx + (y - WY) * (y - WY)), gr = Azar(i, j, 61) - 0.5, R, G, Z, l, alfa = 1;
            double lt = dt < 0.01 ? 0 : -(0.45 * dx + 0.89 * (y - TY)) / dt, lw = dw < 0.01 ? 0 : -(0.45 * dx + 0.89 * (y - WY)) / dw; // cuanto mira cada punto hacia la luz
            if (soloCono) { alfa = Math.Max(0, Math.Min(1, (94.5 - dw) * k)); if (alfa <= 0) continue; }
            if (dt < 98 && !soloCono) { // placa del tweeter con guia de onda
                R = 238; G = 236; Z = 229; double u = dt / 98; l = 1 - 0.13 * lt * Math.Pow(1 - u, 0.6) * Paso01(0.98, 0.6, u) + 0.008 * gr;
                if (dt < 37) {
                    double p = (dx + y - TY) / 1.414 / 4.6 + 100, q = (dx - y + TY) / 1.414 / 4.6 + 100, a = Math.Abs(p - Math.Floor(p) - 0.5) * 2, b = Math.Abs(q - Math.Floor(q) - 0.5) * 2; bool arriba = ((int)p + (int)q) % 2 == 0;
                    double fondo = dt < 24 ? 34 + 20 * Math.Max(0, lt) : 128, hilo = Math.Max(Paso01(0.50, 0.68, a) * (arriba ? 1 : 0.82), Paso01(0.50, 0.68, b) * (arriba ? 0.82 : 1)); R = G = Z = fondo + (214 - fondo) * hilo; Z += 3; l = 1 + 0.06 * lt; if (dt > 35) l *= 0.55;
                }
                if (dt > 97) l *= 0.45;
            } else if (dw < 154) {
                if (dw >= 118) { R = 238; G = 236; Z = 228; double u = (dw - 118) / 36, pen = Paso01(0.45, 1, u) - 1.1 * Paso01(0.45, 0, u); l = 0.97 + 0.17 * lw * pen + 0.008 * gr; if (dw < 119.2) l *= 0.6; }
                else if (dw >= 94) { R = 44; G = 49; Z = 61; double u = (dw - 106) / 12; l = 0.86 + 0.62 * lw * u * (1 - 0.35 * u * u) + 0.10 * gr; double sp = Math.Exp(-Math.Pow((u * lw - 0.55) / 0.22, 2)) * Math.Max(0, lw) * 20; R += sp; G += sp; Z += sp; if (dw < 95.5 || dw > 116.5) l *= 0.6; }
                else if (dw >= 40.5) { R = 231; G = 231; Z = 234; double u = (dw - 40.5) / 53.5; l = 0.985 - 0.085 * lw - 0.07 * (1 - u) * (1 - u) + 0.014 * gr - 0.10 * Paso01(0.93, 1, u); }
                else if (dw >= 38) { R = 30; G = 33; Z = 42; l = 1; }
                else { R = 238; G = 238; Z = 240; double u = dw / 38; l = 0.985 + 0.17 * lw * u * u + 0.012 * gr; if (u > 0.94) l *= 0.9; }
                if (!soloCono && dt < 104) l *= 0.86; // sombra de la placa de arriba
            } else { // gabinete forrado de vinil
                R = 234; G = 234; Z = 231; double re = Ruido(i / 3.0, j / 3.0, 4096, 71) - Ruido((i + 1) / 3.0, (j + 1) / 3.0, 4096, 71); l = 0.985 + 0.10 * re - 0.05 * x / BW - 0.05 * y / BH + 0.014 * gr;
                double so = Math.Min(dw - 154, dt - 98); l -= 0.13 * Math.Exp(-Math.Max(0, so) / 3.5); double bo = Math.Min(Math.Min(x, BW - x), Math.Min(y, BH - y));
                if (bo < 3) l += x < 3 || y < 3 ? 0.05 : -0.16; double ex = Math.Max(0, 5 - Math.Min(x, BW - x)), ey = Math.Max(0, 5 - Math.Min(y, BH - y)); alfa = Math.Max(0, Math.Min(1, (5 - Math.Sqrt(ex * ex + ey * ey)) * k + 0.5));
            }
            px[j * w + i] = (int)(alfa * 255) << 24 | B(R * l) << 16 | B(G * l) << 8 | B(Z * l);
        }
        return DePixeles(w, h, px);
    }
    static readonly Bitmap BmBocina = PintaBocina(false), BmCono = PintaBocina(true); float golpe;
    static void BocinaFija(Graphics g) {
        Sombra(g, new RectangleF(BX, BY, BW, BH), 10, 12, 12, 7); g.InterpolationMode = InterpolationMode.HighQualityBicubic; g.DrawImage(BmBocina, new RectangleF(BX, BY, BW, BH)); float tx = BX + CX, ty = BY + TY, wy = BY + WY;
        for (int i = 0; i < 4; i++) { double a = (45 + 90 * i) * Math.PI / 180; Tornillo(g, tx + 83 * (float)Math.Cos(a), ty + 83 * (float)Math.Sin(a), i + 1, 7); Tornillo(g, tx + 44 * (float)Math.Cos(a), ty + 44 * (float)Math.Sin(a), i + 4, 5); }
        for (int i = 0; i < 6; i++) { double a = 60 * i * Math.PI / 180; Tornillo(g, tx + 138 * (float)Math.Cos(a), wy + 138 * (float)Math.Sin(a), i + 2, 7); }
        var e0 = new RectangleF(tx - 19, BY + 502, 38, 42); Sombra(g, e0, 5, 4, 20, 2); Llena(g, e0, 5, Color.FromArgb(250, 249, 245), Color.FromArgb(216, 215, 210), Color.FromArgb(168, 168, 164));
    }
    void BocinaViva(Graphics g) {
        golpe += (Math.Max(med.L, med.R) - golpe) * 0.6f; float z = 1 + 0.022f * Math.Min(1, golpe), tx = BX + CX, wy = BY + WY; if (golpe > 0.004f) g.DrawImage(BmCono, new RectangleF(tx - CX * z, wy - WY * z, BW * z, BH * z));
        bool luz = e.Encendido && !e.Interna; float y = BY + 523; Color c = luz ? Color.FromArgb(255, 250, 222) : Color.FromArgb(150, 152, 156);
        if (luz) for (int i = 6; i > 0; i--) using (var b = new SolidBrush(Color.FromArgb(20, 255, 226, 130))) g.FillEllipse(b, tx - 15 - i * 3, y - 15 - i * 3, 30 + i * 6, 30 + i * 6);
        Disco(g, tx, y, 15.5f, Color.FromArgb(196, 178, 112), Color.FromArgb(92, 80, 44)); Disco(g, tx, y, 13.5f, luz ? Color.FromArgb(150, 128, 58) : Color.FromArgb(52, 53, 56), luz ? Color.FromArgb(96, 78, 30) : Color.FromArgb(28, 29, 32));
        if (luz) Marca.Emblema(g, tx, y, 13, Color.FromArgb(90, 255, 236, 160), 3.4f); Marca.Emblema(g, tx, y, 13, c, 1.5f);
    }
    string formato = ""; DateTime proxFormato = DateTime.MinValue;
    Bitmap fondo, bocina; float fondoK, bocinaK; bool fondoDem;
    Bitmap Bocina(float k) { // la bocina con su sombra, ya dibujada, para poder deslizarla sin recalcularla
        if (bocina != null && bocinaK == k) return bocina; if (bocina != null) bocina.Dispose(); bocinaK = k;
        bocina = new Bitmap(Math.Max(1, (int)Math.Ceiling((BW + 40) * k)), Math.Max(1, (int)Math.Ceiling((BH + 40) * k)), System.Drawing.Imaging.PixelFormat.Format32bppPArgb);
        using (var g = Graphics.FromImage(bocina)) { g.ScaleTransform(k, k); g.TranslateTransform(20 - BX, 20 - BY); g.SmoothingMode = SmoothingMode.AntiAlias; BocinaFija(g); }
        return bocina;
    }
    Bitmap Fondo(float k) { // lo que no se mueve se dibuja una sola vez por tamano
        if (fondo != null && fondoK == k && fondoDem == conDemucs) return fondo; if (fondo != null) fondo.Dispose(); fondoK = k; fondoDem = conDemucs;
        fondo = new Bitmap(Math.Max(1, (int)Math.Ceiling(M * k)), Math.Max(1, (int)Math.Ceiling(H * k)), System.Drawing.Imaging.PixelFormat.Format32bppPArgb);
        using (var g = Graphics.FromImage(fondo)) {
            g.Clear(BackColor); g.ScaleTransform(k, k); g.SmoothingMode = SmoothingMode.AntiAlias; g.TextRenderingHint = System.Drawing.Text.TextRenderingHint.AntiAlias;
            var ch = new RectangleF(24, 8, M - 48, H - 16);
            using (var p = Redondo(ch, 14)) {
                Textura(g, p, TxLamina); using (var b = new LinearGradientBrush(new RectangleF(0, 0, M, H), Color.FromArgb(60, 255, 255, 255), Color.FromArgb(44, 30, 40, 60), 68f)) g.FillPath(b, p);
                using (var gp = new GraphicsPath()) { gp.AddEllipse(-120, -330, 1000, 700); using (var b = new PathGradientBrush(gp)) { b.CenterColor = Color.FromArgb(30, 255, 255, 255); b.SurroundColors = new[] { Color.FromArgb(0, 255, 255, 255) }; g.SetClip(p); g.FillPath(b, gp); } }
                for (int i = 0; i < 26; i++) { // rayitas de uso
                    float x = (float)(60 + Azar(i, 1, 3) * (M - 120)), y = (float)(20 + Azar(i, 2, 3) * (H - 40)), l = (float)(8 + Azar(i, 3, 3) * 46), a = (float)(Azar(i, 4, 3) * 6.28); using (var pe = new Pen(Color.FromArgb(10 + (int)(Azar(i, 5, 3) * 18), 40, 40, 50), 0.7f)) g.DrawLine(pe, x, y, x + l * (float)Math.Cos(a), y + l * (float)Math.Sin(a)); }
                g.ResetClip(); using (var pe = new Pen(Color.FromArgb(120, 200, 205, 214), 1.4f)) g.DrawLine(pe, 34, 9.5f, M - 34, 9.5f);
            }
            for (int i = 0; i < 2; i++) { // costados de plastico moldeado
                var r = new RectangleF(i == 0 ? 4 : M - 36, 3, 32, H - 6); Sombra(g, r, 16, 5, 24, 1);
                using (var p = Redondo(r, 18)) { Textura(g, p, TxPlastico); using (var b = new LinearGradientBrush(RectangleF.Inflate(r, 1, 0), Color.Black, Color.Black, 0f)) { b.InterpolationColors = new ColorBlend { Colors = new[] { Color.FromArgb(70, 20, 26, 40), Color.FromArgb(48, 255, 255, 255), Color.FromArgb(0, 0, 0, 0), Color.FromArgb(120, 0, 0, 0) }, Positions = new[] { 0f, 0.28f, 0.6f, 1f } }; g.FillPath(b, p); } using (var pe = new Pen(Color.FromArgb(118, 122, 130))) g.DrawPath(pe, p); }
            }
            Tornillo(g, 54, 28, 1); Tornillo(g, M - 54, 28, 5); Tornillo(g, 54, H - 26, 3); Tornillo(g, M - 54, H - 26, 7);
            Marca.Emblema(g, 92, 41, 18, Color.FromArgb(230, 255, 255, 255), 3.2f); Marca.Emblema(g, 92, 41, 18, Silk, 2);
            using (var f = new Font("Arial Black", 25, FontStyle.Regular, GraphicsUnit.Pixel)) using (var b = new SolidBrush(Silk)) using (var o = new SolidBrush(Color.FromArgb(220, 255, 255, 255))) { g.DrawString(Marca.Nombre, f, o, 117, 24.2f); g.DrawString(Marca.Nombre, f, b, 116, 23); using (var f2 = new Font("Arial", 21, FontStyle.Regular, GraphicsUnit.Pixel)) { g.DrawString(Marca.Modelo, f2, o, 269, 30); g.DrawString(Marca.Modelo, f2, b, 268, 29); } }
            Seccion(g, new RectangleF(52, 88, 200, 458), "ENTRADA"); Seccion(g, new RectangleF(266, 88, 664, 458), "ECUALIZADOR DE 10 BANDAS"); Seccion(g, new RectangleF(944, 88, 186, 536), "MASTER");
            Conector(g, 109, 138, 2); Conector(g, 195, 138, 4); Txt(g, "L", 15, FontStyle.Bold, Silk, new RectangleF(58, 128, 24, 20)); Txt(g, "R", 15, FontStyle.Bold, Silk, new RectangleF(222, 128, 24, 20));
            foreach (int i in conDemucs ? new[] { 0, 1, 13, 14 } : new[] { 0, 1 }) Txt(g, i == 0 ? "IZQ" : i == 1 ? "DER" : i == 13 ? "VOZ" : "MÚSICA", conDemucs ? 11 : 14, FontStyle.Bold, Silk, new RectangleF(Fad[i].X - 6, 266, Fad[i].Width + 12, 20));
            Txt(g, "VOLUMEN", 13, FontStyle.Bold, Silk, new RectangleF(954, 148, 96, 22)); Txt(g, "SALIDA", 13, FontStyle.Bold, Silk, new RectangleF(1050, 148, 72, 22));
            Txt(g, "Arrastra los controles. Doble clic o clic derecho: vuelve a 0. La rueda del mouse ajusta fino. La bocina se arrastra de lado a lado.", 12, FontStyle.Regular, Gris, new RectangleF(66, 638, 850, 20));
            for (int i = 0; i < NFad; i++) Ranura(g, i);
        }
        return fondo;
    }
    void Boton(Graphics g, RectangleF r, string t, string sub, bool on) {
        if (on) for (int i = 7; i > 0; i--) using (var p = Redondo(RectangleF.Inflate(r, i * 2, i * 2), 14 + i * 2)) using (var b = new SolidBrush(Color.FromArgb(16, Verde))) g.FillPath(b, p);
        using (var p = Redondo(RectangleF.Inflate(r, 3, 3), 14)) using (var b = new LinearGradientBrush(RectangleF.Inflate(r, 5, 5), Color.FromArgb(96, 100, 110), Color.FromArgb(255, 255, 255), 90f)) g.FillPath(b, p);
        using (var p = Redondo(r, 10)) {
            using (var b = new LinearGradientBrush(RectangleF.Inflate(r, 1, 1), on ? Color.FromArgb(120, 246, 150) : Color.FromArgb(126, 129, 135), on ? Color.FromArgb(34, 172, 74) : Color.FromArgb(72, 74, 79), 90f)) g.FillPath(b, p);
            if (on) using (var gp = new GraphicsPath()) { gp.AddEllipse(RectangleF.Inflate(r, 10, 14)); using (var b = new PathGradientBrush(gp)) { b.CenterColor = Color.FromArgb(120, 214, 255, 214); b.SurroundColors = new[] { Color.FromArgb(0, 120, 255, 150) }; g.FillPath(b, p); } }
            using (var b = new TextureBrush(TxGrano)) { float k = g.Transform.Elements[0]; b.ScaleTransform(1 / k, 1 / k); g.FillPath(b, p); }
            using (var pe = new Pen(Color.FromArgb(10, 10, 11), 1.2f)) g.DrawPath(pe, p);
        }
        using (var pe = new Pen(Color.FromArgb(on ? 170 : 90, 255, 255, 255), 1.3f)) g.DrawLine(pe, r.X + 6, r.Y + 1.8f, r.Right - 6, r.Y + 1.8f); using (var pe = new Pen(Color.FromArgb(80, 0, 0, 0), 2)) g.DrawLine(pe, r.X + 6, r.Bottom - 2, r.Right - 6, r.Bottom - 2);
        Color tx = on ? Color.FromArgb(8, 34, 16) : Color.FromArgb(242, 243, 242);
        if (sub == null) Txt(g, t, 15, FontStyle.Bold, tx, r); else { Txt(g, t, 17, FontStyle.Bold, tx, new RectangleF(r.X, r.Y + 8, r.Width, 24)); Txt(g, sub, 12, FontStyle.Bold, tx, new RectangleF(r.X, r.Y + 33, r.Width, 18)); }
    }
    static readonly Bitmap TxGrano = Grano();
    static Bitmap Grano() { const int n = 256; var px = new int[n * n]; for (int i = 0; i < px.Length; i++) { double z = Ruido(i % n / 2.0, i / n / 2.0, n / 2, 51) - 0.5; px[i] = (int)(Math.Abs(z) * 52) << 24 | (z > 0 ? 0xffffff : 0); } return DePixeles(n, n, px); }
    static string Db(double v) { return v <= -60 ? "APAG" : (v > 0 ? "+" : "") + v.ToString("0.#", CultureInfo.InvariantCulture); }
    void Fader(Graphics g, int i, Bitmap tapa, bool tenue) {
        var r = Fad[i]; float x = r.X + r.Width / 2, y = YDe(i, Val(i)); if (tenue) tapa = TpApagada; float an = i == 12 ? 52 : tapa.Width / 4f, al = i == 12 ? 50 : 46;
        var q = new RectangleF(x - an / 2, y - al / 2, an, al); var s = q; s.Inflate(-3, -4); Sombra(g, s, 6, 8, 20, 9); g.DrawImage(tapa, q);
        Txt(g, Db(Val(i)), 14, FontStyle.Bold, tenue ? Gris : Silk, new RectangleF(x - 32, r.Bottom + 4, 64, 20));
    }
    void Vumetro(Graphics g, float x, float y, float an, float al, float v, string t) {
        Llena(g, new RectangleF(x - 5, y - 5, an + 10, al + 10), 6, Color.FromArgb(6, 6, 7), Color.FromArgb(22, 22, 25), Color.FromArgb(118, 122, 130));
        const int n = 30; double db = v > 0 ? 20 * Math.Log10(v) : -99; float h = al / n;
        for (int k = 0; k < n; k++) {
            double u = -58 + k * 2; Color c = u >= -4 ? Rojo : u >= -14 ? Ambar : Verde; bool on = db >= u; var q = new RectangleF(x, y + al - (k + 1) * h + 1.5f, an, h - 3);
            if (on) using (var b = new SolidBrush(Color.FromArgb(60, c))) g.FillRectangle(b, RectangleF.Inflate(q, 3, 1.5f)); using (var b = new SolidBrush(on ? c : Color.FromArgb(40, c))) g.FillRectangle(b, q);
            using (var b = new SolidBrush(Color.FromArgb(on ? 130 : 22, 255, 255, 255))) g.FillRectangle(b, q.X + 2, q.Y + 1, q.Width - 4, 2);
        }
        Txt(g, t, 13, FontStyle.Bold, Silk, new RectangleF(x - 10, y + al + 8, an + 20, 18));
    }
    void Curva(Graphics g, RectangleF r) {
        Llena(g, RectangleF.Inflate(r, 5, 5), 12, Color.FromArgb(8, 8, 9), Color.FromArgb(96, 100, 108), Color.FromArgb(10, 10, 11)); Llena(g, r, 6, Color.FromArgb(6, 20, 14), Color.FromArgb(10, 34, 24), Color.Black);
        var ant = g.Save(); g.SetClip(RectangleF.Inflate(r, -1, -1), CombineMode.Intersect); float ym = r.Y + r.Height / 2, k = r.Height / 2 / 16;
        using (var p = new Pen(Color.FromArgb(44, 120, 230, 170))) { for (int d = -12; d <= 12; d += 6) g.DrawLine(p, r.X, ym - d * k, r.Right, ym - d * k); foreach (double f in Estado.Fc) { float x = r.X + (float)(Math.Log10(f / 20) / 3) * r.Width; g.DrawLine(p, x, r.Y, x, r.Bottom); } }
        var c = e.Curva(200); var pt = new PointF[200]; for (int i = 0; i < 200; i++) pt[i] = new PointF(r.X + r.Width * i / 199f, ym - (float)Math.Max(-20, Math.Min(20, c[i])) * k);
        Color tr = e.Encendido ? Azul : Gris; foreach (float w in new float[] { 9, 5, 2.2f }) using (var p = new Pen(Color.FromArgb(w > 6 ? 34 : w > 3 ? 70 : 255, tr), w)) { p.LineJoin = LineJoin.Round; g.DrawLines(p, pt); }
        using (var b = new LinearGradientBrush(new RectangleF(r.X, r.Y - 1, r.Width, r.Height * 0.5f + 2), Color.FromArgb(44, 255, 255, 255), Color.FromArgb(4, 255, 255, 255), 90f)) g.FillPolygon(b, new[] { new PointF(r.X, r.Y), new PointF(r.Right, r.Y), new PointF(r.Right, r.Y + r.Height * 0.16f), new PointF(r.X, r.Y + r.Height * 0.48f) }); g.Restore(ant);
    }
    public void Dibuja(Graphics g) {
        var m = g.Transform.Elements; var f0 = Fondo(m[0]); var ant = g.Save(); g.ResetTransform(); g.DrawImage(f0, new Rectangle((int)Math.Round(m[4] + OX * m[0]), (int)Math.Round(m[5]), f0.Width, f0.Height)); g.Restore(ant); g.TranslateTransform(OX, 0);
        g.SmoothingMode = SmoothingMode.AntiAlias; g.InterpolationMode = InterpolationMode.HighQualityBilinear; g.TextRenderingHint = System.Drawing.Text.TextRenderingHint.AntiAlias;
        string est = error != null ? "ERROR: " + error : !con.Confirmado ? (e.Interna ? "Modo seguro. Toca BOCINA INTERNA para usar la externa" : "Externa en MONO, elegida a mano") : !e.Encendido ? (e.Interna ? "Mezcla apagada; la bocina sigue protegida" : "Mezcla apagada: solo queda el mono") : (e.Interna ? "Bocina interna, protegida, en " : "Externa o audífonos en ") + (EsMono ? "MONO" : "estéreo");
        using (var f = new Font("Arial", 14, FontStyle.Bold, GraphicsUnit.Pixel)) using (var b = new SolidBrush(error != null ? Color.FromArgb(190, 24, 20) : Gris)) g.DrawString(est, f, b, new RectangleF(400, 34, 420, 22));
        if (DateTime.Now > proxFormato) { proxFormato = DateTime.Now.AddSeconds(5); formato = Apo.Formato(); }
        if (formato != "") { var q = new RectangleF(828, 28, 132, 30); Llena(g, RectangleF.Inflate(q, 2.5f, 2.5f), 9, Color.FromArgb(96, 100, 110), Color.White, Color.FromArgb(120, 124, 132)); Llena(g, q, 6, Color.FromArgb(6, 20, 14), Color.FromArgb(12, 38, 27), Color.Black); Txt(g, formato, 14, FontStyle.Bold, Azul, q); }
        Boton(g, BOn, e.Encendido ? "ENCENDIDO" : "APAGADO", null, e.Encendido);
        using (var p = new Pen(e.Encendido ? Color.FromArgb(24, 158, 66) : Gris, 3.4f)) { // esquema: dos canales que se juntan en uno
            float s1 = 109, s2 = 195, y1 = 166, y2 = 234;
            if (EsMono) { g.DrawBezier(p, s1, y1, s1, 206, 152, 188, 152, 218); g.DrawBezier(p, s2, y1, s2, 206, 152, 188, 152, 218); g.DrawLine(p, 152, 217, 152, y2); } else { g.DrawLine(p, s1, y1, s1, y2); g.DrawLine(p, s2, y1, s2, y2); }
        }
        Txt(g, EsMono ? "L + R" : "L     R", 13, FontStyle.Bold, Silk, new RectangleF(52, 237, 200, 20));
        Fader(g, 0, TpBlanca, !e.Encendido); Fader(g, 1, TpBlanca, !e.Encendido); if (conDemucs) { Fader(g, 13, TpVerde, e.Voz <= -60); Fader(g, 14, TpVerde, e.Musica <= -60); } Curva(g, new RectangleF(288, 122, 620, 128));
        for (int i = 0; i < 10; i++) { bool t = !e.Encendido || (e.Interna && Estado.Fc[i] <= 250); Txt(g, Nom[i], 14, FontStyle.Bold, t ? Gris : Silk, new RectangleF(Fad[2 + i].X, 266, 58, 20)); Fader(g, 2 + i, TpEq, t); }
        if (e.Interna) Txt(g, "Protegida: de 250 Hz para abajo no se refuerza", 12, FontStyle.Regular, Gris, new RectangleF(286, 524, 330, 18));
        Fader(g, 12, TpMaster, !e.Encendido); Vumetro(g, 1060, 190, 20, 366, med.L, "L"); Vumetro(g, 1092, 190, 20, 366, med.R, "R");
        Boton(g, BMono, "MONO", EsMono ? "ENCENDIDO" : "APAGADO", EsMono);
        Boton(g, BBass, "BASS BOOST", e.Interna ? "APAGADO (solo externa)" : e.Bass ? "ENCENDIDO" : "APAGADO", e.Bass && !e.Interna);
        string sd = demucs.Situacion; Boton(g, BDem, "DEMUCS", conDemucs ? "ENCENDIDO" : demucs.Activo ? "CARGANDO..." : "APAGADO", conDemucs);
        if (sd != "") using (var f = new Font("Arial", 12, FontStyle.Bold, GraphicsUnit.Pixel)) using (var b = new SolidBrush(sd.StartsWith("error") ? Rojo : Azul)) g.DrawString("Demucs " + sd, f, b, new RectangleF(296, 227, 410, 17));
        Boton(g, BIa, "IA OPTIMIZER", e.Ia ? "ENCENDIDO" : "APAGADO", e.Ia);
        if (e.Ia && e.Encendido) { bool nada = e.IaGrave == 0 && Array.TrueForAll(e.IaEq, v => v == 0); Txt(g, nada ? "IA escuchando..." : e.Interna ? "IA ajustando el balance" : "IA: graves " + Db(e.IaGrave) + " dB", 12, FontStyle.Bold, Azul, new RectangleF(724, 226, 180, 18)); }
        Boton(g, BProt, e.Interna ? "BOCINA INTERNA" : "EXTERNA", e.Interna ? "Protegida: corte en 300 Hz" : "Rango completo", true);
        Boton(g, BPlano, "PLANO", "Bandas en 0", false);
        var b0 = Bocina(m[0]); ant = g.Save(); g.ResetTransform(); g.DrawImage(b0, new Rectangle((int)Math.Round(m[4] + (OX + BX - 20) * m[0]), (int)Math.Round(m[5] + (BY - 20) * m[0]), b0.Width, b0.Height)); g.Restore(ant);
        BocinaViva(g);
    }
    protected override void OnPaint(PaintEventArgs a) { float k, x, y; Escala(out k, out x, out y); if (k <= 0) return; a.Graphics.TranslateTransform(x, y); a.Graphics.ScaleTransform(k, k); Dibuja(a.Graphics); }

    [DllImport("user32.dll")] static extern bool SetProcessDPIAware();
    [STAThread] static int Main(string[] a) {
        SetProcessDPIAware();
        if (a.Length == 1 && a[0] == "/aplicar") { try { Apo.Aplicar(Estado.Leer(true), true); return 0; } catch (Exception x) { Console.Error.WriteLine(x.Message); return 1; } }
        Application.EnableVisualStyles();
        if (a.Length == 3 && a[0] == "/captura") { using (var c = new Consola(true)) using (var b = new Bitmap(W, H)) { c.Vista(a[2] == "interna"); if (a[2] == "demucs") c.VistaDemucs(); using (var g = Graphics.FromImage(b)) { g.Clear(c.BackColor); c.Dibuja(g); } b.Save(a[1]); } return 0; }
        if (a.Length == 2 && a[0] == "/texto") { var t = Estado.Leer(false); t.Bass = true; File.WriteAllText(a[1], t.Texto(string.Join("; ", Apo.Salidas()), false)); return 0; }
        bool nuevo; PideDemucs = new EventWaitHandle(false, EventResetMode.AutoReset, "MezcladoraMono.Demucs");
        if (a.Length == 1 && a[0] == "/restaura") { // lo llama el motor si el panel se cerro de golpe; con el panel abierto, el se encarga
            using (var mx = new Mutex(true, "MezcladoraMono.Unica", out nuevo)) { if (nuevo) try { new Volumenes().Restaura(); } catch (Exception) { } } return 0; }
        if (a.Length == 1 && a[0] == "/demucs") { PideDemucs.Set(); return 0; }
        Mostrar = new EventWaitHandle(false, EventResetMode.AutoReset, "MezcladoraMono.Mostrar");
        using (var mx = new Mutex(true, "MezcladoraMono.Unica", out nuevo)) {
            if (!nuevo) { Mostrar.Set(); return 0; }
            var c = new Consola(a.Length == 1 && a[0] == "/inicio"); if (a.Length == 1 && a[0] == "/externa") c.ElegirExterna(); c.Iniciar();
            try { Application.Run(c); } finally { c.Proteger(); }
        }
        return 0;
    }
}
