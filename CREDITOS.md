# Créditos y licencias

**Lo propio de este proyecto:** la idea, la dirección, el diseño de la consola y el programa que une las piezas. El código se escribió con ayuda de Claude Code (Anthropic).

**Todo lo de abajo es de otras personas.** Este proyecto lo usa, no se lo adjudica. Ninguna de estas piezas viene incluida: se instalan aparte y conservan su autoría y su licencia.

| Pieza | Para qué se usa | Autores | Licencia |
|---|---|---|---|
| [Equalizer APO](https://sourceforge.net/projects/equalizerapo/) | Procesa el sonido de Windows. Sin él, el panel no funciona | Jonas Dahlinger (jthedering) | GPL 2.0 |
| [Demucs](https://github.com/adefossez/demucs) | Separa la voz y la música | Simon Rouard, Francisco Massa, Alexandre Défossez; Meta Platforms | Código: MIT. Modelo: ver abajo |
| [PyTorch y torchaudio](https://pytorch.org) | Ejecuta Demucs en la tarjeta gráfica | Equipo de PyTorch y colaboradores | BSD y otras |
| [Julius](https://github.com/adefossez/julius) | Cambia la frecuencia del audio | Alexandre Défossez | MIT |
| [NumPy](https://numpy.org) | Cálculo | Travis E. Oliphant y colaboradores | BSD de 3 cláusulas y otras |
| [python-soundfile](https://github.com/bastibe/python-soundfile) | Lee y guarda audio en las pruebas | Bastian Bechtold | BSD de 3 cláusulas |
| [Python](https://www.python.org) | Lenguaje del motor | Python Software Foundation | PSF |
| CUDA | Uso de la tarjeta gráfica | NVIDIA | Propietaria |

Estas piezas instalan a su vez otras, con sus propias licencias.

## Aviso sobre el modelo de Demucs

El código es MIT, pero sus autores indican que **la licencia del modelo entrenado no está clara**, porque se entrenó con MUSDB, que contiene datos permitidos solo para investigación. Antes de darle un uso comercial, consulta su [repositorio](https://github.com/adefossez/demucs#license).

> S. Rouard, F. Massa, A. Défossez, *Hybrid Transformers for Music Source Separation*, ICASSP 2023.

## Marcas y música

YouTube, Spotify, Windows y las demás marcas mencionadas son de sus dueños. Este proyecto no está afiliado a ninguno.

Separar una canción no te da derechos sobre ella: la música sigue siendo de sus autores.
