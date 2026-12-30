<div align="center">

# 🎚️ CONSOLA VIVA

## Quítale la voz a cualquier canción mientras suena

![Panel con los controles de voz y música](captura.png)

**Una consola de estudio para todo el sonido de tu PC: YouTube, Spotify, juegos, lo que sea.**

</div>

> Proyecto personal e independiente. Funciona con cualquier bocina o audífonos.

## ¿Por qué es divertido?

Pones una canción, bajas el control **VOZ** y tienes karaoke. Bajas **MÚSICA** y escuchas al cantante solo. **En vivo**, sin descargar ni convertir la canción.

## ¿Y para qué sirve?

- 🎤 Practicar canto o un instrumento con la canción original.
- 🔊 Sacarle más a tus bocinas con ecualizador, graves y ajuste automático.
- 🎧 Escuchar completa una mezcla en mono cuando un cable o una salida se come la voz.
- 🛡️ Cuidar la bocina de una laptop quitándole los graves que la dañan.

## Qué hace

- **ESTÉREO o MONO** con un botón. Empieza en estéreo; usa mono si tienes una sola bocina o si un cable cancela la voz.
- **Ecualizador de 10 bandas** calculadas en conjunto: la curva pasa por donde marca cada control, sin crestas entre bandas.
- **BASS BOOST** y reserva de nivel automática para no saturar.
- **IA OPTIMIZER**: algoritmo que mide el balance de lo que suena y lo corrige poco a poco. No es una red neuronal ni graba audio.
- **DEMUCS**: faders de **VOZ** y **MÚSICA** en vivo, con cerca de 1 segundo de retraso y sin cable virtual.
- **Bocina interna protegida**: corte debajo de 300 Hz cuando no se usa la salida externa.

## Requisitos

- Windows 11 y [Equalizer APO](https://sourceforge.net/projects/equalizerapo/) activado en tu salida de audio.
- Solo para DEMUCS: Python 3.12 y tarjeta NVIDIA. Probado con una Quadro P5200.

## Instalar

1. Instala Equalizer APO, elige tu salida y reinicia.
2. Descarga este proyecto y ejecuta `compilar.cmd`. Usa el compilador que ya trae Windows y crea `Consola Viva.exe`.
3. Opcional: ejecuta `instalar-demucs.cmd` (unos 4 GB).

**Antes de abrirlo:** el panel reemplaza el `config.txt` de Equalizer APO. Guarda una copia del anterior en la misma carpeta, como `config-respaldo-...txt`.

## Usarlo

- Empieza en **BOCINA INTERNA** (protegida). Toca ese botón para usar la salida externa y vuelve a tocarlo **antes** de desconectar el cable.
- Doble clic en un fader: vuelve a 0. La **X** lo esconde junto al reloj; para cerrarlo, clic derecho ahí y **Salir**.
- Con DEMUCS encendido, los programas aparecen casi en 0 en el Mezclador de volumen. Es normal y se restauran al apagarlo.
- Los programas en ASIO o modo exclusivo no pasan por el panel.

## Cómo funciona

```
Programas -> [Demucs] -> Equalizer APO -> tarjeta de sonido
```

Con DEMUCS, los programas se bajan a -60 dB, se capturan en 32 bits flotante con Process Loopback, se les devuelve el nivel y [Demucs](https://github.com/adefossez/demucs) separa la voz en la tarjeta gráfica.

## Código

`fuente/Mezcladora.cs` (panel, ecualizador e IA), `fuente/Demucs.cs` (audio en vivo), `demucs/motor.py` (separación), `fuente/Prueba*.cs` (pruebas).

## Créditos

El sonido lo procesa **Equalizer APO** y la voz la separa **Demucs**. Son trabajo de otras personas. **Autores, licencias y un aviso sobre el modelo de Demucs en [CREDITOS.md](CREDITOS.md).**

## Licencia

Lo propio de este proyecto se comparte con licencia [MIT](LICENSE), de Rpower: puedes usarlo, cambiarlo y compartirlo conservando el aviso de autoría. Las piezas de otras personas conservan su propia licencia: ver [CREDITOS.md](CREDITOS.md).
