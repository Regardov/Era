"""Facial planes and travelling clothes for the three playable rigs.

Coordinates are local to the individual source models. Each lens has its own
sloped face following the cheek plane. The thin folding eyelid is recessed
into the head in its rest pose and is raised by the Blink morph at runtime.
"""
from math import sin, cos, pi


def finish(name, api):
    panel = api['panel']
    tube = api['tube']
    loft = api['loft']
    flake = api['flake']
    jewel = api['jewel']
    brass, sun = 'C28D48', 'F3CC7A'
    ink = '2D242B'
    head = 'head' if name == 'Echo' else 'Head'
    if name == 'Ember':
        eye, width, tall, iris, skin = (.051, -.104, 1.571), .032, .0165, '247458', 'DEAB83'
        mouth = (.027, -.109, 1.481)
        incline = .29
    elif name == 'Lumen':
        eye, width, tall, iris, skin = (.041, -.124, 1.799), .022, .0095, 'A05222', 'D29879'
        mouth = (.021, -.130, 1.749)
        incline = .09
    else:
        eye, width, tall, iris, skin = (.065, -.137, 1.967), .042, .0185, '267674', 'C78C66'
        mouth = (.039, -.134, 1.826)
        incline = .075

    for side in (-1, 1):
        cx, cy, cz = eye
        def plane(u, v, depth):
            x = cx + width*u
            z = cz + v*tall + incline*width*u
            fall = (.37 if name == 'Echo' else .095) * width*u + .15*(z-cz)
            return side*x, cy+fall-depth, z

        def lens(label, points, depth, colour):
            panel(label, [plane(u, v, depth) for u, v in points], .012 if label == 'Eyeliner' else .003, colour, head)

        def inset(label, x, v, radius, depth, colour):
            lens(label, [(x+cos(i*pi/4)*radius*tall/width, v+sin(i*pi/4)*radius)
                         for i in range(8)], depth, colour)

        lens('Eyeliner', [(-1,.11),(-.56,.86),(.57,1.02),(1.21,.69),
                          (.82,-.51),(.36,-.9),(-.68,-.76)], .0004, ink)
        lens('Eye / almond', [(-.89,.10),(-.41,.63),(.43,.69),(.94,.47),
                             (.62,-.52),(-.5,-.69)], .0018, 'F4E6C7')
        inset('Iris', -.06, -.014, .748, .0031, iris)
        inset('Pupil', -.068, .081, .487, .0045, '192127')
        inset('Catchlight', -.165, .323, .195, .0057, 'FFF4D8')
        lens('Lower eyelid', [(-.62,-.79),(.34,-.92),(.84,-.51),
                              (.43,-1.13),(-.39,-1.09)], .001, 'A55D49')
        # Unity moves only these rear faces forwards, leaving original lashes,
        # skin and weapon attachments in their own animation channels.
        lens('Blink / skin', [(-1.17,.23),(-.7,1.04),(.57,1.17),(1.38,.67),
                              (.75,-1.09),(-.32,-1.12),(-.81,-.78)], -.029, skin)
        lens('Blink / lash', [(-.95,-.14),(.0,-.52),(.97,-.09),(.67,-.56),
                              (-.07,-.74),(-.68,-.48)], -.027, ink)
        if name != 'Lumen':
            # Small downward strokes carry the class colours to the cheekbones.
            a = .059 if name == 'Ember' else .083
            y = -.107 if name == 'Ember' else -.116
            z = 1.542 if name == 'Ember' else 1.923
            flake('Cheek / marking', (side*a, y, z), (side*(a-.014), y-.004, z-.019),
                  .0045, 'AC6647' if name == 'Ember' else '8C5140', head)

    # Close-fitted brow sockets and a continuous bridge taper to the tip.
    if name == 'Echo':
        for s in (-1, 1):
            panel('Temple / cheek plane', [(s*x,y,z) for x,y,z in [
                  (.016,-.140,1.982),(.062,-.131,1.989),(.116,-.11,1.981),
                  (.107,-.117,1.949),(.070,-.122,1.926),(.025,-.14,1.944)]],
                  .044, skin, head)
            panel('Brow / peak', [(s*x,y,z) for x,y,z in [
                  (.022,-.14,1.992),(.058,-.132,2.001),(.113,-.106,2.003),
                  (.090,-.12,1.996),(.028,-.142,1.984)]], .031, ink, head)
        loft('Face / sculpted bridge',[(0,-.139,1.883,.016,.008),
             (0,-.144,1.896,.026,.018),(0,-.148,1.905,.023,.023),
             (0,-.134,1.956,.012,.017),(0,-.122,1.984,.011,.012)],skin,head,8)
    elif name == 'Ember':
        loft('Face / sculpted bridge',[(0,-.103,1.501,.011,.006),
             (0,-.11,1.512,.014,.017),(0,-.108,1.524,.012,.017),
             (0,-.092,1.575,.010,.011)],skin,head,8)

    w, y, z = mouth
    panel('Lip / shadow', [(-w,y+.002,z+.004), (-w*.27,y,z+.003),
                           (0,y,z+.002), (w*.34,y,z+.003), (w,y+.002,z+.006),
                           (w*.39,y,z-.003), (-w*.21,y,z-.003)],
          .020, '793B39', head)
    panel('Lip / light', [(-w*.54,y+.001,z-.004),(w*.47,y+.001,z-.004),
                          (w*.18,y+.002,z-.009),(-w*.25,y+.002,z-.008)],
          .020, 'BB7357', head)

    if name == 'Ember':
        # The folded edge follows the actual corners around the hood opening.
        brim = [( .012,-.245,1.705),(.088,-.200,1.685),(.143,-.146,1.623),
                (.141,-.108,1.527),(.092,-.121,1.433),(.002,-.149,1.402)]
        for s, suffix in ((1,'L'),(-1,'R')):
            path = [(s*x,y-.002,z) for x,y,z in brim]
            if s < 0:
                path[0] = (.012,-.247,1.705)
            tube('Hood / rolled moss welt', path, [.007,.007,.0065,.006,.006,.004],
                 '859357', 'Head', 6)
            tube('Hood / embroidered vein',[(s*.026,-.231,1.715),
                 (s*.095,-.182,1.691),(s*.147,-.137,1.635)],
                 [.0028,.0032,.0014], sun,'Head',5)
            # Wrapped gaiters follow the shin angle. Instep and heel stay
            # independent from the shin during ankle roll.
            loft('Gaiter / calf',[(s*.21,-.004,.166,.043,.051),
                 (s*.182,-.006,.29,.054,.062),(s*.17,-.005,.354,.056,.069)],
                 '55352C','Shin.'+suffix,9)
            for i,z in enumerate([.174,.244,.335]):
                x = .223-.215*(z-.105)
                rx = .048+.005*i
                loft('Gaiter / binding',[(s*x,-.003,z,rx,rx*1.25),
                    (s*(x-.004),-.003,z+.017,rx,rx*1.25)],
                    brass if i==2 else '9C6240','Shin.'+suffix,9,s*.23)
            flake('Gaiter / seam',(s*.171,-.077,.323),(s*.211,-.062,.172),.007,
                  'AC7647','Shin.'+suffix)
            jewel('Gaiter / button',(s*.197,-.072,.246),.012,'846146','Shin.'+suffix)
            tube('Boot / tongue',[(s*.23,-.046,.075),(s*.237,-.095,.072),
                 (s*.239,-.125,.059)],[.016,.015,.008],'74432E','Foot.'+suffix,6)
            y = -.163 if s>0 else -.05
            loft('Glove / bound wrist',[(s*.24,y,.887,.046,.048),
                 (s*.238,y+.009,.903,.046,.049)],'9E6441','Hand.'+suffix,8)
            # The right-hand fingers retain their grip and draw rotation.
            for j in range(3):
                x = s*(.225+j*.014)
                tube('Glove / finger',[(x,y-.035,.866),(x,y-.047,.84),
                    (x,y-.04,.82)],[.009,.008,.006],'453234','Fingers.'+suffix,5)
        jewel('Hood / arrow',(0,-.245,1.700),.012,'82B381','Head')
        # Separate ribs of leather around the quiver, joined at both bands.
        tube('Quiver / spine',[(-.245,.418,1.409),(-.18,.407,1.176),
             (-.093,.393,.913)],[.009,.010,.008],'56312B','QuiverAttach',6)
        for t in (0,1,2):
            x = -.218+t*.047
            z = 1.324-t*.151
            flake('Quiver / carved leaf',(x,.416-t*.005,z),(x+.063,.406-t*.005,z+.055),
                  .012,'CA9050','QuiverAttach')
        return

    if name == 'Echo':
        for s, side in ((-1,'l'),(1,'r')):
            # Broad turned-down boots with brass points and visible buckles.
            loft('Greave / facing',[(s*.14,.005,.187,.116,.113),
                 (s*.14,.002,.233,.123,.123),(s*.14,.002,.338,.118,.121)],
                 '493531','lowerleg.'+side,10)
            loft('Greave / leather',[(s*.14,.004,.229,.124,.125),
                 (s*.14,.004,.258,.125,.126)],'89583B','lowerleg.'+side,10,s*.12)
            jewel('Greave / buckle',(s*.183,-.118,.252),.021,'604132','lowerleg.'+side)
            tube('Boot / vamp',[(s*.036,-.104,.097),(s*.092,-.133,.138),
                 (s*.155,-.142,.14),(s*.229,-.103,.104)],
                 [.013,.015,.014,.011],'82513B','foot.'+side,6)
            # Fingerless glove wraps articulated hands without masking the fingers.
            tube('Wrap / hand',[(s*.812,-.013,1.64),(s*.844,-.016,1.64),
                 (s*.867,-.021,1.64)],[.079,.077,.068],'473333','hand.'+side,9)
            tube('Wrap / tie',[(s*.828,-.014,1.64),(s*.844,-.016,1.64)],
                 .081,'B57D41','hand.'+side,9)
            # Functional tied sash ends clearly terminate above the knees.
            panel('Belt / pouch lid',[(s*.244,-.149,1.04),(s*.371,-.123,1.043),
                 (s*.372,-.129,.971),(s*.312,-.155,.927),(s*.25,-.155,.974)],
                 .077,'6F4536','hips')
            jewel('Belt / pouch stud',(s*.309,-.159,.968),.016,'B27A39','hips')
            tube('Mantle / bound edge',[(s*.146,.194,1.606),(s*.243,.174,1.556),
                 (s*.273,.157,1.465)],.011,'D0994E','chest')
        return

    # Lumen's cut brass brim is a narrow dark rim delineating the ivory hat
    # against the sky. Shape follows the mildly asymmetric crown.
    for s, side in ((1,'L'),(-1,'R')):
        y = -.153 if s>0 else -.045
        loft('Glove / reinforced cuff',[(s*.229,y,1.037,.044,.045),
             (s*.222,y+.008,1.068,.046,.046)],'713A35','Hand.'+side,9)
        loft('Glove / cord',[(s*.228,y,1.043,.046,.047),
             (s*.225,y,1.052,.046,.048)],brass,'Hand.'+side,9)
        flake('Collar / piped sun ray',(s*.016,-.17,1.553),(s*.092,-.138,1.626),
              .009,sun,'Chest')
        for k in range(2):
            flake('Headpiece / folded ribbon',(s*.034,.149,1.99),
                  (s*(.121+.022*k),.17,1.822+.07*k),.03,
                  'AE603C' if k else '782E30','Head')
        jewel('Collar / brass stud',(s*.096,-.131,1.618),.013,'AE6435','Chest')
        tube('Boot / gold cord',[(s*.187,-.081,.115),(s*.222,-.099,.123),
             (s*.269,-.088,.107)],.008,'DA9849','Foot.'+side,6)
    jewel('Headpiece / rear seal',(-.001,.151,1.97),.032,'A44A2F','Head',1)
