"""
Génère la pièce de l'expérience : un coude de tuyauterie en fonte (creux), à brides percées inégales,
avec une nervure percée sur l'extérieur du cintrage (inspiré d'un coude à brides en fonte ductile).
Sortie : Assets/CEIM/Models/Coude.obj (mètres, pivot au centre de l'encombrement, un seul matériau 'Fonte').

Usage (depuis la racine du projet) :  python Tools/coude_obj.py

Une seule orientation correcte : les deux brides sont différentes (diamètre et nombre de trous) ;
il ne reste qu'une symétrie miroir (plan du coude), qui n'est pas une rotation.
Toutes les arêtes extérieures sont chanfreinées (pas d'arête vive).
"""
import math
import os

# ---------------- Dimensions (mètres) ----------------
BEND_ANGLE_DEG = 90.0     # angle du coude (90° ; 45° pour un coude « 1/8 »)
TUBE_RADIUS = 0.020       # tube : Ø extérieur 4 cm
BORE_RADIUS = 0.015       # alésage : Ø intérieur 3 cm (paroi de 5 mm)
BEND_RADIUS = 0.045       # rayon de cintrage, mesuré sur l'axe du tube
LEG_A = 0.045             # tube droit côté grande bride (jusqu'à la face extérieure de la bride)
LEG_B = 0.035             # tube droit côté petite bride
FLANGE_THICKNESS = 0.010

FLANGE_A_RADIUS = 0.045   # grande bride : Ø 9 cm
FLANGE_A_HOLES = 8
FLANGE_A_HOLE_CIRCLE = 0.034   # rayon du cercle de perçage
FLANGE_A_HOLE_RADIUS = 0.004

FLANGE_B_RADIUS = 0.036   # petite bride : Ø 7,2 cm
FLANGE_B_HOLES = 6
FLANGE_B_HOLE_CIRCLE = 0.0275
FLANGE_B_HOLE_RADIUS = 0.003

RIB_THICKNESS = 0.006     # nervure dans le plan du coude, sur l'extérieur du cintrage
RIB_REACH = 0.028         # dépassement de la nervure au-delà du tube
RIB_TIP_RADIUS = 0.009    # arrondi de la pointe
RIB_HOLE_RADIUS = 0.0045  # trou au centre de l'arrondi
RIB_SPAN = 0.64           # part du cintrage occupée par la base de la nervure (0..1)

BEVEL = 0.0015            # chanfrein des arêtes
SEGMENTS = 48             # facettes autour du tube (multiple du nombre de trous de chaque bride)
HOLE_SEGMENTS = 16        # facettes autour d'un trou
BEND_STEPS = 24           # pas le long du cintrage

OUTPUT = os.path.join(os.path.dirname(__file__), "..", "Assets", "CEIM", "Models", "Coude.obj")
MAT = "Fonte"


# ---------------- Petits outils vectoriels ----------------
def add(a, b): return (a[0] + b[0], a[1] + b[1], a[2] + b[2])
def sub(a, b): return (a[0] - b[0], a[1] - b[1], a[2] - b[2])
def mul(a, s): return (a[0] * s, a[1] * s, a[2] * s)
def dot(a, b): return a[0] * b[0] + a[1] * b[1] + a[2] * b[2]
def cross(a, b): return (a[1] * b[2] - a[2] * b[1], a[2] * b[0] - a[0] * b[2], a[0] * b[1] - a[1] * b[0])
def norm(a):
    l = math.sqrt(dot(a, a))
    return mul(a, 1.0 / l)
def lerp(a, b, t): return add(a, mul(sub(b, a), t))


class Mesh:
    def __init__(self):
        self.v, self.n, self.f = [], [], []

    def vertex(self, p, nrm):
        self.v.append(p)
        self.n.append(norm(nrm))
        return len(self.v) - 1

    def tri(self, a, b, c):
        # Oriente le triangle du côté de la normale des sommets (vers l'extérieur de la matière).
        fn = cross(sub(self.v[b], self.v[a]), sub(self.v[c], self.v[a]))
        if dot(fn, add(add(self.n[a], self.n[b]), self.n[c])) < 0:
            b, c = c, b
        self.f.append((a, b, c))

    def strip(self, ring1, ring2, closed=True):
        n = len(ring1)
        for i in range(n if closed else n - 1):
            j = (i + 1) % n
            self.tri(ring1[i], ring2[i], ring2[j])
            self.tri(ring1[i], ring2[j], ring1[j])


def basis(axis):
    """Deux vecteurs perpendiculaires à l'axe (le premier dans le plan du coude quand l'axe y est)."""
    a = norm(axis)
    ref = (0, 0, 1) if abs(a[2]) < 0.9 else (1, 0, 0)
    u = norm(cross(a, ref))
    return u, cross(a, u)


def zipper(mesh, outer, inner, center2d, to3d, normal):
    """Remplit la surface plane entre une boucle extérieure et un trou (boucles 2D vues depuis center2d)."""
    def ang(p): return math.atan2(p[1] - center2d[1], p[0] - center2d[0])

    def unwrap(loop):
        if sum(math.remainder(ang(loop[(i + 1) % len(loop)]) - ang(loop[i]), 2 * math.pi)
               for i in range(len(loop))) < 0:
            loop = loop[::-1]
        out, prev = [], None
        for p in loop:
            a = ang(p)
            if prev is not None:
                while a < prev: a += 2 * math.pi
            out.append((a, p))
            prev = a
        return out

    O = unwrap(outer)
    H = unwrap(inner)
    # Le trou commence au premier point d'angle >= celui du premier point extérieur.
    a0 = O[0][0]
    H = [(a - 2 * math.pi * math.floor((a - a0) / (2 * math.pi)), p) for a, p in H]
    H.sort(key=lambda t: t[0])
    O.append((O[0][0] + 2 * math.pi, O[0][1]))
    H.append((H[0][0] + 2 * math.pi, H[0][1]))
    vo = [mesh.vertex(to3d(p), normal) for _, p in O]
    vh = [mesh.vertex(to3d(p), normal) for _, p in H]
    i = j = 0
    while i < len(O) - 1 or j < len(H) - 1:
        if j == len(H) - 1 or (i < len(O) - 1 and O[i + 1][0] <= H[j + 1][0]):
            mesh.tri(vo[i], vh[j], vo[i + 1]); i += 1
        else:
            mesh.tri(vo[i], vh[j], vh[j + 1]); j += 1


def circle2d(c, r, n, start=0.0):
    return [(c[0] + r * math.cos(start + 2 * math.pi * k / n), c[1] + r * math.sin(start + 2 * math.pi * k / n)) for k in range(n)]


# ---------------- Axe du coude ----------------
A = math.radians(BEND_ANGLE_DEG)
Z = (0.0, 0.0, 1.0)
T_A = (0.0, 1.0, 0.0)                      # tangente de la branche A (vers le cintrage)
T_B = (-math.sin(A), math.cos(A), 0.0)     # tangente de la branche B (en sortant du cintrage)
START = (BEND_RADIUS, 0.0, 0.0)            # début du cintrage
END = (BEND_RADIUS * math.cos(A), BEND_RADIUS * math.sin(A), 0.0)
FACE_A = sub(START, mul(T_A, LEG_A))       # centre de la face extérieure de la grande bride
FACE_B = add(END, mul(T_B, LEG_B))         # centre de la face extérieure de la petite bride


def axis_path(cut_a, cut_b):
    """Points (centre, tangente) de l'axe, en partant à cut_a de la face A et en s'arrêtant à cut_b de la face B."""
    path = [(add(FACE_A, mul(T_A, cut_a)), T_A), (START, T_A)]
    for i in range(1, BEND_STEPS + 1):
        t = A * i / BEND_STEPS
        path.append(((BEND_RADIUS * math.cos(t), BEND_RADIUS * math.sin(t), 0.0), (-math.sin(t), math.cos(t), 0.0)))
    path.append((sub(FACE_B, mul(T_B, cut_b)), T_B))
    return path


def tube_surface(mesh, radius, cut, inward):
    prev = None
    for c, t in axis_path(cut, cut):
        side = cross(t, Z)
        ring = []
        for k in range(SEGMENTS):
            phi = 2 * math.pi * k / SEGMENTS
            radial = add(mul(side, math.cos(phi)), mul(Z, math.sin(phi)))
            ring.append(mesh.vertex(add(c, mul(radial, radius)), mul(radial, -1 if inward else 1)))
        if prev is not None:
            mesh.strip(prev, ring)
        prev = ring


def revolve(mesh, origin, axis, profile, flip=False):
    """Surface de révolution ; profile = [(rayon, hauteur)], normale (dh, -dr) vers l'extérieur (ou l'inverse si flip)."""
    a = norm(axis)
    u, w = basis(a)
    for (r1, h1), (r2, h2) in zip(profile, profile[1:]):
        nr, nh = (h2 - h1), -(r2 - r1)
        if flip: nr, nh = -nr, -nh
        rings = []
        for (r, h) in ((r1, h1), (r2, h2)):
            ring = []
            for k in range(SEGMENTS):
                phi = 2 * math.pi * k / SEGMENTS
                radial = add(mul(u, math.cos(phi)), mul(w, math.sin(phi)))
                ring.append(mesh.vertex(add(add(origin, mul(a, h)), mul(radial, r)), add(mul(radial, nr), mul(a, nh))))
            rings.append(ring)
        mesh.strip(rings[0], rings[1])


def flange(mesh, face_center, outward, radius, holes, hole_circle, hole_radius):
    """Bride percée : couronne chanfreinée, deux faces planes percées, trous traversants."""
    b, T = BEVEL, FLANGE_THICKNESS
    a = norm(outward)
    u, w = basis(a)
    origin = sub(face_center, mul(a, T))  # face intérieure (côté coude), hauteur 0 ; face extérieure : hauteur T

    revolve(mesh, origin, a, [(radius - b, 0.0), (radius, b), (radius, T - b), (radius - b, T)])
    revolve(mesh, origin, a, [(BORE_RADIUS, T - b), (BORE_RADIUS + b, T)], flip=True)  # chanfrein de l'alésage

    def to3d(h):
        return lambda p: add(add(origin, mul(a, h)), add(mul(u, p[0]), mul(w, p[1])))

    per = SEGMENTS // holes
    for k in range(holes):
        a0, a1 = 2 * math.pi * k / holes, 2 * math.pi * (k + 1) / holes
        am = (a0 + a1) / 2  # trous de part et d'autre du plan du coude
        hc = (hole_circle * math.cos(am), hole_circle * math.sin(am))
        hole = circle2d(hc, hole_radius, HOLE_SEGMENTS, am)
        for h, r_in, nsign in ((0.0, TUBE_RADIUS, -1), (T, BORE_RADIUS + b, 1)):
            angles = [2 * math.pi * (k * per + j) / SEGMENTS for j in range(per + 1)]
            outer = [((radius - b) * math.cos(t), (radius - b) * math.sin(t)) for t in angles]
            inner = [(r_in * math.cos(t), r_in * math.sin(t)) for t in reversed(angles)]
            zipper(mesh, outer + inner, hole, hc, to3d(h), mul(a, nsign))
        # paroi du trou (normale vers le centre du trou)
        rings = []
        for h in (0.0, T):
            ring = []
            for p in hole:
                ring.append(mesh.vertex(to3d(h)(p), add(mul(u, hc[0] - p[0]), mul(w, hc[1] - p[1]))))
            rings.append(ring)
        mesh.strip(rings[0], rings[1])


def rib(mesh):
    """Nervure plane (plan du coude) sur l'extérieur du cintrage, pointe arrondie percée."""
    b, half = BEVEL, RIB_THICKNESS / 2
    mid = A / 2
    t1, t2 = mid - A * RIB_SPAN / 2, mid + A * RIB_SPAN / 2
    root_r = BEND_RADIUS + (TUBE_RADIUS + BORE_RADIUS) / 2   # base cachée dans la paroi du tube
    tip_c_r = BEND_RADIUS + TUBE_RADIUS + RIB_REACH - RIB_TIP_RADIUS
    cc = (tip_c_r * math.cos(mid), tip_c_r * math.sin(mid))
    rho = RIB_TIP_RADIUS

    def tangent(e, pick_smaller_angle):
        dx, dy = e[0] - cc[0], e[1] - cc[1]
        d = math.hypot(dx, dy)
        base, off = math.atan2(dy, dx), math.acos(rho / d)
        cands = [base + off, base - off]
        pts = [(cc[0] + rho * math.cos(q), cc[1] + rho * math.sin(q)) for q in cands]
        key = lambda i: math.atan2(pts[i][1], pts[i][0])
        i = min(range(2), key=key) if pick_smaller_angle else max(range(2), key=key)
        return cands[i]

    root = [(root_r * math.cos(t), root_r * math.sin(t)) for t in
            [t1 + (t2 - t1) * k / 16 for k in range(17)]]
    q1, q2 = tangent(root[0], True), tangent(root[-1], False)
    # arc de la pointe de q1 à q2, en passant par l'extérieur (direction 'mid')
    while q2 < q1: q2 += 2 * math.pi
    if not (q1 <= mid <= q2 or q1 <= mid + 2 * math.pi <= q2):
        q2 -= 2 * math.pi
    tip = [(cc[0] + rho * math.cos(q1 + (q2 - q1) * k / 16), cc[1] + rho * math.sin(q1 + (q2 - q1) * k / 16)) for k in range(17)]
    outline = root + tip[::-1]  # base (t1 → t2), puis la pointe de q2 à q1 : boucle fermée
    # sens trigonométrique
    area = sum(outline[i][0] * outline[(i + 1) % len(outline)][1] - outline[(i + 1) % len(outline)][0] * outline[i][1]
               for i in range(len(outline)))
    if area < 0: outline = outline[::-1]
    n = len(outline)

    def out_normal(i):  # normale 2D vers l'extérieur (boucle trigonométrique : à droite du sens de parcours)
        p0, p1 = outline[i - 1], outline[(i + 1) % n]
        dx, dy = p1[0] - p0[0], p1[1] - p0[1]
        l = math.hypot(dx, dy)
        return (dy / l, -dx / l)

    nrm2 = [out_normal(i) for i in range(n)]
    inset = [(p[0] - nm[0] * b, p[1] - nm[1] * b) for p, nm in zip(outline, nrm2)]
    hole = circle2d(cc, RIB_HOLE_RADIUS, HOLE_SEGMENTS)

    for zz, s in ((half, 1), (-half, -1)):
        zipper(mesh, inset, hole, cc, lambda p, zz=zz: (p[0], p[1], zz), (0, 0, s))
    # bord : chanfrein haut, côté, chanfrein bas
    layers = [(inset, half, 1), (outline, half - b, 0), (outline, -half + b, 0), (inset, -half, -1)]
    rings = []
    for pts, zz, s in layers:
        ring = [mesh.vertex((p[0], p[1], zz), (nm[0], nm[1], s)) for p, nm in zip(pts, nrm2)]
        rings.append(ring)
    for r1, r2 in zip(rings, rings[1:]):
        mesh.strip(r1, r2)
    # paroi du trou
    rings = []
    for zz in (half, -half):
        rings.append([mesh.vertex((p[0], p[1], zz), (cc[0] - p[0], cc[1] - p[1], 0)) for p in hole])
    mesh.strip(rings[0], rings[1])


def main():
    m = Mesh()
    tube_surface(m, TUBE_RADIUS, FLANGE_THICKNESS, inward=False)   # extérieur : entre les faces intérieures des brides
    tube_surface(m, BORE_RADIUS, BEVEL, inward=True)               # alésage : jusqu'aux chanfreins des faces extérieures
    flange(m, FACE_A, mul(T_A, -1), FLANGE_A_RADIUS, FLANGE_A_HOLES, FLANGE_A_HOLE_CIRCLE, FLANGE_A_HOLE_RADIUS)
    flange(m, FACE_B, T_B, FLANGE_B_RADIUS, FLANGE_B_HOLES, FLANGE_B_HOLE_CIRCLE, FLANGE_B_HOLE_RADIUS)
    rib(m)

    lo = [min(p[i] for p in m.v) for i in range(3)]
    hi = [max(p[i] for p in m.v) for i in range(3)]
    c = tuple((lo[i] + hi[i]) / 2 for i in range(3))
    m.v = [sub(p, c) for p in m.v]

    os.makedirs(os.path.dirname(OUTPUT), exist_ok=True)
    with open(OUTPUT, "w", encoding="ascii") as f:
        f.write("# Coude de tuyauterie en fonte a brides percees inegales (Tools/coude_obj.py). Unites : metres.\n")
        f.write("o Coude\n")
        for p in m.v:
            f.write(f"v {p[0]:.6f} {p[1]:.6f} {p[2]:.6f}\n")
        for n in m.n:
            f.write(f"vn {n[0]:.5f} {n[1]:.5f} {n[2]:.5f}\n")
        f.write(f"usemtl {MAT}\n")
        for a, b, cc in m.f:
            f.write(f"f {a+1}//{a+1} {b+1}//{b+1} {cc+1}//{cc+1}\n")
    size = [hi[i] - lo[i] for i in range(3)]
    print(f"Coude.obj : {len(m.v)} sommets, {len(m.f)} triangles, "
          f"encombrement {size[0]*100:.1f} x {size[1]*100:.1f} x {size[2]*100:.1f} cm")


if __name__ == "__main__":
    main()
