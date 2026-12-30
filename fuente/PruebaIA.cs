// Prueba sin sonido: canciones simuladas con balance conocido, pasadas por el optimizador como si sonaran.
using System;
static class PruebaIA {
    static double[] Senal(double[] db, int seg, int s) { // una senoide aleatoria por muchas frecuencias de cada octava
        var az = new Random(s); int n = 48000 * seg; var x = new double[n];
        for (int b = 0; b < 10; b++) for (int k = 0; k < 14; k++) { double f = Estado.Fc[b] * Math.Pow(2, (k + 0.5) / 14 - 0.5), a = 0.06 * Math.Pow(10, db[b] / 20) / Math.Sqrt(7), w = 2 * Math.PI * f / 48000, c = Math.Cos(w), sn = Math.Sin(w), p = az.NextDouble() * 6.28, u = a * Math.Cos(p), v = a * Math.Sin(p); for (int i = 0; i < n; i++) { x[i] += v; double t = u * c - v * sn; v = u * sn + v * c; u = t; } }
        return x;
    }
    static void Main() {
        var N = new[] { "equilibrada", "apagada (sin brillo)", "chillona", "sin graves", "muchos graves", "voz sola" };
        var D = new[] { new double[] { -6,0,0,-2,-3.5,-6,-8.5,-11,-15,-22 }, new double[] { -6,0,0,0,-3,-8,-13,-18,-24,-32 }, new double[] { -8,-2,-2,-4,-5,-5,-4,-5,-8,-14 }, new double[] { -16,-9,-7,-2,-3.5,-6,-8.5,-11,-15,-22 }, new double[] { 2,8,7,0,-3.5,-6,-8.5,-11,-15,-22 }, new double[] { -60,-50,-12,-2,-3,-8,-13,-17,-22,-35 } };
        var lineas = new string[12];
        System.Threading.Tasks.Parallel.For(0, 12, t => {
            var e = new Estado(t % 2 == 1) { Ia = true }; var o = new Optimizador(); var x = Senal(D[t / 2], 4, 7); int pasos = 0; double max = 0;
            for (int v = 0; v < 14; v++) { // lazo cerrado: la senal medida ya trae los filtros puestos
                o.Filtros(e); var y = new double[10]; for (int b = 0; b < 10; b++) y[b] = D[t / 2][b] + e.RespEn(Estado.Fc[b]) - e.Reserva(); x = Senal(y, 3, v); foreach (double m in x) o.Muestra(m);
                var antes = (double[])e.IaEq.Clone(); if (o.Decide(e)) { pasos = v + 1; for (int b = 0; b < 10; b++) max = Math.Max(max, Math.Abs(e.IaEq[b] - antes[b])); }
            }
            lineas[t] = string.Format("{0,-21}{1,-8} graves {2,4}  eq {3}  | estable en paso {4}, salto max {5:0.0}, pico curva {6:0.0} dB", N[t / 2], e.Interna ? "interna" : "externa", e.IaGrave, string.Join(" ", Array.ConvertAll(e.IaEq, z => z.ToString("0.0"))), pasos, max, Max(e) - e.Reserva());
        });
        foreach (var l in lineas) Console.WriteLine(l);
    }
    static double Max(Estado e) { double m = -99; foreach (double d in e.Curva(400)) m = Math.Max(m, d); return m; }
}
