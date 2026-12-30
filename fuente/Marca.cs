// Emblema y nombre que se dibujan en el panel.
using System; using System.Drawing; using System.Drawing.Drawing2D;
static class Marca {
    public const string Nombre = "CONSOLA", Modelo = "VIVA";
    public static void Emblema(Graphics g, float x, float y, float r, Color c, float grueso) { // barras de ecualizador en un circulo
        using (var p = new Pen(c, grueso)) { p.StartCap = p.EndCap = LineCap.Round; g.DrawEllipse(p, x - r, y - r, 2 * r, 2 * r); float[] h = { 0.25f, 0.55f, 0.38f, 0.18f }; for (int i = 0; i < 4; i++) { float q = x + (i - 1.5f) * r * 0.34f; g.DrawLine(p, q, y - h[i] * r, q, y + h[i] * r); } }
    }
}
