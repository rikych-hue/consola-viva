// Imprime la mezcla en estereo y en mono para comprobarla con el motor de Equalizer APO. PruebaEstereo.exe archivo
static class PruebaEstereo { static void Main(string[] a) {
    System.IO.File.WriteAllText(a[0], "\r\n" + new Estado(false).Texto("PruebaPanel0", true) + "\r\n" + new Estado(false) { Mono = true }.Texto("PruebaPanel1", false) + "\r\n" + new Estado(true).Texto("PruebaPanel2", true) + "\r\n" + new Estado(true).Texto("PruebaPanel3", false)); } }
