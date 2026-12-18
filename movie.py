import subprocess as sp,imageio_ffmpeg as ff
with sp.Popen(['.\\Movie.exe'],stdout=sp.PIPE) as source:
    sp.run([ff.get_ffmpeg_exe(),'-loglevel','error','-y','-f','rawvideo','-pix_fmt','bgra','-s','1280x720','-r','60','-i','-','-vf','vflip','-c:v','libx264','-preset','fast','-crf','14','-pix_fmt','yuv420p','-movflags','+faststart','Aurora-demo.mp4'],stdin=source.stdout,check=True)
    if source.wait(): raise RuntimeError('GPU render failed')
