// Mide crestas y valles: cuanto se sale la curva del rango entre dos controles vecinos.
using System;
static class PruebaEq {
    static double Campana(double fc, double g, double q, double f) { double w0 = 2*Math.PI*fc/48000, al = Math.Sin(w0)/(2*q), A = Math.Pow(10,g/40), w = 2*Math.PI*f/48000; Func<double,double,double,double> m = (a,b,c) => { double x=a+b*Math.Cos(w)+c*Math.Cos(2*w), y=b*Math.Sin(w)+c*Math.Sin(2*w); return x*x+y*y; }; double k=-2*Math.Cos(w0); return 10*Math.Log10(m(1+al*A,k,1-al*A)/m(1+al/A,k,1-al/A)); }
    static void Main() {
        var N = new[] { "todas -12", "todas +12", "5 centrales -12", "graves -6 (31-125)", "sonrisa", "zigzag +-6", "una sola -12" };
        var D = new[] { new double[] {-12,-12,-12,-12,-12,-12,-12,-12,-12,-12}, new double[] {12,12,12,12,12,12,12,12,12,12}, new double[] {0,0,0,-12,-12,-12,-12,-12,0,0}, new double[] {-6,-6,-6,0,0,0,0,0,0,0}, new double[] {8,6,3,0,-3,-3,0,3,6,8}, new double[] {6,-6,6,-6,6,-6,6,-6,6,-6}, new double[] {0,0,0,0,0,-12,0,0,0,0} };
        foreach (double q in new[] { -1, 0.7, 0.8, 0.9, 1.0, 1.15, 1.41 }) {
            Console.Write(q < 0 ? "ANTES   " : "Q " + q.ToString("0.00") + "  "); if (q > 0) Estado.QBanda = q;
            for (int t = 0; t < N.Length; t++) {
                var e = new Estado(false) { Eq = D[t] }; double sale = 0, error = 0; Func<double,double> R = f => { if (q > 0) return e.RespEn(f); double s = 0; for (int i = 0; i < 10; i++) if (D[t][i] != 0) s += Campana(Estado.Fc[i], D[t][i], 1.41, f); return s; };
                for (int i = 0; i < 9; i++) { double a = Math.Min(D[t][i], D[t][i+1]), b = Math.Max(D[t][i], D[t][i+1]); for (int k = 0; k <= 24; k++) { double v = R(Estado.Fc[i]*Math.Pow(Estado.Fc[i+1]/Estado.Fc[i], k/24.0)); sale = Math.Max(sale, Math.Max(v-b, a-v)); } }
                for (int i = 0; i < 10; i++) error = Math.Max(error, Math.Abs(R(Estado.Fc[i])-D[t][i])); Console.Write("| {0}: sale {1:0.0} error {2:0.0} ", N[t], sale, error);
            }
            Console.WriteLine();
        }
    }
}
