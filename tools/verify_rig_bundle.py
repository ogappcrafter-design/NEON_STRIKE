# Reads the .rig.bytes exactly like RiggedHero.cs will, poses it in Unity space, renders the front view.
import struct, sys, numpy as np
from PIL import Image, ImageDraw
d=open(sys.argv[1],'rb').read(); o=0
def rd(fmt):
    global o; v=struct.unpack_from('<'+fmt,d,o); o+=struct.calcsize('<'+fmt); return v
def rs():
    n,=rd('i'); global o; s=d[o:o+n].decode(); o+=n; return s
def arr(n,c,dt='f4'):
    global o; a=np.frombuffer(d,'<'+dt,count=n*c,offset=o).reshape(n,c).astype(float if dt=='f4' else int); o+=n*c*4; return a
assert d[:4]==b'NSRG'; o=4; ver,=rd('i'); nb,=rd('i')
names=[];par=[];lp=[];lr=[];ls=[]
for _ in range(nb):
    names.append(rs()); par.append(rd('i')[0]); lp.append(np.array(rd('3f'))); lr.append(np.array(rd('4f'))); ls.append(np.array(rd('3f')))
nv,=rd('i'); P=arr(nv,3); N=arr(nv,3); UV=arr(nv,2); JO=arr(nv,4,'i4'); W=arr(nv,4)
nt,=rd('i'); T=arr(nt//3,3,'i4'); nj,=rd('i'); BP=arr(nj,16).reshape(nj,4,4)
nc,=rd('i'); clips=[]
for _ in range(nc):
    name=rs(); dur,=rd('f'); ncv,=rd('i'); cv=[]
    for _ in range(ncv):
        bone,prop,nk=rd('iii'); ts=arr(nk,1)[:,0]; v=arr(nk,4 if prop==1 else 3); cv.append((bone,prop,ts,v))
    clips.append((name,dur,cv))
tex=np.asarray(Image.open(sys.argv[3]).convert('RGB')); th,tw=tex.shape[:2]
col=tex[np.clip(((1-UV[:,1])*th).astype(int),0,th-1),np.clip((UV[:,0]*tw).astype(int),0,tw-1)]   # Unity v is bottom-up
def q2m(q):
    x,y,z,w=q; return np.array([[1-2*(y*y+z*z),2*(x*y-z*w),2*(x*z+y*w)],[2*(x*y+z*w),1-2*(x*x+z*z),2*(y*z-x*w)],[2*(x*z-y*w),2*(y*z+x*w),1-2*(x*x+y*y)]])
def pose(clip,t):
    p=[x.copy() for x in lp]; r=[x.copy() for x in lr]; s=[x.copy() for x in ls]
    if clip:
        for bone,prop,ts,v in clip[2]:
            k=np.interp(t,ts,np.arange(len(ts))); i0=int(np.floor(k)); i1=min(i0+1,len(ts)-1); f=k-i0
            val=v[i0]*(1-f)+v[i1]*f
            if prop==1: r[bone]=val/np.linalg.norm(val)
            elif prop==0: p[bone]=val
            else: s[bone]=val
    G=[None]*nb
    for i in range(nb):
        M=np.eye(4); M[:3,:3]=q2m(r[i])*s[i]; M[:3,3]=p[i]
        G[i]=M if par[i]<0 else G[par[i]]@M
    Mj=np.stack([G[k]@BP[k] for k in range(nj)])
    ph=np.c_[P,np.ones(nv)]; out=np.zeros((nv,3))
    for k in range(4): out+=W[:,k:k+1]*np.einsum('nij,nj->ni',Mj[JO[:,k]],ph)[:,:3]
    return out
S=200; frames=[0,0.25,0.5,0.75,1.0]
sheet=Image.new('RGB',(S*len(frames)+170,S*(len(clips)+1)),(20,20,28)); dr=ImageDraw.Draw(sheet)
sel=np.random.RandomState(1).choice(nv,min(nv,40000),replace=False)
rows=[('bind pose',None,0)]+[(c[0],c,c[1]) for c in clips]
for ri,(nm,c,dur) in enumerate(rows):
    dr.text((4,ri*S+S//2),nm[:24],fill=(230,230,230))
    for fi,f in enumerate(frames if c else [0]):
        X=pose(c,dur*f)[sel]
        im=np.full((S,S,3),(32,32,44),np.uint8); sc=S/1.4
        u=(S/2-X[:,0]*sc).astype(int); v=(S*0.95-X[:,1]*sc).astype(int); z=X[:,2]   # front view from +z: screen x = -x (Unity)
        ok=(u>=0)&(u<S)&(v>=0)&(v<S); order=np.argsort(z[ok]); im[v[ok][order],u[ok][order]]=col[sel][ok][order]
        sheet.paste(Image.fromarray(im),(170+fi*S,ri*S))
sheet.save(sys.argv[2]); print('bones',nb,'verts',nv,'tris',nt//3,'joints',nj,'clips',nc)
