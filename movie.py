# SPDX-License-Identifier: MIT
import subprocess as sp,imageio_ffmpeg as ff
with sp.Popen(['.\\Movie.exe'],stdout=sp.PIPE) as source:
    sp.run([ff.get_ffmpeg_exe(),'-loglevel','error','-y','-f','rawvideo','-pix_fmt','bgra','-s','1920x1080','-r','60','-i','-','-vf','vflip','-c:v','libx264','-preset','fast','-crf','15','-pix_fmt','yuv420p','-movflags','+faststart','Astra-1.2.1-preview.mp4'],stdin=source.stdout,check=True)
    if source.wait(): raise RuntimeError('GPU render failed')
