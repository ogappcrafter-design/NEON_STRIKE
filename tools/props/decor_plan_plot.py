import json, math, cv2, numpy as np, sys
W = 1600
img = cv2.resize(cv2.imread('/home/claude/neon_strike/Assets/NeonStrike/Art/Map/the_strip_ground.jpg'), (W, W))
img = (img * 0.55).astype(np.uint8)
def P(x, z): return (int((x + 60) / 120 * W), int((60 - z) / 120 * W))
def M(m): return m / 120 * W
def poly(pts, col, w): cv2.polylines(img, [np.array([P(*p) for p in pts], np.int32)], False, col, w, cv2.LINE_AA)
top = [(-46,-36),(-46,46),(36,46)]; mid=[(-38,-38),(38,38)]; bot=[(-36,-46),(46,-46),(46,36)]
for lane, w in ((top,9),(mid,7),(bot,10)):
    poly(lane, (90,90,90), int(M(w)))
river = [(-11,-33),(3,-31),(11,-29),(15,-24),(14.5,-16),(21,-5),(30,3.5),(39,9.5)]
poly(river, (255,120,40), int(M(8)))
def off_line(lane, width, side):
    off = width/2+2.5; out=[]
    rights=[]
    for i in range(len(lane)-1):
        dx,dz = lane[i+1][0]-lane[i][0], lane[i+1][1]-lane[i][1]; L=math.hypot(dx,dz); rights.append((dz/L,-dx/L))
    for i,p in enumerate(lane):
        if i==0: n=rights[0]
        elif i==len(lane)-1: n=rights[-1]
        else:
            a,b=rights[i-1],rights[i]; d=1+a[0]*b[0]+a[1]*b[1]; n=((a[0]+b[0])/d,(a[1]+b[1])/d)
        out.append((p[0]+n[0]*off*side, p[1]+n[1]*off*side))
    return out
for lane,w,s in ((top,9,1),(mid,7,1),(mid,7,-1),(bot,10,-1)):
    poly(off_line(lane,w,s),(60,60,200),int(M(3)))
e=61.5; poly([(-e,-e),(e,-e),(e,e),(-e,e),(-e,-e)],(60,60,200),int(M(3)))
for (x,z) in [(-22,10),(-10,22),(2,-18),(30,-8),(-30,28),(28,-30),(16,30),(30,16),(-16,-30),(-30,-16)]:
    a=(x-0.7071*4.2, z+0.7071*4.2); b=(x+0.7071*4.2, z-0.7071*4.2); poly([a,b],(60,60,200),int(M(3)))
for (x,z),r,lab in [((-30,30),5,'BOSS rhino'),((-36,12),4,'rat'),((-12,36),4,'spider'),((29,-35),5,'BOSS warg'),((36,-18),4,'zwolf'),((25,-21),4,'bear')]:
    cv2.circle(img,P(x,z),int(M(r)),(0,200,255),2); cv2.putText(img,lab,P(x-3,z+r+1),0,0.5,(0,220,255),1)
for (x,z),r,lab in [((-37,-3),6,'Lullaby'),((20,-38),6,'Kuro'),((-26,14),5,'NanaA'),((-14,26),5,'NanaB'),((4,-10),3,'Supply'),((-14,14),2.5,'Cathedral')]:
    cv2.circle(img,P(x,z),int(M(r)),(255,0,255),2); cv2.putText(img,lab,P(x-3,z+r+1),0,0.5,(255,120,255),1)
for (x,z) in [(-50,-50),(50,50)]: cv2.circle(img,P(x,z),int(M(16)),(255,255,255),1)
# grid
for v in range(-60,61,10):
    cv2.line(img,P(v,-60),P(v,60),(40,40,40),1); cv2.line(img,P(-60,v),P(60,v),(40,40,40),1)
    cv2.putText(img,str(v),P(v,-59),0,0.4,(200,200,200),1); cv2.putText(img,str(v),P(-59.5,v),0,0.4,(200,200,200),1)
# extra marks from argv json
if len(sys.argv)>2:
    for d in json.load(open(sys.argv[2])):
        x,z=d['p']; cv2.circle(img,P(x,z),max(3,int(M(d.get('r',0.8)))),tuple(d.get('c',(0,255,0))),-1); cv2.putText(img,d.get('n',''),P(x+0.8,z),0,0.38,(0,255,0),1)
cv2.imwrite(sys.argv[1], img)
