import numpy as np, cv2, json, sys
im=cv2.imread(__import__('os').path.join(__import__('os').path.dirname(__file__), '../../Assets/NeonStrike/Art/Map/the_strip_ground.jpg'))
N=2048; ppm=N/120; s=cv2.resize(im,(N,N),interpolation=cv2.INTER_AREA)
L=cv2.cvtColor(s,cv2.COLOR_BGR2LAB)[:,:,0]
hsv=cv2.cvtColor(s,cv2.COLOR_BGR2HSV)
th=cv2.morphologyEx(L,cv2.MORPH_TOPHAT,cv2.getStructuringElement(cv2.MORPH_ELLIPSE,(11,11)))
T=float(sys.argv[1]) if len(sys.argv)>1 else 22
barrier=(th>T).astype(np.uint8)
barrier=cv2.dilate(barrier,np.ones((3,3),np.uint8))
def P(x,z): return int(round((x+60)*ppm)), int(round((60-z)*ppm))
seeds=json.load(open('seeds.json'))
extra=json.load(open('barriers.json')) if __import__('os').path.exists('barriers.json') else []
for line in extra:
    pts=np.array([P(*p) for p in line]); cv2.polylines(barrier,[pts],False,1,3)
cv2.imwrite('barrier.png',barrier*255)
masks={}
clips=json.load(open('clips.json'))
ov=s.copy()
rng=np.random.RandomState(3)
for name,pts in seeds.items():
    reg=np.zeros((N,N),np.uint8)
    for (x,z) in pts:
        u,v=P(x,z)
        # step off a painted line if the seed landed on one
        if barrier[v,u]:
            ys,xs=np.nonzero(barrier[v-15:v+16,u-15:u+16]==0)
            if len(xs)==0: continue
            k=np.argmin((xs-15)**2+(ys-15)**2); u,v=u-15+xs[k],v-15+ys[k]
        m=np.zeros((N+2,N+2),np.uint8); m[1:-1,1:-1]=barrier
        img=np.zeros((N,N),np.uint8)
        cv2.floodFill(img,m,(int(u),int(v)),255,flags=4|(255<<8))
        reg|=(m[1:-1,1:-1]==255).astype(np.uint8)
    if name in clips:
        cm=np.zeros((N,N),np.uint8); cv2.fillPoly(cm,[np.array([P(*p) for p in clips[name]])],1); reg&=cm
    x,z=pts[0]
    reg=cv2.morphologyEx(reg,cv2.MORPH_CLOSE,cv2.getStructuringElement(cv2.MORPH_ELLIPSE,(9,9)))
    # fill holes
    cnts,_=cv2.findContours(reg,cv2.RETR_EXTERNAL,cv2.CHAIN_APPROX_NONE)
    full=np.zeros_like(reg); cv2.drawContours(full,cnts,-1,1,-1)
    area=full.sum()/ppm/ppm
    masks[name]=full
    col=tuple(int(c) for c in rng.randint(60,255,3))
    ov[full>0]=(ov[full>0]*0.45+np.array(col)*0.55).astype(np.uint8)
    cv2.putText(ov,name,P(x,z),cv2.FONT_HERSHEY_SIMPLEX,1.2,(255,255,255),3)
    print(name, round(area,1),'m2')
np.savez_compressed('masks.npz',**masks)
cv2.imwrite('flood_ov.jpg',cv2.resize(ov,(1200,1200)))
