"""ERA settlement kit. Run Blender -b --factory-startup --python build.py from the repo.
Blender axes X width, Y rear, Z up. Author at the simulated dimensions in metres.
"""
import bpy, bmesh, json, struct, random, math
from math import sin, cos, pi
from mathutils import Vector
from pathlib import Path

HERE=Path(__file__).resolve().parent
OUT=HERE.parents[1]/'Assets/Era/Resources/Architecture034'
OUT.mkdir(parents=True,exist_ok=True)
bpy.ops.wm.read_factory_settings(use_empty=True)
sc=bpy.context.scene
rng=random.Random(1347)
palette={
    'tile':'AD4C34','clay':'C65C39','ridge':'DD7849','oxide':'923D31',
    'shutter':'48786E','wall':'E9CE9B','shade':'C9A97A','lime':'F9E7C3',
    'oak':'79452F','nut':'4C3029','bark':'322426','edge':'A96A41','board':'91543B',
    'rock':'87807A','ash':'999488','granite':'6B6A69','chalk':'B9B3A1','grout':'47494C',
    'gold':'D8A04F','honey':'FFE8A2','amber':'F8AB4F','iron':'37444A','steel':'737E85',
    'leaf':'608644','sprig':'90AE50','pine':'335C4D','berry':'D55843','bloom':'F2A0A3',
    'gem':'64E3CD','heart':'BEFFF0','red':'AB3E2C','fire':'FF7532',
    'slate':'4D6472','lead':'667E8C','tin':'8A97A0','ironstone':'374958',
    'moss':'466E5C','fern':'62866F','lichen':'91A678','malachite':'345B4F'
}
def linear(x):
    return x/12.92 if x<=.04045 else ((x+.055)/1.055)**2.4
def rgb(h):
    return tuple(linear(n/255) for n in bytes.fromhex(h))
materials=[]
for k,v in palette.items():
    m=bpy.data.materials.new(k)
    m.diffuse_color=(*rgb(v),1)
    m.use_nodes=True
    shader=m.node_tree.nodes.get('Principled BSDF')
    shader.inputs['Base Color'].default_value=m.diffuse_color
    shader.inputs['Roughness'].default_value=.84
    materials.append(m)
def start(name):
    global col
    col=bpy.data.collections.new(name)
    sc.collection.children.link(col)
    kits.append(col)
def component(name):
    global vs,fs,ms,part
    vs=[];fs=[];ms=[];part=name
def finish():
    data=bpy.data.meshes.new(part)
    data.from_pydata(vs,[],fs)
    for m in materials:data.materials.append(m)
    for p,m in zip(data.polygons,ms):p.material_index=m
    bm=bmesh.new();bm.from_mesh(data)
    bmesh.ops.recalc_face_normals(bm,faces=list(bm.faces))
    assert all(e.is_manifold for e in bm.edges),part
    bm.to_mesh(data);bm.free()
    data.update()
    assert min(p.area for p in data.polygons)>1.e-7,part
    ob=bpy.data.objects.new(part,data);col.objects.link(ob)
def loft(a,b,mat):
    n=len(a);i=len(vs);vs.extend(a);vs.extend(b)
    fs.extend([tuple(i+j for j in range(n)),tuple(i+j+n for j in range(n))])
    for j in range(n):
        k=(j+1)%n;fs.append((i+j,i+k,i+k+n,i+j+n))
    slot=list(palette).index(mat)
    if slot<4 and col.name in ('Copper forge','Herbalist lodge'):
        slot+=32 if col.name=='Copper forge' else 36
    ms.extend([slot]*(n+2))
def rect(x,y,w,d,c=0):
    a=x-w*.5;b=x+w*.5;e=y-d*.5;f=y+d*.5
    if not c:return [(a,e),(b,e),(b,f),(a,f)]
    return [(a+c,e),(b-c,e),(b,e+c),(b,f-c),(b-c,f),(a+c,f),(a,f-c),(a,e+c)]
def box(x,y,z,w,d,h,mat,c=0):
    q=rect(x,y,w,d,c)
    loft([(a,b,z-h*.5) for a,b in q],[(a,b,z+h*.5) for a,b in q],mat)
def front(poly,y,depth,mat):
    loft([(x,y-depth*.5,z) for x,z in poly],[(x,y+depth*.5,z) for x,z in poly],mat)
def roof(s,x0,x1,y0,y1,t,mat,extra=0,notch=0):
    # Top envelope mirrors WorldBuilding.PlatformTop. Individual rows stair by millimetres.
    def slope(a):return 3.054-.53*a+extra
    p=rect((x0+x1)/2,(y0+y1)/2,x1-x0,y1-y0,notch)
    loft([(s*x,y,slope(x)-t) for x,y in p],[(s*x,y,slope(x)) for x,y in p],mat)
def beam(a,b,w,d,m):
    a=Vector(a);b=Vector(b);vec=(b-a).normalized()
    x=vec.cross(Vector((0,1,0)) if abs(vec.y)<.99 else Vector((1,0,0))).normalized()*w/2
    y=x.cross(vec).normalized()*d/2
    offs=[x+y,x-y,-x-y,-x+y]
    loft([a+v for v in offs],[b+v for v in offs],m)
def ring(r,z,n=12,x=0,y=0,tw=0):
    return [(x+cos(i*2*pi/n+tw)*r,y+sin(i*2*pi/n+tw)*r,z) for i in range(n)]
def column(x,y,z,r,h,m,n=10,r2=None):
    loft(ring(r,z,n,x,y),ring(r if r2 is None else r2,z+h,n,x,y),m)
def sector(a,b,ri,ro,z,thick,m):
    p=[(cos(t)*r,sin(t)*r) for t,r in [(a,ri),(a,ro),(b,ro),(b,ri)]]
    loft([(x,y,z-thick) for x,y in p],[(x,y,z) for x,y in p],m)
def window(x,s,style,along=False):
    def b(u,v,z,w,d,h,m):
        if along:box(s*(2.93+v),x+u,z,d,w,h,m)
        else:box(x+u,s*(2.22+v),z,w,d,h,m)
    b(0,.04,.68,1.04,.10,.9,'nut')
    b(0,.105,.70,.87,.05,.67,'amber')
    for i in [-1,1]:
        b(i*.211,.139,.82,.343,.024,.27,'honey')
        b(i*.211,.139,.506,.343,.024,.225,'amber')
        b(i*.228,.154,.43,.344,.02,.068,'honey')
        if not along:
            b(i*.677,.11,.705,.274,.14,.745,'pine' if style==1 else 'shutter')
            for z in [.436,.943]:b(i*.677,.19,z,.262,.04,.062,'edge')
            b(i*.677,.185,.695,.022,.03,.43,'nut')
    b(0,.155,.68,.052,.04,.749,'nut')
    b(0,.158,.65,.87,.042,.049,'nut')
    b(0,.1,1.121,1.17,.145,.096,'edge')
    b(0,.158,.264,1.22,.226,.093,'oak')
def hanging_lamp(x,s):
    y=s*2.445
    box(x,s*2.34,1.18,.08,.28,.09,'iron')
    box(x,y,1.09,.05,.06,.12,'gold')
    column(x,y,.80,.106,.236,'honey',6,.092)
    column(x,y,1.023,.151,.093,'iron',6,.061)
    column(x,y,.744,.077,.064,'iron',6,.13)
    for i in range(3):
        a=i*2*pi/3
        box(x+.092*cos(a),y+.092*sin(a),.916,.021,.021,.24,'iron')
def door(style):
    first=len(vs)
    def panel(hw,h,c,y,d,mat):
        front([(-hw,-.08),(hw,-.08),(hw,h-c),(hw-c,h),(-hw+c,h),(-hw,h-c)],y,d,mat)
    panel(.72,1.637,.31,-2.246,.16,'nut')
    panel(.614,1.557,.265,-2.348,.092,'edge')
    panel(.559,1.499,.232,-2.404,.06,'bark')
    for i in range(7):
        x=(i-3)*.153
        z=1.458-max(0,abs(x)-.27)
        box(x,-2.44,z/2,.143,.05,z,'oak' if i%2 else 'board')
    for z in [.36,1.05]:
        box(-.286,-2.478,z,.504,.043,.075,'iron')
        for x in [-.46,-.135]:box(x,-2.506,z,.053,.024,.048,'gold')
    box(.342,-2.484,.684,.081,.05,.206,'iron')
    box(.342,-2.527,.687,.076,.064,.083,'gold',.021)
    front([(-.115,1.251),(0,1.39),(.115,1.251),(0,1.113)],-2.485,.06,'gold')
    box(0,-2.493,.03,1.423,.187,.134,'chalk',.04)
    for i in range(first,len(vs)):
        x,y,z=vs[i];vs[i]=(x*1.105,y,z*1.39)
    hanging_lamp(.839,-1)
    # Guild escutcheon at the opposite jamb: leaf, anvil or sun.
    x=-.862;y=-2.445;z=.85
    front([(x-.14,z+.23),(x+.14,z+.23),(x+.14,z-.087),(x,z-.227),(x-.14,z-.087)],y,.08,['shutter','iron','red'][style])
    if style==1:
        box(x,y-.05,z+.036,.21,.03,.058,'gold')
        box(x,y-.05,z-.034,.085,.03,.099,'gold')
        box(x,y-.05,z-.083,.156,.03,.027,'gold')
    else:
        front([(x-.085,z),(x,z+.155),(x+.085,z),(x,z-.1)],y-.049,.026,'gold')
def garden(s):
    # Herbs deliberately stay under the sill so the house reads at combat distance.
    for side in [-1,1]:
        x=side*1.831;y=2.455*s
        box(x,y,.212,1.09,.24,.188,'board',.03)
        box(x,y,.303,1.17,.256,.052,'edge')
        for j in range(7):
            xx=x+(j-3)*.141
            column(xx,y,.31,.069,.16+rng.random()*.065,rng.choice(['sprig','pine','leaf']),5,.029)
            if j%2==0:column(xx,y,.462,.059,.068,rng.choice(['berry','bloom','honey']),5,.035)
def house(style):
    name=['Hearth cottage','Copper forge','Herbalist lodge'][style]
    start(name);component('01 - Dressed foundations')
    box(0,0,-1.354,6.423,4.914,2.559,'grout',.124)
    for s in [-1,1]:
        for row in range(4):
            for i in range(8):
                box((i-3.5)*.81,2.403*s,-.144-row*.36,.797,.287,.353,rng.choice(['ash','rock','granite']),.037)
            for i in range(6):
                box(3.094*s,(i-2.5)*.743,-.144-row*.36,.317,.72,.354,rng.choice(['rock','granite']),.04)
    box(0,0,.026,6.56,5.13,.124,'chalk',.083)
    finish();component('02 - Timber and lime infill')
    front([(-2.947,.064),(2.947,.064),(2.947,1.378),(0,2.947),(-2.947,1.378)],0,4.44,['wall','shade','lime'][style])
    for s in [-1,1]:
        for x in [-2.895,-.934,.934,2.895]:
            box(x,2.252*s,.699,.159,.166,1.23,'nut')
            box(x,2.254*s,.197,.20,.2,.205,'edge')
        for h in [.146,1.215]:box(0,s*2.25,h,6,.132,.107,'oak')
        for d in [-1,1]:
            beam((.638*d,s*2.338,1.262),(1.205*d,s*2.337,1.61),.106,.094,'oak')
            beam((2.84*d,s*2.335,.826),(2.521*d,s*2.338,1.18),.097,.094,'oak')
        for j in [-1,1]:box(s*2.971,j*.81,.681,.151,.149,1.196,'nut')
        for h in [.147,1.205]:box(s*2.95,0,h,.14,4.547,.111,'oak')
        for d in [-1,1]:
            beam((s*2.966,d*.8,.182),(s*2.969,d*2.205,1.19),.111,.118,'oak')
            beam((s*2.966,d*2.205,.182),(s*2.964,d*.8,1.189),.108,.11,'oak')
        window(0,s,style,True)
        for side in [-1,1]:window(1.848*side,s,style)
        if style!=1:garden(s)
    window(0,1,style)
    # High timber gable with an amber rose window over the door.
    for s in (-1,1):
        for d in (-1,1):
            box(d*.921,s*2.26,1.801,.123,.16,1.17,'nut')
            beam((.973*d,s*2.29,1.319),(2.14*d,s*2.29,1.733),.09,.115,'oak')
            beam((2.12*d,s*2.29,1.29),(2.12*d,s*2.29,1.802),.086,.114,'nut')
        box(0,s*2.30,2.186,2.53,.129,.114,'nut')
        box(0,s*2.28,2.574,.11,.14,.67,'nut')
        for radius,depth,mat in ((.288,.362,'nut'),(.243,.393,'gold'),(.203,.409,'amber')):
            front([(radius*cos(i*pi/4),2.521+radius*sin(i*pi/4)) for i in range(8)],s*2.261,depth,mat)
        for d in (-1,1):
            beam((-.15,s*2.476,2.521-.15*d),(.15,s*2.476,2.521+.15*d),.035,.04,'oak')
    door(style)
    if style==1:
        # Riveted metal shutter bars and a bronze smith's mark on the end wall.
        for side in (-1,1):
            for jamb in (-1,1):
                for i in range(3):
                    box(1.848*jamb+(i-1)*.233,2.426*side,.694,.041,.046,.73,'iron')
            for j in (-1,1):
                box(3.094*side,1.52*j,.693,.09,.414,.216,'gold',.03)
                box(3.157*side,1.52*j,.693,.06,.182,.154,'iron')
    elif style==2:
        for d in (-1,1):
            for s in (-1,1):
                for i in range(7):
                    y=(-2.16+.149*i)*s
                    for j in range(1+(2*i+1)%4):
                        x=d*(3.092+rng.uniform(-.041,.041))
                        column(x,y,1.006-.15*j,.042,.212,rng.choice(['sprig','leaf','pine']),5,.138)
                    if i%2==0:
                        column(d*3.212,y,.977,.055,.092,'bloom',5,.072)
    finish();component('03 - Hand laid shingle courses')
    for s in [-1,1]:
        roof(s,.006,3.30,-2.597,2.598,.109,'nut',-.064)
        for i in range(7):
            x0=.026+i*.463;x1=x0+.463
            n=8+(i%2);w=4.865/n
            for j in range(n):
                y0=-2.432+w*j
                roof(s,x0,x1,y0+.008,y0+w-.008,.072,rng.choices(['tile','clay','oxide'],[6,3,1])[0],-.018+rng.random()*.018,.034)
        for d in [-1,1]:
            beam((.015,2.505*d,2.944),(s*3.258,2.509*d,1.228),.16,.172,'edge')
            beam((.01,2.51*d,3.024),(s*3.26,2.51*d,1.301),.054,.182,'ridge')
            for t in (1.36,2.852):
                box(t*s,d*2.475,2.759-t*.53,.122,.203,.191,'nut')
        box(s*3.213,0,1.175,.144,5.07,.167,'oak')
    for i in range(10):
        box(0,(i-4.5)*.52,3.005,.245,.512,.125,'ridge' if i%3 else 'clay',.045)
    # Framed entry hood. A narrow, more steeply pitched secondary gable.
    for d in [-1,1]:
        beam((0,-2.526,2.411),(.902*d,-2.526,2.015),.121,.122,'nut')
        beam((0,-2.54,2.436),(.902*d,-2.54,2.041),.055,.11,'gold')
    if style==1:
        for j in [-1,1]:
            chimney(2.449,j*.64,.512)
    elif style==0:chimney(-2.05,.935,.532)
    else:chimney(2.286,1.5,.397)
    finish()
def chimney(x,y,w):
    first=len(vs)
    box(x,y,1.735,w*.923,w*.832,.806,'grout')
    for i in range(4):
        box(x,y,1.595+i*.139,w,w*.91,.132,['granite','rock','ash','rock'][i],.046)
    box(x,y,2.122,w*1.173,w*1.04,.1,'chalk',.057)
    box(x,y,2.194,w*.786,w*.667,.075,'bark',.024)
    for i in range(first,len(vs)):
        a,b,c=vs[i];vs[i]=(a,b,c+1.062-.326*abs(x))

def ruin():
    start('Sunken watch ruin')
    component('01 - Exposed masonry courses')
    box(0,0,-1.022,6.32,4.932,3.073,'grout',.18)
    for s in [-1,1]:
        for row in range(6):
            n=7+row%2
            for i in range(n):
                box((i-(n-1)*.5)*6.44/n,s*2.347,.384-row*.327,6.44/n-.015,.45,.316,rng.choice(['rock','granite','ash']),.055)
            for i in range(5):
                box(s*3.073,(i-2)*.834,.38-row*.326,.419,.826,.313,rng.choice(['rock','granite','ash']),.05)
    box(0,0,.616,6.511,5.096,.183,'ash',.177)
    # Paving is intentionally fractured, in a plane 1 cm under the player support.
    for i in range(5):
        for j in range(4):
            box((i-2)*1.291,(j-1.5)*1.245,.694,1.269,1.227,.035,rng.choice(['ash','rock','chalk']),.079)
    finish();component('02 - Fallen parapet')
    for s in [-1,1]:
        for k in range(7):
            if k in [2,3] or (k==4 and s<0):continue
            for row in range([2,1,0,0,1,1,2][k]):
                x=(k-3)*.863
                box(x,s*2.296,.823+.231*row,.83,.48,.228,rng.choice(['granite','rock','ash']),.066)
                if row==1 or k in (1,5):box(x,s*2.294,.945+.231*row,.667,.323,.039,'leaf',.07)
        for k in range(6):
            for row in range([2,1,0,0,1,3][k]):
                box(s*3.071,(k-2.5)*.753,.819+.226*row,.407,.726,.231,rng.choice(['rock','ash','granite']),.037)
        for i in range(9):
            x=s*(1.558+rng.random()*1);y=.978+rng.random()*.853
            column(x,y,.701,.079+rng.random()*.113,.053+rng.random()*.093,rng.choice(['rock','pine','ash']),5,.088)
    for j in range(20):
        sector(j*pi/10+.009,(j+1)*pi/10-.009,1.051,1.427,.727,.033,'granite')
        sector(j*pi/10+.008,(j+1)*pi/10-.008,1.061,1.123,.737,.027,'gold')
    for k in range(8):
        a=k*pi/4;b=(k+.5)*pi/4;c=(k+1)*pi/4
        p=[(cos(u)*r,sin(u)*r) for u,r in [(a,.27),(b,.905 if k%2 else .707),(c,.27),(b,.122)]]
        loft([(x,y,.69) for x,y in p],[(x,y,.727) for x,y in p],'shutter' if k%2 else 'gold')
    finish()
def shrine():
    start('Waystone sanctuary')
    component('01 - Solar steps')
    column(0,0,-.427,3.463,.353,'granite',32)
    column(0,0,-.12,3.005,.117,'rock',32)
    for i in range(32):
        a=i*pi/16;b=a+pi/16
        sector(a+.003,b-.003,2.184,3.489,-.008,.158,'rock' if i%2 else 'ash')
        sector(a+.004,b-.004,2.134,2.224,.013,.067,'gold')
        sector(a+.003,b-.003,3.136,3.268,.021,.076,'grout')
        if i%4==0:sector(a+.006,b-.006,2.357,2.927,.022,.091,'pine')
    for i in range(8):
        a=i*pi/4
        p=[(cos(t+a)*r,sin(t+a)*r) for t,r in [(0,.376),(.168,.789),(0,1.924 if i%2==0 else 1.458),(-.168,.789)]]
        loft([(x,y,-.035) for x,y in p],[(x,y,.019) for x,y in p],'shutter' if i%2 else 'gold')
    column(0,0,-.02,.443,.071,'gold',8)
    column(0,0,.04,.327,.019,'gem',8)
    finish()
    for i in range(3):
        component('02 - Rune pillar '+str(i+1))
        a=i*2*pi/3
        def rot(x,y,z):
            return (x*cos(a)-y*sin(a),x*sin(a)+y*cos(a),z)
        def tower(z1,z2,w1,w2,d1,d2,tone):
            loft([rot(x,y,z1) for x,y in rect(2.94,0,d1,w1,.103)],
                [rot(x,y,z2) for x,y in rect(2.94,0,d2,w2,.102)],tone)
        tower(-.09,.194,1.05,.97,.904,.902,'granite')
        tower(.195,.319,.944,.943,.818,.81,'chalk')
        tower(.307,2.15,.823,.563,.697,.492,'rock')
        tower(.407,.492,.869,.867,.748,.746,'gold')
        tower(1.973,2.092,.676,.674,.588,.595,'grout')
        tower(2.082,2.18,.708,.704,.621,.619,'gold')
        tower(2.172,2.267,.571,.559,.497,.49,'granite')
        for s in [-1,1]:
            # Inset gold frame and faceted teal lozenge on both faces.
            for scale,depth,tone in [(1,.368,'gold'),(.72,.391,'gem')]:
                quad=[(0,-.481),(.221,0),(0,.481),(-.221,0)]
                loft([rot(2.94+s*(depth-.084),y*scale,1.288+z*scale) for y,z in quad],
                     [rot(2.94+s*depth,y*scale,1.288+z*scale) for y,z in quad],tone)
            beam(rot(2.94+s*.32,0,.46),rot(2.94+s*.35,0,.914),.045,.045,'gold')
        x,y,_=rot(2.94,0,0)
        column(x,y,2.233,.068,.186,'gem',6,.164)
        column(x,y,2.417,.165,.265,'heart',6,.014)
        finish()
def rampart():
    # Segment spans one pitch of the existing 96-sided arena perimeter.
    start('Citadel rampart')
    component('01 - Battlement and ashlar')
    box(0,0,1.44,19.86,2.488,9.98,'granite')
    box(0,-.014,6.479,19.89,2.778,.232,'chalk')
    box(0,-1.249,5.91,19.83,.24,.25,'ash')
    box(0,-1.249,1.483,19.84,.169,.261,'rock')
    for j in range(8):
        x=(j-3.5)*2.46
        box(x,-.697,6.983,1.351,1.236,.803,'ash',.116)
        box(x,-.699,7.408,1.42,1.275,.114,'chalk',.11)
    for j in (-1,0,1):
        x=j*6.489
        box(x,-1.292,1.371,1.176,.929,10.03,'rock',.126)
        box(x,-1.426,5.871,1.494,1.126,.336,'ash',.159)
        box(x,-1.393,2.084,1.372,.985,.301,'granite',.109)
        for z in [3.4,4.08,4.76]:box(x,-1.77,z,.166,.088,.546,'grout')
    for x in [-3.34,3.34]:
        front([(x-.79,5.931),(x+.79,5.931),(x+.79,3.68),(x,2.887),(x-.79,3.68)],-1.375,.108,'shutter')
        front([(x-.46,4.33),(x,5.23),(x+.46,4.33),(x,3.61)],-1.451,.066,'gold')
        front([(x-.22,4.33),(x,4.837),(x+.22,4.33),(x,3.928)],-1.511,.067,'pine')
    finish()
def export():
    stats={}
    with (OUT/'Settlement.bytes').open('wb') as stream:
        put=lambda fmt,*args:stream.write(struct.pack('<'+fmt,*args))
        stream.write(b'ERA4')
        put('BB',len(kits),len(materials))
        for value in palette.values():stream.write(bytes.fromhex(value))
        for kit in kits:
            verts=[];faces=[]
            for ob in kit.objects:
                mesh=ob.data
                at=len(verts)
                verts.extend([(v.co.x,v.co.z,v.co.y) for v in mesh.vertices])
                for p in mesh.polygons:faces.append((p.material_index,[i+at for i in reversed(p.vertices[:])]))
            assert len(verts)<65535
            put('HH',len(verts),len(faces))
            for v in verts:put('fff',*v)
            for mat,points in faces:
                put('BB',mat,len(points))
                put('H'*len(points),*points)
            stats[kit.name]={'vertices':len(verts),'triangles':sum(len(f)-2 for m,f in faces),
                'bounds':[[round(fn(v[k] for v in verts),4) for k in range(3)] for fn in [min,max]]}
    import hashlib
    stats['sha256']=hashlib.sha256((OUT/'Settlement.bytes').read_bytes()).hexdigest()
    stats['palette']=palette
    (HERE/'meshes.json').write_text(json.dumps(stats,indent=2)+'\n',encoding='utf-8')
def preview():
    sc.render.engine='CYCLES';sc.cycles.samples=6
    sc.cycles.use_denoising=True
    sc.render.resolution_percentage=100
    sc.render.resolution_x=1440;sc.render.resolution_y=1110
    sc.view_settings.view_transform='Standard'
    sc.world=bpy.data.worlds.new('Morning light')
    sc.world.color=(.56,.629,.703)
    def light(loc,power,color,size):
        bpy.ops.object.light_add(type='AREA',location=loc)
        ob=bpy.context.object;ob.data.energy=power;ob.data.shape='DISK';ob.data.size=size
        ob.data.color=color;ob.rotation_euler=(-ob.location).to_track_quat('-Z','Y').to_euler()
    light((-5,-9,16),2100,(1,.86,.61),12)
    light((9,-2,15),950,(.72,.87,1),10)
    bpy.ops.mesh.primitive_plane_add(size=200,location=(0,0,-.226))
    ob=bpy.context.object;ob.name='Studio floor'
    floor=bpy.data.materials.new('Sage ground');floor.diffuse_color=(.17,.23,.186,1)
    floor.use_nodes=True
    floor.node_tree.nodes.get('Principled BSDF').inputs['Base Color'].default_value=floor.diffuse_color
    ob.data.materials.append(floor)
    bpy.ops.object.camera_add(location=(12,-26,15))
    cam=bpy.context.object;sc.camera=cam
    cam.rotation_euler=(Vector((0,0,2.1))-cam.location).to_track_quat('-Z','Y').to_euler()
    cam.data.type='ORTHO';cam.data.ortho_scale=27.8
    coords=[(-8.3,1.55),(0,1.55),(8.3,1.55),(-4.42,-6.55),(4.42,-6.55),(0,8.28)]
    for col,(u,v) in zip(kits,coords):
        spin=math.atan2(12,26)
        for ob in col.objects:
            ob.location=(u*cos(spin)-v*sin(spin),u*sin(spin)+v*cos(spin),0)
            if col==kits[-1]:ob.rotation_euler.z=spin
    sc.render.filepath=str(HERE/'Overview.png')
    bpy.context.preferences.filepaths.save_version=0
    bpy.ops.wm.save_as_mainfile(filepath=str(HERE/'Village.blend'),compress=True)
    bpy.ops.render.render(write_still=True)
kits=[]
for i in range(3):house(i)
ruin();shrine();rampart()
export()
preview()
