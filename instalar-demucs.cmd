@echo off
rem Opcional: instala Demucs (unos 4 GB). Requiere Python 3.12 y tarjeta NVIDIA.
cd /d "%~dp0demucs"
py -3.12 -m venv entorno || goto mal
entorno\Scripts\python.exe -m pip install torch torchaudio --index-url https://download.pytorch.org/whl/cu126 || goto mal
entorno\Scripts\python.exe -m pip install numpy soundfile julius demucs || goto mal
entorno\Scripts\python.exe -c "from demucs.pretrained import get_model; get_model('htdemucs')" || goto mal
echo Listo. Ya puedes usar el boton DEMUCS.
pause
exit /b 0
:mal
echo Algo fallo. Si dice c10.dll, instala Microsoft Visual C++ Redistributable x64 reciente.
pause
exit /b 1
