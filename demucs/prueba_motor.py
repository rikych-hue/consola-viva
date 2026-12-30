# Pasa una cancion por motor.py a velocidad real y revisa alineacion, calidad y tiempos.
import subprocess, sys, time, threading, numpy as np, soundfile as sf, torch, julius
x, sr = sf.read(sys.argv[1], dtype='float32', always_2d=True); x = x[60 * sr:78 * sr]
x = julius.resample_frac(torch.from_numpy(x.T.copy()), sr, 48000).T.numpy().astype(np.float32).copy(); N = len(x)
t = time.time(); p = subprocess.Popen([sys.executable, 'motor.py'], stdin=subprocess.PIPE, stdout=subprocess.PIPE, stderr=subprocess.DEVNULL); assert p.stdout.readline() == b'LISTO\n'; print('arranque %.1f s' % (time.time() - t))
H = 24000; sal = []; lleg = []; t0 = time.perf_counter()
def lector():
    while True:
        b = p.stdout.read(H * 16)
        if len(b) < H * 16: break
        sal.append(np.frombuffer(b, np.float32).reshape(-1, 4)); lleg.append(time.perf_counter() - t0)
h = threading.Thread(target=lector); h.start()
for i in range(0, N, 2400): time.sleep(max(0, t0 + (i + 2400) / 48000 - time.perf_counter())); p.stdin.write(x[i:i + 2400].tobytes()); p.stdin.flush()
p.stdin.close(); h.join(); y = np.concatenate(sal); n = len(y); s = y[:, :2] + y[:, 2:]
print('suma voz+musica igual a la mezcla: error maximo %.7f' % np.abs(s - x[:n]).max())
print('retraso necesario: peor %.2f s' % max(a - i * .5 for i, a in enumerate(lleg)), 'bloques', len(sal))
from demucs.pretrained import get_model; from demucs.apply import apply_model
m = get_model('htdemucs'); z = julius.resample_frac(torch.from_numpy(x.T.copy()), 48000, 44100); sd = z.std(); v = apply_model(m, (z / sd)[None], device='cuda')[0, m.sources.index('vocals')] * sd
v = julius.resample_frac(v.cpu(), 44100, 48000).T.numpy()[:n]; k = min(len(v), n); a = 96000; e = v[a:k] - y[a:k, :2]
print('voz contra la oficial: %.1f dB' % (10 * np.log10((v[a:k] ** 2).sum() / (e ** 2).sum())), 'mezcla mas fuerte que 1:', bool(np.abs(y).max() > 1.5))
