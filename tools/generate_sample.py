"""Generate the included original ambient loop. Optional: Python + numpy + ffmpeg."""
from pathlib import Path
import math
import subprocess
import numpy as np

w,h,fps,duration=960,540,24,12
out=Path(__file__).resolve().parents[1]/"src/OledAmbient.Web/media/ambient.mp4"
out.parent.mkdir(parents=True,exist_ok=True)
x,y=np.meshgrid(np.linspace(-1,1,w,dtype=np.float32),np.linspace(-1,1,h,dtype=np.float32))
rng=np.random.default_rng(246)
stars=rng.random((90,4))
p=subprocess.Popen(["ffmpeg","-hide_banner","-loglevel","error","-y","-f","rawvideo","-pixel_format","rgb24","-video_size",f"{w}x{h}","-framerate",str(fps),"-i","-","-an","-c:v","libx264","-preset","medium","-crf","22","-pix_fmt","yuv420p","-movflags","+faststart",str(out)],stdin=subprocess.PIPE)
for n in range(fps*duration):
    t=2*math.pi*n/(fps*duration)
    a=.24*np.sin(t); b=.14*np.cos(t)
    # Slowly breathing dark aurora with a curved, diffuse filament.
    curve=.28*np.sin(x*3.2+t*.0)+.08*np.sin(t)
    ribbon=np.exp(-((y-curve-b)**2)/(.014+.008*(1+np.cos(t))))*np.exp(-((x-a)**2)*2.7)
    glow=np.exp(-((x-a)**2*2.5+(y-b)**2*5))
    veil=(.55+.45*np.cos(x*5+y*2+t))*np.exp(-(x*x+y*y)*2)
    lum=(ribbon*.8+glow*.25+veil*.15)
    frame=np.stack((lum*7,lum*39,lum*47),axis=-1)
    for sx,sy,phase,intensity in stars:
        px=int((sx+.009*np.sin(t+phase*6.28))*w)%w
        py=int((sy+.009*np.cos(t+phase*6.28))*h)%h
        val=(.25+.75*intensity)*(.6+.4*np.sin(t+phase*6.28))
        frame[py,px]+=np.array([20,42,44])*val
    p.stdin.write(np.clip(frame,0,255).astype(np.uint8).tobytes())
p.stdin.close()
if p.wait(): raise SystemExit("ffmpeg failed")
print(out)
