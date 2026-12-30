"""Regalia for ERA's existing animated models. Run from Blender --background.

Local design coordinates are (right, up, forward), in metres relative to the
joint in the prefab. Blender stores (right, -forward, up). Preview offsets
never enter the exported asset. One object per socket and one face material
per triangle, including its sRGB colour and metal/smoothness coefficients.
"""
from pathlib import Path
import math
import struct
import json
import bpy
import bmesh
from mathutils import Vector

source = Path(__file__).resolve().parent
repo = source.parents[1]
output = repo / 'Assets/Era/Resources/Creatures034/Regalia.bytes'
bpy.ops.wm.read_factory_settings(use_empty=True)
scene = bpy.context.scene
scene.unit_settings.system = 'METRIC'
bpy.context.preferences.filepaths.save_version = 0

sides = (-1, 1)
steel, slate, dark, silver = '566477', '3C4757', '262934', 'AAB7BB'
bronze, brass, gold, ash = '8C5D3C', 'CCA659', 'E3C47B', 'D8D1B4'
red, clay, russet, hide = '833D35', 'B56340', '733F2F', '573929'
forest, olive, moss, mint = '355C4C', '76874E', '93AB61', '9DE3C9'
indigo, grape, violet = '3A3956', '673E60', 'A677A9'
iron = {steel, slate, silver, bronze, brass, gold}
paints = {}
pieces = []
collections = {}
pi = math.pi


def color(code):
    if code not in paints:
        m = bpy.data.materials.new('ERA / ' + code)
        def linear(x):
            return x / 12.92 if x <= .04045 else ((x + .055) / 1.055) ** 2.4
        m.diffuse_color = [linear(v / 255) for v in bytes.fromhex(code)] + [1.0]
        m.metallic = .32 if code in iron else 0
        m.roughness = .62 if code in iron else .87
        paints[code] = m
    return paints[code]


def to_blender(v):
    x, y, z = v
    return x, -z, y


class Socket:
    def __init__(self, role, bone='body', origin=(0, 0, 0)):
        self.role, self.bone, self.origin = role, bone, origin
        self.v, self.f, self.c = [], [], []
        pieces.append(self)
        if role not in collections:
            collection = bpy.data.collections.new(role)
            scene.collection.children.link(collection)
            collections[role] = collection

    def rings(self, levels, material, trim=None):
        """Join closed, explicitly dimensioned cross-sections into a solid."""
        n = len(levels[0])
        base = len(self.v)
        for level in levels:
            assert len(level) == n
            self.v += [to_blender(point) for point in level]
        self.f.append(tuple(range(base, base+n)))
        self.c.append(material)
        for j in range(len(levels)-1):
            start = base + j*n
            for i in range(n):
                a, b = start+i, start+(i+1)%n
                self.f.append((a, b, b+n, a+n))
                self.c.append(trim.get(j, material) if trim else material)
        last = base+n*(len(levels)-1)
        self.f.append(tuple(range(last, last+n)))
        self.c.append(material)

    def form(self, x, z, profile, mat, n=10, trim=None):
        # y, horizontal radius, depth and optional offsets along x and z
        rings = []
        for y, rx, rz, *offset in profile:
            dx, dz = (offset + [0, 0])[:2]
            rings.append([(x + dx + rx * math.sin((i+.5)*2*pi/n), y,
                           z + dz + rz * math.cos((i+.5)*2*pi/n)) for i in range(n)])
        self.rings(rings, mat, trim)

    def ridge(self, points, depth, mat, highlight=None):
        # Convex-front panels with bevelled edges, sculpted to follow the chest.
        center = sum((Vector(p) for p in points), Vector()) / len(points)
        levels = [[Vector(p)-Vector((0,0,depth)) for p in points], points,
                  [center.lerp(Vector(p), .80) + Vector((0,0,depth*.34)) for p in points]]
        self.rings(levels, mat, {1:highlight or mat})

    def spine(self, a, b, r, tip, mat, n=5):
        d = (Vector(b)-Vector(a)).normalized()
        u = d.orthogonal().normalized()
        v = d.cross(u)
        self.rings([[Vector(p)+radius*(math.sin(i*2*pi/n)*u + math.cos(i*2*pi/n)*v)
                     for i in range(n)] for p, radius in [(a,r),(b,tip)]], mat)

    def cut(self, a, b, w, mat, edge=None, d=.05):
        # A broad angled leaf / quill / crystal with an intentional centre ridge.
        a, b = Vector(a), Vector(b)
        side = Vector((b.y-a.y, a.x-b.x, 0)).normalized()
        middle = a.lerp(b, .43)
        points = [a, middle + side*w, b, middle - side*w]
        self.ridge(points, d, mat, edge)

    def brooch(self,x,y,z,w,gem,frame=brass):
        self.cut((x,y-w*1.35,z),(x,y+w*1.35,z),w,frame,gold,.04)
        self.cut((x,y-w*.92,z+.028),(x,y+w*.92,z+.028),w*.62,gem,d=.025)

    def build(self):
        mesh = bpy.data.meshes.new(self.role + ' / ' + self.bone)
        mesh.from_pydata(self.v, [], self.f)
        palette = list(dict.fromkeys(self.c))
        for code in palette:
            mesh.materials.append(color(code))
        for f, code in zip(mesh.polygons, self.c):
            f.material_index = palette.index(code)
        bm = bmesh.new()
        bm.from_mesh(mesh)
        bmesh.ops.recalc_face_normals(bm, faces=list(bm.faces))
        assert all(e.is_manifold for e in bm.edges), mesh.name
        assert all(f.calc_area()>1e-8 for f in bm.faces), mesh.name
        bm.to_mesh(mesh)
        bm.free()
        mesh.update()
        mesh.calc_loop_triangles()
        obj = bpy.data.objects.new(mesh.name, mesh)
        collections[self.role].objects.link(obj)
        index = list(collections).index(self.role)
        obj.location = Vector(to_blender(self.origin)) + Vector(((index%6)*3.1,-(index//6)*4.1,0))
        obj['role'],obj['socket'] = self.role,self.bone
        obj['Preview only'] = 'Display spacing and parent joint position excluded on export'
        return obj


def pauldron(piece, side, x, y, z, size, metal, band, gem=None):
    """Overlapping shells with darker undersides and a separate fastener."""
    x *= side
    for j in (0,1):
        radius=size*(.87+.13*j)
        base=y+(j-.9)*size*.36
        piece.form(x,z,[(base-.26*size,radius,radius*.92),
                          (base-.11*size,radius*1.02,radius*.95),
                          (base+.26*size,radius*.87,radius*.84),
                          (base+.54*size,radius*.48,radius*.45,-side*size*.10)],
                   metal if j else slate,8,{0:band})
    if gem:
        piece.brooch(x, y, z+size*.94, size*.18, gem, band)


def collar(piece,y,w,depth,cloth,lining):
    piece.form(0,0,[(y-.12,w*.80,depth*.95),(y-.078,w,depth),
                    (y+.035,w*.97,depth),(y+.105,w*.72,depth*.82)],
               cloth,12,{0:lining})
    for side in sides:
        piece.ridge([(side*.04,y-.17,depth*.92),(side*w*.91,y-.045,depth*.51),
                    (side*w*.78,y+.03,depth*.69),(0,y-.06,depth*1.08)],.048,cloth,lining)


def sash(piece,y,w,z,cloth,lining):
    # Split pennants. Preserve the open space above the knees on biped enemies.
    for side in sides:
        x = w*side
        piece.ridge([(0,y,z),(x,y+.035,z*.81),(x*.88,y-w*1.05,z*.92),
                     (x*.35,y-w*(1.60 if side==1 else 1.4),z*1.08),
                     (side*.022,y-w*.88,z*1.13)],.045,cloth,lining)


# A masked harlequin and a wolf stalker use the tailored humanoid skeleton.
j = Socket('Wisp','chest',(0,1.52,0))
collar(j,.085,.36,.308,'DCD0A7',brass)
for k in range(12):
    a=2*pi*k/12
    j.cut((.28*math.sin(a),.12,.24*math.cos(a)),
          (.45*math.sin(a),-.076,.34*math.cos(a)),.067,
          [red,ash,indigo,ash][k%4],brass,.045)
j.brooch(0,-.055,.33,.083,'6AC6BD')
w = Socket('Stalker','chest',(0,1.52,0))
collar(w,.025,.355,.281,hide,bronze)
for s in sides:
    for n in range(4):
        w.cut((s*(.15+.04*n),.12-.022*n,.075-.09*n),
              (s*(.34+.055*n),-.22+.09*n,.18-.105*n),.108,
              ['C6B190','998471','776857','5B5049'][n],d=.098)
    w.spine((s*.19,.01,.255),(s*.075,-.194,.266),.049,.009,ash,6)
w.brooch(0,-.107,.285,.063,'AA4837',bronze)

# Four undead combat roles. Older prefabs combine the skull into the torso
# at import, so the helmet uses the same body socket, not an empty skull pivot.
for kind in ['Skeleton','SkeletonArcher','Revenant','Necromancer']:
    c=Socket(kind)
    colour={'Skeleton':russet,'SkeletonArcher':forest,'Revenant':'762D33','Necromancer':grape}[kind]
    if kind=='Skeleton':
        collar(c,1.48,.315,.217,colour,clay)
        c.form(0,-.01,[(1.83,.237,.213),(1.86,.24,.221),(1.951,.195,.19),
                     (2.018,.09,.115)],slate,10,{0:bronze})
        c.ridge([(-.028,1.87,.195),(0,1.766,.227),(.028,1.87,.195),
                 (.025,1.972,.14),(-.025,1.972,.14)],.031,steel,silver)
        sash(c,.96,.197,.191,colour,clay)
        c.brooch(0,1.345,.235,.052,ash,bronze)
    elif kind=='SkeletonArcher':
        collar(c,1.49,.318,.24,colour,olive)
        c.form(0,-.015,[(1.826,.252,.232),(1.874,.248,.232),
             (1.96,.208,.184), (2.043,.096,.088,.034,-.02)],forest,10,{0:brass})
        for i in range(3):
            c.cut((.15,1.894,-.04),(.24+.09*i,2.29-.068*i,-.168),.055,
                  [ash,clay,red][i],d=.052)
        c.brooch(.38,1.23,.287,.13,forest)
        sash(c,.975,.21,.19,forest,olive)
    elif kind=='Revenant':
        c.form(0,0,[(1.81,.238,.218),(1.855,.247,.226),(1.957,.228,.201),
                     (2.05,.112,.145)],steel,8,{0:brass})
        for s in sides:
            c.ridge([(s*.246,1.86,.061),(s*.158,1.85,.20),
                     (s*.137,1.587,.212),(s*.24,1.656,.068)],.043,slate,bronze)
            c.spine((s*.143,1.935,-.004),(s*.342,2.115,-.041),.08,.043,bronze)
            c.spine((s*.342,2.115,-.041),(s*.313,2.299,.03),.045,.009,ash)
            c.cut((0,1.16,.306),(s*.309,1.49,.153),.079,slate,brass,.071)
        c.brooch(0,1.32,.306,.105,'BD5543')
        sash(c,1.02,.224,.266,colour,bronze)
    else:
        collar(c,1.488,.36,.261,indigo,brass)
        for s in sides:
            c.ridge([(s*.27,1.845,.02),(s*.155,1.966,.158),
                    (s*.209,1.669,.177),(s*.32,1.513,.025)],.076,grape,brass)
            c.ridge([(s*.164,1.1,.145),(s*.318,.274,.388),
                     (s*.101,.128,.541),(s*.035,1.07,.162)],.043,grape,bronze)
            c.spine((s*.17,1.917,0),(s*.352,2.211,-.108),.052,.008,brass)
        c.brooch(0,1.335,.263,.083,'B790ED')
    c.form(0,0,[(.874,.292,.195),(.917,.318,.201),(.978,.306,.19)],hide,10,{0:bronze})
    if kind!='Revenant': c.brooch(0,.931,.211,.059,colour,bronze)
    for s in sides:
        if s==1 and kind in ('Skeleton','SkeletonArcher'): continue
        a=Socket(kind,'Arm / '+str(s),(s*.35,1.48,0))
        pauldron(a,s,.03,0,0,.225 if kind=='Revenant' else .167,steel if kind!='Necromancer' else indigo,
                 brass if kind!='Skeleton' else bronze)
        a.form(s*.089,.051,[(-.636,.083,.061),(-.594,.092,.075),
               (-.488,.105,.098),(-.462,.103,.096)],hide,8,{0:bronze,2:bronze})

# A distinct upper silhouette, waist and hand guard for each heavy attacker.
for role,cloth,band in [('Brute','85563B',bronze),('Ogre','624239',brass),('OgreShaman','375C55',ash)]:
    o=Socket(role)
    o.form(0,.02,[(.96,.736,.529),(1.02,.755,.535),(1.32,.709,.505),
                  (1.58,.697,.452),(1.79,.746,.418),(1.918,.50,.345)],cloth,12,{0:band,4:hide})
    sash(o,.858,.368,.54,cloth,band)
    o.brooch(0,.913,.586,.122,slate if role!='OgreShaman' else mint,band)
    for s in sides:
        a=Socket(role,'Arm / '+str(s),(s*.72,1.72,0))
        a.form(s*.19,.053,[(-.839,.273,.246),(-.771,.283,.259),
                  (-.584,.288,.278),(-.523,.279,.259)],hide,8,{0:band,2:band})
        if role=='Brute' and s==1: continue
        pauldron(a,s,.081,.013,0,.387,steel if role=='Ogre' else cloth,band,slate)
        if role=='Ogre':
            a.spine((s*.18,.12,0),(s*.375,.475,.027),.143,.016,ash,7)
        if role=='OgreShaman':
            for n in range(3):
                a.cut((s*.23,.02,.025-n*.073),(s*(.65-n*.08),.3+n*.12,-n*.128),
                      .093,[olive,forest,moss][n],d=.098)
    if role=='Brute':
        # Brow scarf tied behind the ear, asymmetrical double strap.
        o.form(0,.071,[(2.214,.38,.322),(2.251,.378,.317),
                (2.342,.315,.291)],red,10,{0:clay})
        o.cut((.24,2.258,-.076),(.496,2.52,-.193),.084,red,d=.07)
        o.ridge([(-.544,1.737,.333),(-.427,1.847,.345),(.211,1.38,.522),
                 (.453,1.041,.46),(.281,1.011,.54),(.046,1.318,.542)],.071,hide,bronze)
        o.brooch(-.094,1.503,.523,.104,steel)
    elif role=='Ogre':
        # Iron helmet, riveted breastplate, bone tusk rims.
        o.form(0,.07,[(2.208,.405,.341),(2.263,.421,.361),
                     (2.39,.357,.301),(2.5,.185,.19)],slate,10,{0:brass})
        for s in sides:
            o.spine((s*.295,2.365,.04),(s*.476,2.519,.024),.108,.066,bronze,7)
            o.spine((s*.476,2.519,.024),(s*.522,2.781,.131),.068,.011,ash,7)
            o.ridge([(s*.003,1.579,.46),(s*.538,1.792,.324),
                    (s*.572,1.391,.387),(s*.084,1.179,.576)],.11,steel,brass)
        o.brooch(0,1.455,.537,.132,red)
    else:
        for s in sides:
            for n in range(3):
                x=.15+.116*n
                o.spine((s*x,1.792,.42-n*.042),
                        (s*(x+.045),1.348+n*.111,.561-n*.047),.075,.012,ash,6)
            o.spine((s*.12,2.24,.135),(s*.315,2.605,.124),.033,.014,brass,7)
            o.cut((s*.175,2.321,.14),(s*.448,2.823,.059),.096,forest,olive,.07)
        o.brooch(0,1.546,.513,.156,'76D1B6')
        o.brooch(0,2.413,.423,.127,'76D1B6')

# The dome slimes wear very different growths. Cobalt fin fans split into
# paired spears, while the lime variant has ochre, bulb-tipped spore pods.
for role in ('Slime','AcidSlime'):
    g=Socket(role)
    acid=role=='AcidSlime'
    for s in sides:
        for k in range(3):
            x=s*(.11+.172*k)
            a=(x,1.092-.083*k,-.045*k)
            b=(x*1.52,1.441-.102*k,-.116-.019*k)
            if acid:
                g.spine(a,b,.086,.055,'76712C',6)
                g.form(b[0],b[2],[(b[1]-.062,.06,.062),(b[1]+.017,.124,.119),
                       (b[1]+.118,.049,.043)],'D1962B',7,{0:'AD652E'})
            else:
                g.cut(a,b,.102,'3D827B',mint,.105)
        g.cut((s*.353,.555,.65),(s*.587,.719,.528),.068,'DACE6C' if acid else mint,d=.048)
        g.cut((s*.408,.442,.645),(s*.616,.576,.532),.044,'DACE6C' if acid else mint,d=.039)

# Keep the moving hands, shoulder crystals, chest cavity and measured feet
# clear of new meshes on the two imported stone rigs.
for role in ['StoneGolem','CrystalGolem']:
    q=Socket(role,'Torso',(0,1.22,0))
    crystal=role=='CrystalGolem'
    rock='445F86' if crystal else '646753'
    edge='91DFE2' if crystal else bronze
    for s in sides:
        q.ridge([(s*.155,.723,.264),(s*.378,.919,.152),
                 (s*.507,.812,.135),(s*.414,.524,.255),
                 (s*.109,.404,.265)],.098,rock,edge)
        q.spine((s*.131,.412,.255),(s*.406,.581,.281),.042,.016,edge)
        if crystal:
            q.cut((s*.412,.78,-.121),(s*.675,1.176,-.27),.096,'77B7DD',edge,.141)
        else:
            for k in range(3):
                q.cut((s*.273,.797,.248-k*.077),
                      (s*(.495-.092*k),.997+.058*k,.104-.072*k),.071,[moss,olive,forest][k],d=.084)
    h=Socket(role,'Head',(0,2.22,-.02))
    for s in sides:
        if crystal:
            h.cut((s*.126,.286,.021),(s*.285,.555,-.023),.082,'9BDDE8','D2EDDB',.105)
        else:
            h.cut((s*.12,.308,.011),(s*.292,.486,-.037),.074,olive,moss,.089)
    h.brooch(0,.289,.207,.05,edge,rock)

b=Socket('Bat','Head',(0,.59,.03))
for s in sides:
    b.cut((s*.039,.179,.172),(s*.192,.245,.031),.041,'7B363D',clay,.034)
    b.cut((s*.116,.05,.077),(s*.281,-.032,-.023),.065,'642938','A5524E',.074)
b.brooch(0,.215,.157,.046,'BE4542',bronze)
b=Socket('Bat','Body',(0,.38,-.06))
for side in sides:
    b.cut((side*.15,.146,.114),(side*.074,-.193,.114),.069,'653342','9D4746',.06)

g=Socket('Gargoyle')
for s in sides:
    g.spine((s*.203,2.244,.018),(s*.445,2.461,-.017),.13,.078,slate,6)
    g.spine((s*.445,2.461,-.017),(s*.438,2.87,.033),.08,.011,'81858C',6)
    g.cut((s*.069,2.22,.324),(s*.402,2.353,.103),.068,steel,silver,.085)
    g.cut((s*.013,1.197,.427),(s*.486,1.757,.216),.145,slate,bronze,.09)
    g.spine((s*.134,2.029,.282),(s*.119,1.814,.401),.06,.006,ash,6)
    wing=Socket('Gargoyle','Wing / '+str(s),(s*.22,1.4,-.1))
    # Leading-edge structural vanes follow the original wing joint.
    for i in range(5):
        a,b=i*.2,(i+1)*.2
        wing.spine((s*1.3*(.2+a*1.5),.65*math.sin(pi*a),-a*.455),
                   (s*1.3*(.2+b*1.5),.65*math.sin(pi*b),-b*.455),.076,.059,steel,6)
g.brooch(0,1.44,.489,.119,'73C8B0',bronze)


# Bosses keep the imported skeletal heads, attack weapons and original
# antlers, crowns and seals. Each heraldic mantle is shaped for its realm.
for index,(cloth,edge,jewel) in enumerate([
        (indigo,silver,'A9D1BF'),(forest,brass,'B9DA7E'),
        ('873C29',bronze,'F7BB51'),('43657D',silver,'BAF2F1'),
        ('43383B','B57342','FC773D'),('58384F','B38679','D79DBA'),
        ('3F536F',silver,'92D2FF'),('413451',gold,'DB9CE4')]):
    role='Stage'+str(index) if index else 'Warden'
    r=Socket(role,'spine',(0,.598,0))
    # Fitted jacket tucked into the belt, a layered V mantle and a gem clasp.
    r.form(0,0,[(-.087,.243,.201),(-.009,.279,.223),
               (.136,.298,.247),(.317,.375,.235),(.427,.28,.208)],cloth,10,{0:hide})
    collar(r,.361,.423,.283,cloth,edge)
    for s in sides:
        r.ridge([(s*.027,.082,.296),(s*.44,.346,.215),
                (s*.397,.447,.154),(0,.243,.307)],.106,cloth,edge)
        if index in (0,3,7):
            # Layered hanging shards over the outside of the mantle.
            for k in range(3):
                r.cut((s*(.257+k*.085),.369,.105-.081*k),
                      (s*(.355+.167*k),.726+.115*k,-.016-.067*k),
                      .099,[edge,jewel,cloth][k],silver,.088)
        if index in (1,2):
            for k in range(5):
                mat=([olive,forest,moss,olive,forest] if index==1 else
                     [russet,clay,bronze,'BE7B33','D7A242'])[k]
                r.cut((s*(.185+.048*k),.314,.196-.034*k),
                      (s*(.425+.092*k),.57-.082*k,.061-.041*k),.103,mat,edge,.077)
        if index in (4,6):
            pauldron(r,s,.484,.304,0,.313,slate if index==4 else steel,edge,jewel)
            for k in range(2):
                r.cut((s*(.43+.146*k),.472,.083),
                      (s*(.602+.216*k),.716+.132*k,-.095),.084,cloth,edge,.115)
        if index==5:
            for k in range(4):
                r.cut((s*(.151+.062*k),.338,.209-.032*k),
                      (s*(.24+.126*k),-.154+.067*k,.214-.038*k),.114,
                      ['784463','95617F','864F73','4C3949'][k],edge,.077)
    r.brooch(0,.225,.363 if index!=4 else .394,.121,jewel,edge)
    h=Socket(role,'head',(0,1.24,0))
    for s in sides:
        if index==7:
            # Paired swept blades break the profile of the shadow crown.
            for k in range(3):
                h.cut((s*(.33+.061*k),.32+.062*k,-.316),
                      (s*(1.022+.103*k),1.46-.301*k,-.355),
                      .159,[indigo,grape,slate][k],gold,.087)
                h.spine((s*(.478+.075*k),.576+.025*k,-.223),
                        (s*(1.023+.102*k),1.463-.301*k,-.272),.029,.008,gold)
            h.brooch(s*.817,1.083,-.146,.087,jewel)
        if index==5:
            # Drooping flowers and leaves distinguish the marsh queen's hat.
            for n in range(3):
                h.cut((s*.412,.502,.216),(s*(.859+.058*n),.987-.214*n,.194),
                      .104,[forest,olive,'376660'][n],edge,.069)
            h.spine((s*.74,.477,.244),(s*.768,.053,.231),.018,.012,brass)
            h.brooch(s*.768,.038,.238,.089,'72D1B7',edge)
        if index==1:
            for n in range(3):
                h.cut((s*(.415+.077*n),.691+.108*n,-.018),
                      (s*(.805+.04*n),.661+.23*n,.079),.112,[olive,forest,moss][n],brass,.077)
        elif index==2:
            h.spine((s*.433,.728,0),(s*.867,.691,.08),.084,.055,bronze)
            h.spine((s*.867,.691,.08),(s*1.043,.931,.099),.055,.019,ash)
            h.cut((s*.446,.77,.037),(s*.823,.485,.08),.136,clay,brass,.079)
        else:
            # Frame the helmet on the sides without crossing either eye.
            h.cut((s*.307,.234,.089),(s*(.498+.032*index),.737-.047*index,-.089),
                   .122,cloth,edge,.131)
            h.cut((s*.307,.296,.055),(s*.441,-.017,.249),.098,edge,cloth,.078)

# Tailored travelling kit. Design landmarks are expressed in the moving
# joint, so sabatons lift with the toe and the club keeps the strike arc.
def forge_details():
    for role in ('Skeleton','SkeletonArcher','Revenant'):
        plain=role=='Skeleton'
        colour=slate if role=='Revenant' else ('604331' if plain else '354D45')
        body=next(p for p in pieces if p.role==role and p.bone=='body')
        for s in sides:
            l=Socket(role,'Leg / '+str(s),(s*.18,.83,0))
            l.form(0,.068,[(-.799,.083,.167),(-.773,.102,.193),
                           (-.718,.096,.18),(-.671,.081,.099,0,-.061)],
                   colour,8,{0:dark,2:bronze})
            l.form(0,.013,[(-.715,.081,.089),(-.666,.088,.083),
                           (-.502,.092,.096),(-.473,.094,.093)],hide,8,{0:bronze,2:bronze})
            l.ridge([(-.086,-.416,.11),(-.051,-.622,.114),(0,-.682,.122),
                     (.069,-.574,.12),(.09,-.419,.106),(0,-.362,.156)],
                    .062,colour,bronze if plain else brass)
            if role!='Revenant':
                # The fluted breast leaves the ribs visible through the centre.
                body.ridge([(s*.27,1.412,.138),(s*.078,1.318,.214),
                            (s*.087,1.202,.202),(s*.21,1.097,.162),
                            (s*.285,1.224,.134)],.084,colour,bronze)
                body.cut((s*.16,1.851,.155),(s*.225,1.609,.094),.058,colour,brass,.046)
            for k in range(3):
                body.spine((s*(.064+.071*k),.897,.197-.011*k),
                           (s*(.064+.071*k),.897,.219-.011*k),.014,.012,brass,6)
        if role=='Revenant':
            body.cut((0,1.926,.194),(0,2.236,-.14),.115,'612D35',red,.157)
            body.cut((0,1.961,.183),(0,2.376,-.263),.08,red,clay,.081)
        if role=='SkeletonArcher':
            for n in range(4):
                x=-.224-.047*n
                body.spine((-.054,1.103,-.187),(x,1.844+.032*n,-.321),.009,.008,hide,5)
                body.cut((x+.028,1.72+.032*n,-.301),(x-.013,1.885+.032*n,-.327),.025,olive,ash,.013)

    for role in ('Brute','Ogre','OgreShaman'):
        warden=role=='OgreShaman'
        metal=brass if warden else bronze
        coat=forest if warden else '553835' if role=='Brute' else slate
        o=next(p for p in pieces if p.role==role and p.bone=='body')
        # Hewn nose, arching brows, an interrupted lip between the tusks.
        skin='77854D' if warden else '827241'
        o.form(0,.388,[(1.989,.105,.065),(2.025,.127,.106),
                       (2.083,.081,.078),(2.194,.036,.027)],skin,8,{0:'544631'})
        o.spine((-.163,1.942,.464),(.16,1.942,.464),.014,.016,'382B26',6)
        for s in sides:
            o.cut((s*.037,2.143,.399),(s*.306,2.228,.294),.05,'3A3326',hide,.031)
            o.spine((s*.049,2.023,.473),(s*.075,2.027,.478),.017,.014,'382B26',6)
            o.cut((s*.191,1.946,.417),(s*.282,1.66,.443),.121,coat,metal,.078)
            o.spine((s*.201,1.887,.392),(s*.204,1.928,.392),.073,.063,metal,8)
            l=Socket(role,'Leg / '+str(s),(s*.32,.72,0))
            l.form(0,.159,[(-.728,.239,.358),(-.685,.282,.39),(-.577,.284,.39),
                           (-.513,.272,.375),(-.414,.219,.225,0,-.094)],
                   '55382C',10,{0:dark,2:bronze})
            l.form(0,.035,[(-.5,.216,.224),(-.441,.259,.26),
                           (-.274,.25,.259),(-.215,.264,.258)],coat,8,{0:hide,2:metal})
            l.ridge([(-.203,-.279,.196),(0,-.49,.288),(.203,-.279,.196),
                     (.148,-.145,.24),(0,-.099,.248),(-.148,-.145,.24)],.128,coat,metal)
            l.brooch(0,-.256,.295,.052,mint if warden else slate,metal)
            for i in range(3):
                o.spine((s*(.211+.129*i),.954,.511-.026*i),
                        (s*(.211+.129*i),.954,.544-.026*i),.026,.018,metal,7)
        if warden:
            for n in range(-2,3):
                o.cut((.096*n,1.94,.399),(.118*n,1.482+abs(n)*.116,.507),.109,
                      ['423739','664B39','473335'][abs(n)],bronze,.091)
        else:
            arm=next(p for p in pieces if p.role==role and p.bone=='Arm / 1')
            arm.form(.23,.16,[(-.275,.194,.201),(-.212,.27,.25),(-.17,.304,.278),
                            (.043,.376,.326),(.109,.38,.34),(.337,.389,.325),(.397,.367,.311),
                            (.547,.267,.24),(.604,.156,.198)],slate,8,{1:brass,3:bronze,5:bronze,7:steel})
            for k in range(8):
                a=pi*k/4
                x,z=math.sin(a),math.cos(a)
                arm.spine((.23+.32*x,.225,.16+.291*z),
                          (.23+.446*x,.231,.16+.388*z),.058,.026,brass,6)

    for piece in pieces:
        if piece.bone!='spine' or not piece.role.startswith('Stage'):continue
        n=int(piece.role[5:])-1
        tint=[forest,'7B3D2D','37596F',slate,'663753','364568','392843'][n]
        piping=[brass,bronze,silver,'C47447','B18581',silver,gold][n]
        # A separate tail profile and shoulder train for each realm.
        for s in sides:
            for k in range(3):
                low=-.37-.084*k-.10*(n%3)
                piece.ridge([(s*(.08+.107*k),.297,-.21),
                             (s*(.23+.128*k),.307,-.16),
                             (s*(.452+.129*k),low+.128,-.345),
                             (s*(.27+.11*k),low,-.425)],.056,tint,piping)
            piece.cut((s*.073,.034,.261),(s*.227,-.318,.291),.088,tint,piping,.051)
            for k in range(3):
                x=s*(.143+k*.074)
                piece.spine((x,.212+k*.044,.258),(x,.219+k*.044,.323-.013*k),.018,.014,piping,7)
forge_details()

def bake():
    objects=[piece.build() for piece in pieces]
    assert len(collections)==23
    data=bytearray(struct.pack('<4sH',b'EC34',len(pieces)))
    stats={}
    for part,obj in zip(pieces,objects):
        for text in (part.role,part.bone):
            name=text.encode('ascii')
            assert len(name)<128
            data.extend(bytes([len(name)])+name)
        mesh=obj.data
        tris=mesh.loop_triangles
        data.extend(struct.pack('<H',len(tris)))
        count=stats.setdefault(part.role,{'triangles':0,'sockets':[]})
        count['triangles']+=len(tris)
        count['sockets'].append(part.bone)
        for tri in tris:
            mat=mesh.materials[tri.material_index]
            data.extend(bytes.fromhex(mat.name.split()[-1]))
            data.extend(struct.pack('BB',round((1-mat.roughness)*255),round(mat.metallic*255)))
            positions=[]
            for vertex in tri.vertices:
                x,y,z=mesh.vertices[vertex].co
                pos=[round(v*10000) for v in (x,z,-y)]
                data.extend(struct.pack('<3h',*pos))
                positions.append(Vector(pos))
            a,b,c=positions
            assert (b-a).cross(c-a).length>0,(obj.name,tri.index)
    output.parent.mkdir(exist_ok=True,parents=True)
    output.write_bytes(data)
    (source/'inventory.json').write_text(json.dumps(stats,indent=2)+'\n',encoding='utf8')
    bpy.ops.wm.save_as_mainfile(filepath=str(source/'Regalia.blend'),compress=True)
    print('ERA_REGALIA',len(collections),len(objects),len(data),sum(s['triangles'] for s in stats.values()))


if __name__=='__main__':
    bake()
