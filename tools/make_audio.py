"""Synthesises an original chiptune music loop and small SFX (license-free, made for this project)."""
import numpy as np, wave, subprocess, os
SR=44100; OUT=os.path.join(os.path.dirname(os.path.abspath(__file__)),'..','assets','audio','')  # needs numpy + ffmpeg
def note(n): return 440.0*2**((n-69)/12)
def tone(freq,dur,kind='sq',vol=0.2,duty=0.5,attack=0.005,release=0.08):
    t=np.arange(int(SR*dur))/SR
    if freq<=0: return np.zeros_like(t)
    ph=(t*freq)%1.0
    if kind=='sq': w=np.where(ph<duty,1.0,-1.0)
    elif kind=='tri': w=4*np.abs(ph-0.5)-1
    elif kind=='sin': w=np.sin(2*np.pi*ph)
    env=np.ones_like(t); a=int(SR*attack); r=int(SR*min(release,dur*0.9))
    if a: env[:a]=np.linspace(0,1,a)
    if r: env[-r:]*=np.linspace(1,0,r)
    env*=np.exp(-t*1.2)
    return w*env*vol
def seq(notes,beat,kind,vol,duty=0.5):
    out=[]
    for n,b in notes: out.append(tone(note(n) if n else 0,b*beat,kind,vol,duty))
    return np.concatenate(out)
def write(name,data):
    data=np.clip(data,-1,1); pcm=(data*32767).astype(np.int16)
    wav=OUT+name+'.wav'
    with wave.open(wav,'wb') as w: w.setnchannels(1); w.setsampwidth(2); w.setframerate(SR); w.writeframes(pcm.tobytes())
    subprocess.run(['ffmpeg','-y','-loglevel','error','-i',wav,'-c:a','libvorbis','-q:a','5',OUT+name+'.ogg'],check=True); os.remove(wav)
# --- Music: gentle 4-chord loop in C major (C - Am - F - G), 96 bpm, 8 bars x 2
beat=60/96
chords=[(48,[60,64,67]),(45,[57,60,64]),(41,[57,60,65]),(43,[59,62,67])]
mel_a=[(72,1),(76,1),(79,1.5),(77,.5),(76,1),(74,1),(72,2),
       (69,1),(72,1),(76,1.5),(74,.5),(72,1),(71,1),(72,2),
       (69,1),(72,1),(77,1),(76,1),(74,2),(72,1),(74,1),
       (71,1),(74,1),(79,1.5),(77,.5),(76,1),(74,1),(71,2)]
mel_b=[(76,1.5),(77,.5),(79,1),(81,1),(79,2),(76,2),
       (72,1),(76,1),(81,1.5),(79,.5),(76,2),(72,2),
       (77,1),(76,1),(74,1),(72,1),(69,2),(72,2),
       (74,1),(76,1),(74,1),(71,1),(72,4)]
lead=np.concatenate([seq(mel_a,beat,'sq',0.10,0.25),seq(mel_b,beat,'sq',0.10,0.25)])
bars=[]
for rep in range(4):
    for root,ch in chords:
        bass=seq([(root,1),(root+7,1),(root+12,1),(root+7,1)],beat,'tri',0.22)
        arp=seq([(ch[i%3]+ (12 if i%6>2 else 0),0.5) for i in range(8)],beat,'sq',0.035,0.5)
        bars.append(bass[:len(arp)]+arp[:len(bass)])
acc=np.concatenate(bars)
n=min(len(acc),len(lead)); mix=acc[:n]+lead[:n]
# soft hi-hat
hat=np.zeros(n); step=int(SR*beat/2)
rng=np.random.default_rng(1)
for i in range(0,n-800,step): hat[i:i+800]+=rng.uniform(-1,1,800)*np.linspace(0.03,0,800)
write('music_farm',mix+hat)
# --- SFX
def sweep(f0,f1,dur,kind='sq',vol=0.25):
    t=np.arange(int(SR*dur))/SR; f=np.linspace(f0,f1,len(t)); ph=np.cumsum(f)/SR%1
    w=np.where(ph<0.5,1.,-1.) if kind=='sq' else np.sin(2*np.pi*ph)
    return w*np.linspace(1,0,len(t))*vol
write('sfx_coin',np.concatenate([tone(note(88),0.07,'sq',0.18,0.5,0.002,0.02),tone(note(95),0.22,'sq',0.18,0.5,0.002,0.18)]))
write('sfx_pickup',sweep(500,1200,0.09,'sq',0.15))
noise=np.random.default_rng(2).uniform(-1,1,int(SR*0.35))
lp=np.convolve(noise,np.ones(30)/30,'same')*np.linspace(1,0,len(noise))*0.6
write('sfx_water',lp+sweep(900,300,0.35,'sin',0.08))
write('sfx_ui',tone(note(84),0.05,'sq',0.12,0.5,0.001,0.03))
write('sfx_sleep',np.concatenate([tone(note(n),0.25,'tri',0.2) for n in (72,67,64,60)]))
write('sfx_error',np.concatenate([tone(note(50),0.08,'sq',0.12),tone(note(46),0.14,'sq',0.12)]))
print(sorted(os.listdir(OUT)))
