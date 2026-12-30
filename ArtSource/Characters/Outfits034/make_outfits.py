import bpy,json,math,sys
from pathlib import Path
from mathutils import Vector
DEST=Path(__file__).resolve().parent
ROOT=DEST.parents[2]
sys.path.insert(0,str(DEST))
from brocade import finish
SOURCES={
    "Ember": "Archer/Archer_Animated.blend",
    "Echo": "Echo/ReleaseV29/Echo_Refined.blend",
    "Lumen": "AuraWeaver/ReleaseV12/AuraWeaver_Lumen_V12.blend",
}
def load(name):
    bpy.ops.wm.open_mainfile(filepath=str(ROOT/'ArtSource/Characters'/SOURCES[name]),load_ui=False,use_scripts=False)
    obs=list(bpy.context.scene.objects)
    rig=max((o for o in obs if o.type=='ARMATURE'),key=lambda o:len(o.data.bones))
    meshes=[o for o in obs if o.type=='MESH' and not o.hide_render and o.find_armature()==rig]
    rig.data.pose_position='REST'
    bpy.context.view_layer.update()
    return rig,meshes

import bmesh,hashlib
from math import cos,sin,pi
sys.path.insert(0,str(ROOT/'ArtSource/CharacterFactory'))
from era_character_factory.render import review_views
from era_character_factory.qa import mesh_report
def linear(h):
    def f(i):
        x=int(h[i:i+2],16)/255
        return x/12.92 if x<=.04045 else ((x+.055)/1.055)**2.4
    return (f(0),f(2),f(4),1)
def paint(m,h):
    m.diffuse_color=linear(h)
    if m.use_nodes:
        for n in m.node_tree.nodes:
            if n.type=='BSDF_PRINCIPLED':
                n.inputs['Base Color'].default_value=m.diffuse_color
                n.inputs['Roughness'].default_value=.82
def mat(h):
    if h not in mats:
        m=mats[h]=bpy.data.materials.new('ERA / '+h)
        paint(m,h)
    return mats[h]

# Closed tailored sections. Bone assignments are expressed in the original rest space.
def shell(label,points,faces,h,bone):
    geo=bpy.data.meshes.new(label)
    geo.from_pydata(points,[],faces)
    geo.materials.append(mat(h))
    bm=bmesh.new();bm.from_mesh(geo)
    bmesh.ops.recalc_face_normals(bm,faces=list(bm.faces))
    bm.to_mesh(geo);bm.free();geo.update()
    o=bpy.data.objects.new(label,geo)
    bpy.context.scene.collection.objects.link(o)
    o.parent=rig;o.matrix_parent_inverse=rig.matrix_world.inverted()
    o.modifiers.new('Original rig','ARMATURE').object=rig
    for v in geo.vertices:
        weights=bone(v.co) if callable(bone) else {bone:1}
        for key,w in weights.items():
            assert rig.data.bones.get(key),key
            if w>0:(o.vertex_groups.get(key) or o.vertex_groups.new(name=key)).add([v.index],w,'REPLACE')
    new.append(o)
    return o

def stitch(label,rows,h,bone):
    count=len(rows[0]); end=count*(len(rows)-1)
    faces=[tuple(range(count)),tuple(range(end,end+count))]
    for j in range(len(rows)-1):
        for i in range(count):
            a=j*count+i;b=j*count+(i+1)%count
            faces.append((a,b,b+count,a+count))
    return shell(label,sum(rows,[]),faces,h,bone)

def loft(label,sections,h,bone,n=12,tilt=0):
    rows=[]
    for x,y,z,rx,ry in sections:
        rows.append([(x+rx*cos(a),y+ry*sin(a),z+tilt*rx*cos(a)) for a in [i*2*pi/n for i in range(n)]])
    return stitch(label,rows,h,bone)

def tube(label,pts,radii,h,bone,n=7):
    points=list(map(Vector,pts));rows=[]
    for i,c in enumerate(points):
        tangent=(points[min(i+1,len(pts)-1)]-points[max(0,i-1)]).normalized()
        u=tangent.cross(Vector((0,1,0)))
        if u.length<.05:u=tangent.cross(Vector((1,0,0)))
        u.normalize(); v=tangent.cross(u)
        radius=radii[i] if isinstance(radii,list) else radii
        rows.append([c+radius*(u*cos(2*pi*j/n)+v*sin(2*pi*j/n)) for j in range(n)])
    return stitch(label,rows,h,bone)

def shield(label,c,rx,ry,rz,h,bone,n=6):
    x,y,z=c
    return loft(label,[(x,y,z-rz,rx*.08,ry*.08),(x,y,z-rz*.25,rx,ry),
                       (x,y,z+rz*.42,rx*.83,ry*.83),(x,y,z+rz,rx*.09,ry*.09)],h,bone,n)
def panel(label,points,depth,h,bone):
    return stitch(label,[points,[(x,y+depth,z) for x,y,z in points]],h,bone)
def jewel(label,c,size,h,bone,side=-1):
    x,y,z=c
    shield(label+' bezel',c,size*.93,size*.45,size*1.21,brass,bone,6)
    shield(label+' cabochon',(x,y+side*size*.35,z+.004),size*.63,size*.42,size*.86,h,bone,5)
def flake(label,a,b,width,h,bone):
    x,y,z=a;X,Y,Z=b
    p=Vector(a);q=Vector(b);t=q-p
    w=Vector((t.z,0,-t.x)).normalized()*width
    m=p.lerp(q,.41)
    shell(label,[p,m+w,q,m-w,m+Vector((0,-width*.7,0)),m+Vector((0,width*.5,0))],
          [(i,(i+1)%4,v) for i in range(4) for v in [4,5]],h,bone)

brass='C28D48';sun='F3CC7A';russet='8B4732';cord='482C29';jade='32A797'
def ember():
    # Paired leather pauldrons with stepped, folded edges and a brass pin.
    for sign,side in [(1,'L'),(-1,'R')]:
        def plates(rows,h):
            loft('Gorget / '+side,[(sign*x,y,z,w,d) for x,y,z,w,d in rows],h,'ShoulderPad.'+side,8,-.25*sign)
        plates([(.206,-.023,1.228,.071,.089),(.196,-.019,1.30,.079,.102),(.171,-.018,1.33,.066,.085)],cord)
        plates([(.20,-.019,1.256,.088,.117),(.20,-.019,1.273,.088,.118)],brass)
        plates([(.20,-.019,1.27,.09,.119),(.185,-.023,1.339,.088,.114),(.166,-.019,1.365,.053,.08),(.153,-.016,1.371,.04,.05)],'845038')
        shield('Cloak stud',(sign*.208,-.139,1.304),.016,.01,.016,sun,'ShoulderPad.'+side)
    # Rust folded cowl with a moss agate clasp. The leafy feather sits behind the ear.
    loft('Double woven collar',[(0,-.013,1.306,.155,.132),(0,-.023,1.329,.188,.155),
        (0,-.02,1.356,.181,.159),(0,-.018,1.39,.153,.136)],'9E4830','Chest',12,-.09)
    loft('Collar welt',[(0,-.021,1.332,.189,.16),(0,-.021,1.342,.188,.162)],'D47944','Chest',12,-.09)
    jewel('Forest seal',(.072,-.174,1.34),.034,jade,'Chest')
    for i,(dx,dy,dz) in enumerate([(-.252,.165,1.805),(-.234,.204,1.744),(-.218,.195,1.685)]):
        flake('Hood / cock feather',(-.153,.014,1.57),(dx,dy,dz),.028,['C9773E','DDA852','884534'][i],'Head')
    jewel('Hat pin',(-.163,-.008,1.596),.023,'549474','Head')
    jewel('Belt buckle',(0,-.157,1.027),.033,'457D6A','Pelvis')
    # Quiver is carried on its own joint. Rings perpendicular to the diagonal opening.
    for i,t in enumerate([.078,.12,.765,.90]):
        cx=-.232+.184*t; z=1.45-.589*t
        loft('Quiver / band',[(cx,.331,z,.126-i*.012,.082-i*.006),
            (cx-.005,.331,z+.019,.125-i*.012,.082-i*.006)],brass if i in (0,3) else cord,'QuiverAttach',10,.315)
    # Inlaid chevron on the back of the cloak. Interpolate the existing cape rows.
    def cape(v):
        a=max(0,min(1,(v.z-.65)/.24))
        side='L' if v.x>0 else 'R'
        edge=min(1,abs(v.x)/.13)
        return {'Cape1.C':a*(1-edge),'Cape2.C':(1-a)*(1-edge),'Cape1.'+side:a*edge,'Cape2.'+side:(1-a)*edge}
    for side in (-1,1):
        flake('Cloak / fern',(0,.286,.575),(side*.141,.28,.777),.023,'97AB78',cape)
        flake('Cloak / fern',(0,.282,.678),(side*.110,.266,.85),.023,'AFBE83',cape)
    flake('Cloak / arrow',(0,.286,.551),(0,.265,.949),.027,brass,cape)

# Echo has a single triangulated surface in Unity. Record matching edit
# operations per named part so the skinned mesh and Blender stay identical.
def tailoring(part):
    if part.startswith(('Sash / hanging','Robe / ivory seam')):return 'sash'
    if part.startswith(('Sleeve /','Leg /','Boot /','Torso /','Shoulder /','Coat /')):return 'cloth'
    if part.startswith('Face / nose'):return 'nose'
    if part.startswith('Face / mouth'):return 'lip'
    if part.startswith(('Eye /','Brow /')):return 'socket'
    return ''

def tailor(obj):
    op=tailoring(obj.name)
    if not op:return
    if op=='cloth':
        for poly in obj.data.polygons:poly.use_smooth=False
        return
    inv=obj.matrix_world.inverted()
    for v in obj.data.vertices:
        p=obj.matrix_world@v.co
        if op=='sash':
            p.z=1.04+(p.z-1.04)*.55
            p.y-=.036
        if op=='nose':
            p.y=-.113+(p.y+.126)*.47
            p.z=1.914+(p.z-1.931)*.72
        if op=='lip':p.y+=.013
        if op=='socket':p.y+=.035
        v.co=inv@p

def echo():
    # An asymmetrical topknot, a copper binding and a small jade comb.
    loft('Hair / twist',[(0,.073,2.079,.071,.061),(0,.132,2.165,.083,.061),
        (0,.156,2.203,.053,.048)],'332430','head',9)
    loft('Hair / crown knot',[(0,.16,2.176,.062,.047),(0,.183,2.21,.098,.091),
        (0,.185,2.265,.088,.079),(0,.169,2.292,.038,.036)],'422D37','head',9,.11)
    loft('Hair / tie',[(0,.126,2.14,.085,.066),(0,.146,2.182,.076,.064)],'A64F2F','head',10)
    loft('Hair / clasp',[(0,.13,2.152,.089,.073),(0,.136,2.165,.087,.07)],brass,'head',10)
    tube('Comb',[(.106,.151,2.133),(-.145,.128,2.197)],.011,brass,'head')
    shield('Comb / jade',(-.15,.128,2.199),.023,.022,.03,jade,'head')
    loft('Headband',[(0,.007,2.004,.193,.19),(0,.009,2.038,.193,.193),
        (0,.011,2.064,.185,.182)],'17444A','head',14,.025)
    loft('Headband / piping',[(0,.007,2.014,.196,.193),(0,.007,2.023,.196,.194)],brass,'head',14,.025)
    jewel('Headband / stone',(0,-.183,2.036),.029,jade,'head')
    # Segmented neck cloth and knotted sash. Sleeve guards follow the real T-pose arm axes.
    loft('Storm cowl',[(0,0,1.595,.239,.176),(0,-.015,1.653,.257,.208),
        (0,-.028,1.704,.204,.174),(0,-.016,1.757,.164,.132)],'154347','chest',14,.08)
    loft('Storm cowl / folded silk',[(0,-.02,1.605,.244,.193),(0,-.031,1.656,.252,.203),
        (0,-.022,1.694,.229,.191)],'2F7773','chest',14,-.095)
    loft('Storm cowl / gold piping',[(0,-.030,1.65,.255,.206),(0,-.030,1.663,.254,.206)],brass,'chest',14,-.095)
    # Beads run from the back of the neck to an asymmetric jade pendant.
    for i in range(17):
        a=i*pi/16
        x=.215*cos(a);y=-.032-.217*sin(a);z=1.656-.225*sin(a)**1.55
        r=.022 if i%4 else .028
        shield('Vow beads',(x,y,z),r,r,r,brass if i%4==0 else '412A24','chest',7)
    jewel('Storm eye',(0,-.254,1.417),.059,jade,'chest')
    for sign,side in [(-1,'l'),(1,'r')]:
        # Stepped vambraces and overlaid leather shells over the tunic.
        def cuff(name,rows,colour):
            rings=[]
            for x,r,z in rows:
                rings.append([(sign*x,r*cos(i*pi/5),z+r*sin(i*pi/5)) for i in range(10)])
            stitch(name+' '+side,rings,colour,'upperarm.'+side)
        cuff('Shoulder / padded leather',[(.245,.143,1.658),(.327,.179,1.647),(.462,.163,1.638),(.48,.146,1.634)],'583632')
        cuff('Shoulder / outer seam',[(.448,.17,1.64),(.464,.167,1.638)],brass)
        cuff('Shoulder / mantle',[(.217,.129,1.663),(.264,.181,1.675),(.331,.191,1.661),(.411,.18,1.644)],'804435')
        cuff('Shoulder / mantle piping',[(.397,.185,1.647),(.414,.183,1.644)],'DBA354')
        cuff('Shoulder / brocade',[(.227,.153,1.68),(.278,.191,1.683),(.344,.2,1.658)],'1B5157')
        tube('Vambrace',[(sign*.59,.001,1.64),(sign*.66,0,1.64),(sign*.741,0,1.64)],
             [.137,.125,.11],'264147','lowerarm.'+side,9)
        tube('Vambrace / lip',[(sign*.595,0,1.64),(sign*.618,0,1.64)],.14,brass,'lowerarm.'+side,9)
        for i,(x,r,h) in enumerate([(.694,.108,cord),(.717,.107,brass),(.793,.098,brass),(.815,.095,cord)]):
            tube('Bracer cuff',[(sign*x,0,1.64),(sign*(x+.015),0,1.64)],r,h,'lowerarm.'+side,10)
        panel('Shoulder shield',[(sign*.277,-.15,1.681),(sign*.39,-.156,1.666),(sign*.439,-.135,1.59),
            (sign*.361,-.17,1.491),(sign*.287,-.166,1.567)],.041,'163E46','upperarm.'+side)
        jewel('Shoulder fastening',(sign*.354,-.189,1.615),.033,'DD9441','upperarm.'+side)
    loft('Crimson woven sash',[(0,0,1.025,.294,.215),(0,-.013,1.092,.296,.22),(0,0,1.132,.285,.215)],'923E34','hips',14,-.064)
    loft('Sash / cord',[(0,-.011,1.057,.30,.228),(0,-.011,1.079,.30,.229)],'D2874F','hips',14,.057)
    jewel('Sash clasp',(-.086,-.227,1.072),.049,'16474D','hips')
    for i,b in enumerate([1,-1]):
        tube('Temple knot',[(.109*b,.19,1.597),(0,.234,1.472),(-.109*b,.199,1.349)],.022,'B6814E','chest')
    for i in range(12):
        a=pi*i/6
        shield('Back prayer wheel',(.138*cos(a),.228,1.471+.138*sin(a)),.026,.018,.026,brass if i%3==0 else '184E50','chest')
    jewel('Jade medallion',(0,.249,1.475),.068,jade,'chest',1)

def lumen():
    # Low, flared wine-red crown ribbon and star-shaped hat clasp.
    loft('Saffron / crown ribbon',[(0,0,1.932,.174,.16),(-.003,0,1.983,.151,.142),
         (-.009,.008,2.012,.145,.132)],'743940','Head',16,.02)
    loft('Saffron / rolled seam',[(0,.001,1.973,.157,.147),(0,.001,1.985,.157,.147)],sun,'Head',16,.02)
    for i in range(8):
        a=i*pi/4
        flake('Sun clasp',(0,-.159,1.974),(.073*sin(a),-.166,1.974+.067*cos(a)),.014,brass if i%2 else sun,'Head')
    jewel('Sun clasp',(0,-.164,1.974),.034,'BD582D','Head')
    # Off-centre feather fan, long drop and a pair of bells on the brim.
    for i,pt in enumerate([(.251,.091,2.232),(.275,.059,2.156),(.251,.024,2.071)]):
        flake('Hat / quill',(.12,-.046,1.953),pt,.031,['743940','AB5241','E0A64E'][i],'Head')
    for side in (-1,1):
        x=.295*side
        tube('Hat / pendant chain',[(x,-.074,1.917),(x,-.076,1.789)],.0065,brass,'Head',5)
        shield('Hat / pendant bell',(x,-.076,1.779),.015,.014,.025,sun,'Head')
        flake('Hat / cut crystal',(x,-.076,1.755),(x,-.077,1.69),.019,'B4523F','Head')
    # Raised edges on layered shoulder shells and inset sun on the rear mantle.
    for side in (-1,1):
        for i,(z,w,h) in enumerate([(1.521,.101,'774434'),(1.548,.109,brass),(1.602,.097,'E6C591')]):
            loft('Folded mantle',[(side*.201,-.019,z,w,.135),(side*.181,-.012,z+.045,w*.93,.129),
                 (side*.154,-.01,z+.073,w*.73,.111)],h,'UpperArm.'+('L' if side>0 else 'R'),9,-side*.44)
    jewel('Cloak / front sun',(0,-.169,1.55),.043,'BF4C25','Chest')
    for i in range(8):
        a=i*pi/4
        flake('Cloak / sundial',(0,.195,1.518),(.127*sin(a),.186,1.518+.119*cos(a)),.018,'884537','Chest')
    jewel('Cloak / rear sun',(0,.207,1.518),.047,sun,'Chest',1)

# Colour assignments use source material names for the two Generic rigs and
# original contiguous face ranges for Echo's single vertex-coloured skin.
def palette(name):
    if name=='Ember':
        return {'hood':'2A5948','hoodDark':'1E3938','hoodLight':'62855D',
          'Scarf green gray':'993F2E','tunic':'557B59','Garment muted brown':'594539',
          'leather':'8B5637','boot':'412F2B','pants':'2A3841','hair':'DCBA77','hairLight':'EFD19A',
          'Metal accent':'C29B60','skin':'DEAB83','linen':'D1BB92','wood':'B87B43','iris':'338367'}
    if name=='Lumen':
        out={'AW_skin':'D29879','AW_amber':'BA6C37','AW_bronze':'A8703A','AW_brown':'623A2A','AW_charcoal':'302937',
            'AW_fold':'A25335','AW_inner':'4D2B3C','AW_leather':'603938','AW_leatherEdge':'B67848',
            'AW_ivory':'EFE1C3','AW_light':'F4E6CF','AW_honey':'DA9751','AW_ochre':'C08A54',
            'AW_sand':'DABB87','AW_hair':'362633','AW_hairPlane':'593745'}
        for i,col in enumerate('F3E2C2 EED8B2 DFC392 DAB889 D7A277 D89749 C78241 BA7039 A96234 984D36 783C36 592D36 3D2834'.split()):
            out['AW_Pixel%02d'%i]=col
        return out
    return {}
echo_dyes=[('Face / planar','C78C66'),('Neck / weighted','C78C66'),('Finger ','C78C66'),
    ('Thumb ','C78C66'),('Ear /','BE7D57'),('Leg /','393339'),('Torso /','21545B'),('Sleeve /','316768'),('Shoulder / layered','407D75'),
    ('Robe / broad','266060'),('Coat /','1D424F'),('Sash / hanging','9A4435'),
    ('Robe / diagonal','E1CAA2'),('Robe / raised','AC803E'),('Hand wraps','D6BC99'),
    ('Robe / brown','AE8146'),('Robe / ivory','C29050'),('Boot / pointed','376B68'),
    ('Sash / shaped','683333'),('Hair /','30202A'),('Neck / standing','E4C798')]
def dye(part):
    return next((h for p,h in echo_dyes if part.startswith(p)),None)

def pack(name):
    ranges=[]
    if name=='Echo':
        catalog=json.loads((DEST.parent/'Echo/ReleaseV29/Echo.era-mesh.json').read_text(encoding='utf8'))
        for p in catalog['parts']:
            col=dye(p['name'])
            op=tailoring(p['name'])
            if col or op:ranges.append(dict(first=p['first'],count=p['count'],hex=col or '',edit=op))
    out=dict(hero=name,palette=[dict(key=k,hex=h) for k,h in colours.items()],ranges=ranges,
        bones=[],vertices=[],triangles=[],sections=[])
    for o in new:
        m=o.data
        m.calc_loop_triangles()
        base=len(out['vertices'])
        out['sections'].append(dict(name=o.name,first=base,count=len(m.vertices),hex=m.materials[0].name[-6:]))
        for v in m.vertices:
            x,y,z=o.matrix_world@v.co
            pos=(x,z,-y) if name=='Echo' else (-x,z,-y)
            links=sorted(((o.vertex_groups[g.group].name,g.weight) for g in v.groups if g.weight>.00001),key=lambda p:-p[1])
            assert len(links)<=4 and abs(sum(w for _,w in links)-1)<.0001
            for b,w in links:
                if b not in out['bones']:out['bones'].append(b)
            out['vertices'].append(dict(p=[round(c,6) for c in pos],j=[out['bones'].index(b) for b,w in links],w=[round(w,6) for b,w in links]))
        for t in m.loop_triangles:
            assert t.area>1e-10,(o.name,t.vertices[:])
            out['triangles'] += [base+i for i in (list(t.vertices) if name=='Echo' else list(reversed(t.vertices)))]
    (DEST/(name+'.json')).write_text(json.dumps(out,separators=(',',':'))+'\n',encoding='utf8')
    return len(out['triangles'])//3

if __name__=='__main__':
    report={}
    for name in SOURCES:
        rig,meshes=load(name)
        rig.animation_data_clear()
        base={b.name:b.matrix_local.copy() for b in rig.data.bones}
        mats={};new=[];colours=palette(name)
        for obj in meshes:
            if name=='Echo':tailor(obj)
            col=dye(obj.name) if name=='Echo' else None
            if col:
                for i in range(len(obj.data.materials)):obj.data.materials[i]=mat(col)
            elif name!='Echo':
                for m in obj.data.materials:
                    if m and m.name in colours:paint(m,colours[m.name])
        {'Ember':ember,'Echo':echo,'Lumen':lumen}[name]()
        finish(name,globals())
        bpy.context.view_layer.update()
        assert base=={b.name:b.matrix_local for b in rig.data.bones}
        result=mesh_report(rig,new)
        assert not any(w['non_normalized'] or w['unweighted'] for w in result['weights'])
        assert not any(m['zero_area_faces'] or not m['finite'] for m in result['meshes'])
        tri=pack(name)
        report[name]=dict(source=SOURCES[name],sourceSha256=hashlib.sha256((ROOT/'ArtSource/Characters'/SOURCES[name]).read_bytes()).hexdigest(),
            bones=len(base),newPieces=len(new),newTriangles=tri,rigUnchanged=True,weightsValid=True)
        print('ERA_WARDROBE',name,tri,flush=True)
        bpy.context.preferences.filepaths.save_version=0
        bpy.ops.wm.save_as_mainfile(filepath=str(DEST/(name+'.blend')),compress=True)
        if '--skip-review' not in sys.argv:
            review_views(rig,meshes+new,ROOT/'Artifacts/Outfits034',name,views=('front','back','side'),resolution=640)
    (DEST/'report.json').write_text(json.dumps(report,indent=2)+'\n',encoding='utf8')
