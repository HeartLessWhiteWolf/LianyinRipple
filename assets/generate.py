# Build-time assets only. Short nonmusical UI effects synthesized from envelopes and noise.
import numpy as np, wave, struct, math
from PIL import Image,ImageDraw
from pathlib import Path
base=Path(__file__).parent
image=Image.new('RGBA',(512,512))
draw=ImageDraw.Draw(image)
draw.rounded_rectangle((0,0,511,511),125,fill='#5659F5')
for x,h in zip([105,180,255,330,405],[80,192,302,160,64]):
    draw.rounded_rectangle((x-23,256-h/2,x+23,256+h/2),23,fill='#FFFFFF' if x<330 else '#ABE6FF')
image.save(base/'Ripple.ico',sizes=[(n,n) for n in [16,24,32,48,64,128,256]])
rng=np.random.default_rng(42)
for i,(name,length) in enumerate(zip(['气泡弹出','星际穿梭','相机快门','掌声响起','木鱼轻敲','雨落窗边','电台杂讯','倒带滑音'],[.38,1.6,.53,3.6,.78,5.2,1.35,.95])):
    t=np.arange(round(length*48000))/48000
    noise=rng.normal(0,1,len(t))
    def smooth(n):return np.convolve(noise,np.ones(n)/np.sqrt(n),mode='same')
    def pulse(center,width):return np.exp(-((t-center)/width)**2)
    def osc(f):return np.sin(2*np.pi*np.cumsum(f+0*t)/48000)
    if i==0:y=osc(400+980*(1-np.exp(-18*t)))*np.exp(-21*t)
    if i==1:y=(smooth(42)*.55+osc(110+380*t**2))*pulse(.64,.31)
    if i==2:y=(smooth(7)+.4*noise)*(pulse(.035,.015)+.45*pulse(.13,.033)+.78*pulse(.22,.012))
    if i==3:
        y=noise*.025
        for _ in range(360):
            s=rng.integers(0,len(t)-2100)
            v=np.arange(2100)
            y[s:s+2100]+=rng.uniform(.12,1)*np.exp(-v/510)*(.38*noise[s:s+2100]+np.sin(v*rng.uniform(.1,.34)))
        y*=np.minimum(1,t*4)*np.minimum(1,(length-t)*1.3)
    if i==4:y=(osc(638)+.4*osc(1190)+.19*osc(2025)+noise*np.exp(-200*t))*np.exp(-13*t)
    if i==5:
        y=.42*smooth(15)+.35*smooth(130)+.18*noise
        for _ in range(110):
            s=rng.integers(0,len(t)-3200);v=np.arange(3200)
            y[s:s+3200]+=np.exp(-v/720)*np.sin(v*rng.uniform(.13,.57))
    if i==6:y=(noise-smooth(9))*(.2+.75*pulse(.11,.06)+.55*pulse(.88,.07)+.3*np.sin(80*t)**2)
    if i==7:y=(osc(1850*np.exp(-3*t))+.23*smooth(16))*np.sin(2*np.pi*16*t)*np.exp(-1.8*t)
    y*=np.minimum(1,t*240)*np.minimum(1,(length-t)*20)
    with wave.open(str(base/f'{i+1:02d} {name}.wav'),'wb') as w:
        w.setparams((1,2,48000,0,'NONE',''));w.writeframes((y/np.max(abs(y))*13200).astype('<i2').tobytes())
