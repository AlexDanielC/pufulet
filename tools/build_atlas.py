"""Cuts Pufulet's frames out of sheet.png -> src/atlas.png + src/atlas.txt
atlas.txt line: clip index x y w h anchorX anchorY   (anchor = ground point between the paws)"""
from PIL import Image, ImageDraw
import numpy as np
from scipy import ndimage as nd
A=np.array(Image.open('tools/sheet.png').convert('RGBA')).astype(np.float32)
OUT=2.0
# clip: (panel box, scale so the head keeps one size, fixed baseline or None, min component size)
P=dict(
 idle=((440,10,1526,88),1.0,None,1000), peek=((1025,100,1526,168),.9,168,1000), blinkpeek=((440,100,874,168),.9,168,1000),
 run=((1015,183,1526,252),1.3,246,1000),
 sit=((430,265,884,342),1.1,None,1000), jump=((995,264,1526,342),1.25,None,1000),
 play=((443,356,1524,440),1.0,None,1000), stretch=((405,454,915,536),1.08,None,1000),
 groom=((1038,454,1526,536),1.08,None,1000), sleep=((422,550,1526,629),1.0,620,1000),
 roll=((380,643,928,718),1.05,705,1000), curious=((1048,643,1526,718),1.08,None,1000),
 eat=((105,732,555,806),1.05,None,1000), drink=((662,732,1019,806),1.05,None,1000), meow=((1135,732,1526,806),1.08,None,1000))
EX=dict(love=((25,870,146,980),.74),happy=((155,874,236,980),.8),yawn=((236,862,322,980),.72),surprised=((322,882,416,980),.78),
 dizzy=((424,868,512,980),.74),box=((532,866,638,974),.82),boxhide=((638,884,736,974),.82),behind=((738,834,818,966),.72),
 reach=((826,856,936,972),.76),zoom=((944,882,1064,966),1.0),back=((1066,862,1156,966),.8),laptop=((1162,846,1345,976),.85),belly=((1338,858,1518,984),.62))
lum=A[...,:3].mean(2)
def ramp(a,lo=140,hi=238): return np.clip((a-lo)/(hi-lo),0,1)
def keep(mask,al):            # keep alpha only close to the component, antialiased
    m=nd.binary_dilation(mask,iterations=2); return al*m
frames=[]
def add(clip,box,mask,al,scale,base):
    x0,y0,x1,y1=box
    a=keep(mask,al)
    ys,xs=np.where(a>.05); X0,X1,Y0,Y1=xs.min(),xs.max()+1,ys.min(),ys.max()+1
    sub=A[y0+Y0:y0+Y1,x0+X0:x0+X1,:3]; a=a[Y0:Y1,X0:X1]
    if base is None:
        br=(a>.6)&(sub.mean(2)>92); rows=np.where(br.sum(1)>=4)[0]; base=y0+Y0+rows.max()+1
    sc=scale*OUT; w,h=int(round(sub.shape[1]*sc)),int(round(sub.shape[0]*sc))
    pm=np.dstack([sub/255*a[...,None],a])
    pm=np.dstack([np.array(Image.fromarray(pm[...,i].astype(np.float32),'F').resize((w,h),Image.LANCZOS)) for i in range(4)])
    pm=pm+.7*(pm-nd.gaussian_filter(pm,(1.3,1.3,0)))   # sharpen, colour and edge alike
    al2=np.clip(pm[...,3],0,1); rgb=np.where(al2[...,None]>.01,pm[...,:3]/np.maximum(al2,.01)[...,None],0)
    im=(np.dstack([np.clip(rgb,0,1),al2])*255+.5).astype(np.uint8)
    frames.append([clip,im,w/2.0,(base-(y0+Y0))*sc])
# hi-res walk: tools/walk.png, 8 poses in a row. The drawn shadow becomes a soft one and the still tail gets a sway.
SHEET=A
A=np.array(Image.open('tools/walk.png').convert('RGBA')).astype(np.float32)
WY0,WY1,GROUND=270,530,510
band=A[WY0:WY1]; l,n=nd.label(band[...,3]>200)
for i,x in enumerate(sorted(s[1].start for k,s in enumerate(nd.find_objects(l)) if (l[s]==k+1).sum()>20000)):
    x0=max(0,x-6); x1=x0+270 if i<7 else A.shape[1]
    c=A[WY0:WY1,x0:x1].copy(); al=np.clip((c[...,3]-25)/205,0,1)
    if i<7: al[:,266:]=0
    ll,_=nd.label(al>.3); sizes=np.bincount(ll.ravel()); sizes[0]=0
    whisk=np.zeros_like(al,bool); whisk[70:170,230:]=True          # loose whiskers stay
    al*=nd.binary_dilation(ll==sizes.argmax(),iterations=2)|whisk
    yy=np.arange(WY0,WY1)[:,None]
    sh=(yy>490)&(c[...,2]>c[...,0]+2)&(c[...,:3].mean(2)>85)&(al>.2)
    sh=nd.binary_opening(sh,iterations=2); sh=nd.binary_dilation(sh,iterations=4)&(yy>490)&((c[...,2]>c[...,0]-4)|(yy>GROUND+1))&((c[...,:3].mean(2)>60)|(yy>GROUND+1))
    al[sh]=0
    al[(yy>GROUND+1).repeat(al.shape[1],1)]=0
    ll,_=nd.label(al>.3); sizes=np.bincount(ll.ravel()); sizes[0]=0    # crumbs left over from the shadow
    al*=nd.binary_dilation(ll==sizes.argmax(),iterations=1)|whisk
    # tail sway: lean the rows above the rump, more towards the tip
    k=np.clip((368-yy)/85.,0,1); k=k*k*(3-2*k); sway=6*np.sin(2*np.pi*i/8)
    X=np.arange(al.shape[1])[None,:]; f=k*np.clip((118-X)/18.,0,1)*sway
    Y,XX=np.mgrid[0:al.shape[0],0:al.shape[1]].astype(float)
    pm=np.dstack([c[...,:3]*al[...,None],al]); pm=np.dstack([nd.map_coordinates(pm[...,q],[Y,XX-f],order=1) for q in range(4)])
    al=pm[...,3]; rgb=pm[...,:3]/np.maximum(al,.02)[...,None]
    # soft shadow underneath
    e=.34*np.exp(-(((XX-118)/92)**2+((Y-(GROUND-WY0-2))/5.5)**2)**1.5); tot=al+e*(1-al)
    rgb=np.where(tot[...,None]>.01,(rgb*al[...,None]+np.array([38,30,44])*(e*(1-al))[...,None])/np.maximum(tot,.01)[...,None],0)
    A[WY0:WY1,x0:x1,:3]=np.clip(rgb,0,255)
    add('walk',(x0,WY0,x1,WY1),np.ones_like(tot,bool),tot,.38,GROUND)
A=SHEET
for clip,(box,sc,base,mn) in P.items():
    x0,y0,x1,y1=box; al=ramp(A[y0:y1,x0:x1,3]); l,n=nd.label(al>.5)
    comps=[(s[1].start,i) for s,i in zip(nd.find_objects(l),range(1,n+1)) if (l[s]==i).sum()>mn]
    for x,i in sorted(comps):
        m=l==i
        if clip=='play':   # a yarn ball that floats apart belongs to the cat on its left
            s=nd.find_objects(m.astype(int))[0]
            for j in range(1,n+1):
                o=nd.find_objects(l)[j-1]
                if 250<(l==j).sum()<mn and s[1].start<o[1].start<s[1].stop+8: m=m|(l==j)
        add(clip,box,m,al,sc,base)
for clip,(box,sc) in EX.items():
    x0,y0,x1,y1=box
    if clip=='laptop':
        al=Image.new('L',((x1-x0)*8,(y1-y0)*8)); pts=[(1088,88),(1100,83),(1228,78),(1224,136),(1260,121),(1310,118),(1360,130),(1398,165),(1416,215),(1415,248),(1440,258),(1444,290),(1345,363),(1330,362),(1050,341),(1046,318),(1034,310),(1038,295)]
        ImageDraw.Draw(al).polygon([((730+p[0]/2.375-x0)*8,(820+p[1]/2.375-y0)*8) for p in pts],fill=255)
        al=np.array(al.resize((x1-x0,y1-y0),Image.LANCZOS))/255.; m=al>.4
    elif clip=='belly':
        L=lum[y0:y1,x0:x1]; m=L>96; m=nd.binary_opening(m); l,n=nd.label(m); m=l==(1+np.argmax([(l==i).sum() for i in range(1,n+1)]))
        m=nd.binary_fill_holes(nd.binary_closing(m,iterations=2)); m[:, :2]=0
        al=np.clip(nd.gaussian_filter(m.astype(float),.7)*1.6-.3,0,1)
    else:
        al=ramp(A[y0:y1,x0:x1,3],205,246); l,n=nd.label(al>.55); m=l==(1+np.argmax([(l==i).sum() for i in range(1,n+1)]))
    if clip=='back': m=m&nd.binary_fill_holes(nd.binary_opening(lum[y0:y1,x0:x1]>88)); al=al*nd.binary_dilation(m)
    add(clip,box,m,al,sc,None)
# props: yarn ball, butterfly
def prop(clip,box,maskf,sc):
    x0,y0,x1,y1=box; S=A[y0:y1,x0:x1,:3]; m=maskf(S,x0,y0); al=np.clip(nd.gaussian_filter(m.astype(float),.5)*1.5-.25,0,1)
    add(clip,box,m,al,sc,None); frames[-1][3]=frames[-1][1].shape[0]/2
prop('ball',(636,408,668,437),lambda S,x,y:(lambda g:(g[0]+y-422.7)**2+(g[1]+x-651.8)**2<11.8**2)(np.mgrid[0:S.shape[0],0:S.shape[1]]),1.0)
def bf(S,x,y):
    m=(S[...,2]>S[...,0]+35)&(S[...,2]>130); l,n=nd.label(nd.binary_closing(m)); return l==(1+np.argmax([(l==i).sum() for i in range(1,n+1)]))
prop('butterfly',(932,834,974,872),bf,1.2)
# horizontal alignment inside a clip: slide every frame onto the previous one (smallest premultiplied difference)
prev=None
def canvas(f,dx):
    c=np.zeros((230,460),np.float32); im=f[1]; g=im[...,:3].mean(2)/255.*(im[...,3]/255.)+im[...,3]/255.*.6
    x=int(round(230-f[2]+dx)); y=int(round(200-f[3])); h,w=g.shape
    y2=max(y,0); c[y2:y+h, x:x+w]=g[y2-y:][: 230-y2]; return c
for f in frames:
    if prev is not None and prev[0]==f[0]:
        ref=canvas(prev,0); best=min(range(-36,37),key=lambda d:((canvas(f,d)-ref)**2).sum()+d*d*.02)
        f[2]-=best
    prev=f
W=1600;x=y=rh=0;pos=[]
for f in frames:
    h,w=f[1].shape[:2]
    if x+w+2>W: x=0;y+=rh+2;rh=0
    pos.append((x,y)); x+=w+2; rh=max(rh,h)
at=np.zeros((y+rh,W,4),np.uint8); cnt={}; lines=[]
for f,(x,y) in zip(frames,pos):
    h,w=f[1].shape[:2]; at[y:y+h,x:x+w]=f[1]; i=cnt.get(f[0],0); cnt[f[0]]=i+1
    lines.append('%s %d %d %d %d %d %.1f %.1f'%(f[0],i,x,y,w,h,f[2],f[3]))
import os; os.makedirs('src',exist_ok=True)
Image.fromarray(at).save('src/atlas.png',optimize=True); open('src/atlas.txt','w',newline='\n').write('\n'.join(lines)+'\n'); print(at.shape,cnt)
# contact sheet, every frame placed on its anchor, for checking by eye
clips=list(cnt); CW,CH=200,190
for bgn,bg,part in (('w',(255,255,255),clips[:9]),('g',(40,110,60),clips[9:])):
    rows=[]; 
    for c in part:
        fs=[f for f in frames if f[0]==c]
        for k in range(0,len(fs),10): rows.append(fs[k:k+10])
    sh=Image.new('RGB',(CW*10,CH*len(rows)),bg); d=ImageDraw.Draw(sh)
    for r,fs in enumerate(rows):
        d.text((4,r*CH+4),fs[0][0],fill=(255,0,0)); d.line((0,r*CH+170,CW*10,r*CH+170),fill=(200,120,120))
        for c,f in enumerate(fs):
            im=Image.fromarray(f[1]); sh.paste(im,(int(c*CW+CW/2-f[2]),int(r*CH+170-f[3])),im)
    sh.save(os.path.join(os.environ['TEMP'],'contact_%s.png'%bgn))

# app icon: the head from the first idle frame
f=frames[0][1]; h=Image.fromarray(f).crop((20,0,f.shape[1],92)); q=Image.new('RGBA',(96,96)); q.paste(h,((96-h.width)//2,2),h)
q.resize((256,256),Image.LANCZOS).save('src/pufulet.ico',sizes=[(16,16),(32,32),(48,48),(256,256)])
