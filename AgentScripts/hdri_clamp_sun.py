# TV-P: removes the sun disc + halo from an equirect HDRI (keeps the sky): smooth soft-min of the luminance against a flat cap,
# RGB ratio kept, the most compressed texels pulled to pale sky white. Poly Haven HDRIs are CC0, so the derivative is CC0 too.
# Usage: magick in.hdr -endian LSB PFM:in.pfm && python3 AgentScripts/hdri_clamp_sun.py in.pfm out.pfm out.hdr  (prints the disc stats)
import numpy as np, sys
def rpfm(p):
    f=open(p,'rb'); h=f.readline().strip()
    l=f.readline()
    while l.startswith(b'#'): l=f.readline()
    w,hh=map(int,l.split()); s=float(f.readline())
    d=np.fromfile(f,'<f4' if s<0 else '>f4').reshape(hh,w,3); return np.flipud(d).copy(), s
def wpfm(p,d):
    f=open(p,'wb'); f.write(b'PF\n%d %d\n-1.0\n'%(d.shape[1],d.shape[0])); np.flipud(d).astype('<f4').tofile(f)
d,s=rpfm(sys.argv[1]); H,W,_=d.shape
L=d@np.array([.2126,.7152,.0722])
y,x=np.unravel_index(np.argmax(L),L.shape); print('max',L.max(),'at',x,y,'u',x/W,'elev',90-180*(y+.5)/H)
# angular distance
lon=(np.arange(W)+.5)/W*2*np.pi; lat=np.pi/2-(np.arange(H)+.5)/H*np.pi
LON,LAT=np.meshgrid(lon,lat); sl,sa=lon[x],lat[y]
cosang=np.sin(LAT)*np.sin(sa)+np.cos(LAT)*np.cos(sa)*np.cos(LON-sl); ang=np.degrees(np.arccos(np.clip(cosang,-1,1)))
for a0,a1 in [(0,.5),(.5,1),(1,2),(2,4),(4,8),(8,15),(15,30),(30,60),(60,120),(120,180)]:
    m=(ang>=a0)&(ang<a1)&(LAT>0); print(a0,a1,'mean %.3f p99 %.3f max %.3f'%(L[m].mean(),np.percentile(L[m],99),L[m].max()))
if len(sys.argv)>2:
    # soft-min against a flat cap (no angle term: an angle-dependent cap drew a visible ring where it met the halo)
    cap,n=0.9,4.0
    k=(1.0+(np.maximum(L,1e-9)/cap)**n)**(-1.0/n)
    o=d*k[...,None]
    # heavily compressed texels (the disc and inner halo) keep a warm sun tint that reads as a yellow dot: pull them to a pale sky white
    w=np.clip((0.35-k)/0.35,0,1)[...,None]; Lo=(o@np.array([.2126,.7152,.0722]))[...,None]
    o=o*(1-w)+w*Lo*np.array([0.93,1.0,1.08])/(np.array([0.93,1.0,1.08])@np.array([.2126,.7152,.0722]))
    # inpaint: toward the sun, cross-fade to the sky's own elevation profile (row mean over azimuths > 90° from the sun), full inside
    # 15°, none past 90°, so the sun side looks like the rest of the clear sky (no disc, no halo, no hole)
    far=(ang>np.minimum(90.0,ang.max(axis=1,keepdims=True)-25.0))[...,None]; prof=(o*far).sum(axis=1,keepdims=True)/np.maximum(far.sum(axis=1,keepdims=True),1)
    t=np.clip((90.0-ang)/75.0,0,1); t=(t*t*(3-2*t))[...,None]
    o=o*(1-t)+prof*t
    wpfm(sys.argv[2],o)
    L2=o@np.array([.2126,.7152,.0722]); print('new max',L2.max(),'mean',L2.mean(),'old mean',L.mean())
def whdr(p,img):
    m=img.max(axis=2); e=np.zeros(m.shape,np.int32); man,ex=np.frexp(m); 
    sc=np.where(m>1e-32, man*256.0/np.maximum(m,1e-32),0)
    rgbe=np.zeros(img.shape[:2]+(4,),np.uint8)
    rgbe[...,:3]=np.clip(img*sc[...,None],0,255).astype(np.uint8); rgbe[...,3]=np.where(m>1e-32,ex+128,0)
    f=open(p,'wb'); f.write(b'#?RADIANCE\nFORMAT=32-bit_rle_rgbe\n\n-Y %d +X %d\n'%img.shape[:2]); f.write(rgbe.tobytes())
if len(sys.argv)>3: whdr(sys.argv[3],o)
