# Motor en vivo: recibe audio (48 kHz, estereo, float32) por stdin y devuelve voz y musica (4 canales) por stdout.
# La muestra j que sale corresponde a la muestra j que entro. Lo arranca el panel; no se usa solo.
import os, sys, subprocess, warnings
warnings.filterwarnings('ignore'); os.environ.setdefault('HF_HUB_OFFLINE', '1')
sal = os.fdopen(os.dup(1), 'wb', 0); os.dup2(2, 1)          # nada mas que audio debe salir por stdout
import numpy as np, torch, julius
from demucs.pretrained import get_model

SR, HOP, FUT, FADE = 48000, 24000, 12000, 1920             # cada 0.5 s, oyendo 0.25 s hacia adelante
m = get_model('htdemucs').models[0].cuda().eval(); V = m.sources.index('vocals'); SEG44 = int(float(m.segment) * 44100)
SEG = SEG44 * 160 // 147; SEG -= SEG % 160
torch.backends.cudnn.benchmark = True
ida, vuelta = julius.ResampleFrac(160, 147).cuda(), julius.ResampleFrac(147, 160).cuda()

@torch.inference_mode()
def voz(v):
    s = v.std() + 1e-4; x = ida(v / s); n = x.shape[-1]
    x = torch.nn.functional.pad(x, (max(0, SEG44 - n), 0))[..., -SEG44:]
    y = vuelta(m(x[None])[0, V][:, -n:] * s)
    return torch.nn.functional.pad(y, (0, max(0, v.shape[-1] - y.shape[-1])))[:, :v.shape[-1]]

def lee(n):
    b = bytearray()
    while len(b) < n:
        t = sys.stdin.buffer.read(n - len(b))
        if not t: return None
        b += t
    return b

def main():
    for _ in range(3): voz(torch.randn(2, SEG, device='cuda') * .1)
    sal.write(b'LISTO\n')
    hist = torch.zeros(2, SEG, device='cuda'); r = torch.linspace(0, 1, FADE, device='cuda'); cola = torch.zeros(2, FADE, device='cuda')
    falta = HOP + FADE + FUT
    while True:
        b = lee(falta * 8)
        if b is None: break
        x = torch.from_numpy(np.frombuffer(b, dtype=np.float32).reshape(-1, 2).T.copy()).cuda(); falta = HOP
        x = torch.nan_to_num(x).clamp(-2, 2); hist = torch.cat((hist, x), 1)[:, -SEG:]
        a = SEG - (HOP + FADE + FUT); mezcla = hist[:, a:a + HOP]
        if float(hist[:, a - FADE:].abs().max()) < 2e-5: y = torch.zeros(2, HOP + FADE, device='cuda')   # silencio: descansa la grafica
        else: y = voz(hist)[:, a:a + HOP + FADE]
        o = y[:, :HOP].clone(); o[:, :FADE] = o[:, :FADE] * r + cola * (1 - r); cola = y[:, HOP:]
        sal.write(torch.cat((o, mezcla - o)).T.contiguous().cpu().numpy().tobytes())

try: main()
finally:
    # Si el panel se cerro de golpe, esto devuelve el volumen a los programas.
    if len(sys.argv) > 1 and os.path.exists(sys.argv[1]): subprocess.Popen([sys.argv[1], '/restaura'], close_fds=True)
