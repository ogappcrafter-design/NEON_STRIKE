# Block masks -> straight-edged polygons snapped to the outer edge of the painted curb, rounded corners.
import numpy as np, cv2, json
from shapely.geometry import Polygon, box, Point
from shapely.ops import unary_union
im=cv2.imread(__import__('os').path.join(__import__('os').path.dirname(__file__), '../../Assets/NeonStrike/Art/Map/the_strip_ground.jpg'))
FN=4096; fppm=FN/120
Lf=cv2.GaussianBlur(cv2.cvtColor(im,cv2.COLOR_BGR2LAB)[:,:,0].astype(np.float32),(0,0),1.2)
def lum(x,z):
    u=(x+60)*fppm; v=(60-z)*fppm
    return cv2.remap(Lf,np.float32(u).reshape(1,-1),np.float32(v).reshape(1,-1),cv2.INTER_LINEAR,borderMode=cv2.BORDER_REPLICATE)[0]
N=2048; ppm=N/120
M=np.load('masks.npz')
edgebox=box(-60.6,-60.6,60.6,60.6)
def line_int(p,d,q,e):
    den=d[0]*e[1]-d[1]*e[0]
    if abs(den)<1e-6: return None
    t=((q[0]-p[0])*e[1]-(q[1]-p[1])*e[0])/den
    return (p[0]+d[0]*t,p[1]+d[1]*t)
out={}; report=[]
for name in M.files:
    m=M[name].astype(np.uint8)
    m=cv2.morphologyEx(m,cv2.MORPH_CLOSE,cv2.getStructuringElement(cv2.MORPH_ELLIPSE,(51,51)))
    m=cv2.morphologyEx(m,cv2.MORPH_OPEN,cv2.getStructuringElement(cv2.MORPH_ELLIPSE,(9,9)))
    cnts,_=cv2.findContours(m,cv2.RETR_EXTERNAL,cv2.CHAIN_APPROX_NONE)
    res=[]
    for c in cnts:
        if cv2.contourArea(c)<4*ppm*ppm: continue
        a=cv2.approxPolyDP(c,0.3*ppm,True)[:,0,:]
        P=[((u+0.5)/ppm-60,60-(v+0.5)/ppm) for u,v in a]
        pg=Polygon(P)
        if not pg.is_valid: pg=pg.buffer(0)
        if pg.exterior.is_ccw is False: P=P[::-1]
        n=len(P); offs=[None]*n; lines=[]
        for i in range(n):
            p=np.array(P[i]); q=np.array(P[(i+1)%n]); d=q-p; L=np.linalg.norm(d)
            if L<1e-6: lines.append((p,np.array([1.0,0.0]),np.array([0.0,0.0]),L)); continue
            d/=L; nrm=np.array([d[1],-d[0]])           # CCW polygon: outward is to the right
            lines.append((p,d,nrm,L))
            if L<1.5: continue
            ss=np.linspace(-0.3,0.9,49); found=[]
            for t in np.linspace(0.15,0.85,9):
                base=p+d*L*t
                prof=lum(base[0]+nrm[0]*ss, base[1]+nrm[1]*ss)
                g=np.gradient(prof)
                k=np.argmin(g)                          # steepest light -> dark going outward
                if g[k]<-4: found.append(ss[k])
            if len(found)>=3: offs[i]=float(np.clip(np.median(found),-0.3,0.8))
        for i in range(n):
            if offs[i] is None:
                nb=[o for o in (offs[i-1],offs[(i+1)%n]) if o is not None]
                offs[i]=float(np.mean(nb)) if nb else 0.25
        V=[]
        for i in range(n):
            p0,d0,n0,_=lines[i-1]; p1,d1,n1,_=lines[i]
            a0=p0+n0*offs[i-1]; a1=p1+n1*offs[i]
            x=line_int(a0,d0,a1,d1) if abs(d0[0]*d1[1]-d0[1]*d1[0])>0.17 else None
            V.append(x if x is not None else tuple(np.array(P[i])+(n0*offs[i-1]+n1*offs[i])/2))
        pg=Polygon(V).buffer(0)
        pg=pg.buffer(-0.7,join_style=1).buffer(0.7,join_style=1)     # rounded outside corners like the painted curbs
        pg=pg.intersection(edgebox).simplify(0.03)
        geoms=[pg] if pg.geom_type=='Polygon' else [g for g in getattr(pg,'geoms',[]) if g.geom_type=='Polygon']
        for g in geoms:
            if g.area>3: res.append(g)
        report.append(f'{name}:{n}e/{np.round(np.median(offs),2)}')
    out[name]=[[[round(x,3),round(z,3)] for x,z in list(g.exterior.coords)[:-1]] for g in res]
json.dump(out,open('blocks.json','w'))
print(' '.join(report)); print('verts',sum(len(p) for v in out.values() for p in v),'area',round(sum(Polygon(p).area for v in out.values() for p in v)))
