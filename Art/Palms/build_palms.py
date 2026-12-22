import bpy, bmesh, math, random
from mathutils import Vector, Matrix

# ---------------------------------------------------------------- scene reset
for o in list(bpy.data.objects):
    bpy.data.objects.remove(o, do_unlink=True)
for coll in (bpy.data.meshes, bpy.data.materials, bpy.data.lights, bpy.data.cameras):
    for d in list(coll):
        if d.users == 0: coll.remove(d)

def mat(name, rgb, rough=0.85, emit=None, strength=0.0):
    m = bpy.data.materials.get(name) or bpy.data.materials.new(name)
    m.use_nodes = True
    p = m.node_tree.nodes.get("Principled BSDF")
    p.inputs["Base Color"].default_value = (*rgb, 1)
    p.inputs["Roughness"].default_value = rough
    if emit:
        p.inputs["Emission Color"].default_value = (*emit, 1)
        p.inputs["Emission Strength"].default_value = strength
    m.diffuse_color = (*rgb, 1)
    return m

STYLES = {
    "Desert": dict(
        bark=mat("Desert_Bark", (0.55, 0.44, 0.30)), ring=mat("Desert_BarkRing", (0.40, 0.31, 0.20)),
        leafA=mat("Desert_Leaf", (0.13, 0.40, 0.08)), leafB=mat("Desert_LeafDry", (0.30, 0.50, 0.12)),
        dead=mat("Desert_LeafDead", (0.48, 0.34, 0.17)), fruit=mat("Desert_Dates", (0.62, 0.26, 0.06)),
        fronds=(12, 14), length=(4.2, 4.9), lift=(45, 65), droop=(135, 160), width=0.62, dead_fronds=(2, 4),
        young=5, fruit_kind="dates", height=(5.2, 6.4), lean=(0.6, 1.1), radius=(0.33, 0.17)),
    "Volcanic": dict(
        bark=mat("Volcanic_Bark", (0.06, 0.05, 0.05), rough=0.95),
        ring=mat("Volcanic_Ember", (0.25, 0.05, 0.01), emit=(1.0, 0.22, 0.02), strength=2.2),
        leafA=mat("Volcanic_LeafAsh", (0.24, 0.23, 0.22)), leafB=mat("Volcanic_LeafBurnt", (0.10, 0.08, 0.07)),
        dead=mat("Volcanic_LeafDead", (0.17, 0.14, 0.12)),
        fruit=mat("Volcanic_EmberTip", (0.3, 0.06, 0.01), emit=(1.0, 0.28, 0.03), strength=2.6),
        fronds=(5, 7), length=(2.2, 3.4), lift=(20, 45), droop=(110, 160), width=0.42, dead_fronds=(2, 3),
        young=0, fruit_kind="embers", height=(4.6, 6.0), lean=(0.3, 1.4), radius=(0.34, 0.15)),
}

def new_obj(name, bm, mats, parent):
    me = bpy.data.meshes.new(name)
    bm.to_mesh(me); bm.free()
    for m in mats: me.materials.append(m)
    for p in me.polygons: p.use_smooth = False
    ob = bpy.data.objects.new(name, me)
    bpy.context.scene.collection.objects.link(ob)
    ob.parent = parent
    return ob

def tube(bm, a, b, ra, rb, mi=0, sides=6):
    """Tapered tube from point a to point b (radius ra at a, rb at b)."""
    d = b - a
    rot = d.normalized().to_track_quat("Z", "Y").to_matrix().to_4x4()
    res = bmesh.ops.create_cone(bm, cap_ends=True, segments=sides, radius1=ra, radius2=rb, depth=d.length,
                                matrix=Matrix.Translation((a + b) / 2) @ rot)
    for f in {f for v in res["verts"] for f in v.link_faces}: f.material_index = mi

def frond(bm, top, a, L, lift, droop, width, mi, steps=12, ragged=0.0, rnd=random, tip_mi=None):
    out = Vector((math.cos(a), math.sin(a), 0)); side = Vector((-math.sin(a), math.cos(a), 0))
    rows = []; p = top.copy()
    for s in range(steps + 1):
        u = s / steps
        pitch = lift - droop * (u ** 1.6)
        d = out * math.cos(pitch) + Vector((0, 0, math.sin(pitch)))
        if s: p = p + d * (L / steps)
        w = width * (math.sin(math.pi * min(1, u * 1.15)) ** 0.7) if u < 0.98 else 0.0
        if s % 2: w *= 0.72
        if ragged and rnd.random() < ragged: w *= rnd.uniform(0.1, 0.5)   # torn / burnt gaps
        fold = w * 0.45
        rows.append((bm.verts.new(p + side * w - Vector((0, 0, fold))),
                     bm.verts.new(p + Vector((0, 0, 0.02))),
                     bm.verts.new(p - side * w - Vector((0, 0, fold)))))
    for s in range(steps):
        l0, c0, r0 = rows[s]; l1, c1, r1 = rows[s + 1]
        for q in ((l0, c0, c1, l1), (c0, r0, r1, c1)):
            bm.faces.new(q).material_index = tip_mi if (tip_mi is not None and s >= steps - 3) else mi
    return rows[-1][1].co.copy()

def build(style, seed, origin):
    S = STYLES[style]; R = random.Random(seed)
    root = bpy.data.objects.new(f"Palm_{style}_{seed % 10}", None)
    bpy.context.scene.collection.objects.link(root)
    root.location = origin
    root.rotation_euler = (0, 0, R.uniform(0, 2 * math.pi))
    H = R.uniform(*S["height"]); lean = R.uniform(*S["lean"]); wob = R.uniform(0.1, 0.35)
    r0, r1 = S["radius"]
    def spine(t): return Vector((lean * t * t, wob * math.sin(t * 2.4), H * t))
    def tan(t):
        e = 1e-3; return (spine(t + e) - spine(t - e)).normalized()
    SEG, SIDES = 10, 9
    bm = bmesh.new(); prev = None
    for i in range(SEG):
        for half in (0, 1):
            t = (i + half * 0.9) / SEG
            r = (r0 - (r0 - r1) * t) * (0.8 if half == 0 else 1.0)
            if style == "Volcanic": r *= R.uniform(0.9, 1.08)          # gnarled, scorched
            c, z = spine(t), tan(t)
            x = z.cross(Vector((0, 1, 0))).normalized(); y = z.cross(x)
            ring = [bm.verts.new(c + (x * math.cos(a + i * .35) + y * math.sin(a + i * .35)) * r)
                    for a in (k * 2 * math.pi / SIDES for k in range(SIDES))]
            if prev:
                for k in range(SIDES):
                    f = bm.faces.new((prev[k], prev[(k + 1) % SIDES], ring[(k + 1) % SIDES], ring[k]))
                    # volcanic: only some rings glow, like cracks of embers
                    f.material_index = 1 if (half == 0 and (style != "Volcanic" or R.random() < 0.3)) else 0
            prev = ring
    bm.faces.new(list(reversed(prev)))
    top = spine(1.0); up = tan(1.0)
    # crown: a swollen, tapering cap on the trunk top that the fronds grow out of
    tube(bm, top - up * 0.45, top + up * 0.35, r1 * 1.35, 0.07, mi=0, sides=SIDES)
    tube(bm, top - up * 0.15, top + up * 0.2, r1 * 1.55, r1 * 0.9, mi=0, sides=SIDES)
    trunk = new_obj(root.name + "_Trunk", bm, [S["bark"], S["ring"]], root)

    bm = bmesh.new(); tips = []
    n = R.randint(*S["fronds"])
    for k in range(n):
        a = k * 2 * math.pi / n + R.uniform(-0.08, 0.08)
        tips.append(frond(bm, top + Vector((0, 0, .08)), a, R.uniform(*S["length"]),
                          math.radians(R.uniform(*S["lift"])), math.radians(R.uniform(*S["droop"])),
                          S["width"] * R.uniform(0.85, 1.1), k % 2,
                          ragged=0.3 if style == "Volcanic" else 0.08, rnd=R,
                          tip_mi=3 if (style == "Volcanic" and R.random() < 0.5) else None))
    # dead fronds hanging down against the trunk (the "skirt")
    for k in range(R.randint(*S["dead_fronds"])):
        a = R.uniform(0, 2 * math.pi)
        frond(bm, spine(0.97), a, R.uniform(1.8, 2.6), math.radians(-35),
              math.radians(R.uniform(30, 50)), S["width"] * 0.6, 2, steps=8, ragged=0.25, rnd=R)
    for k in range(S["young"]):
        a = k * 2 * math.pi / max(1, S["young"]) + 0.4
        frond(bm, top, a, 1.3, math.radians(75), math.radians(40), 0.22, 1, steps=6, rnd=R)
    fronds = new_obj(root.name + "_Fronds", bm, [S["leafA"], S["leafB"], S["dead"], S["fruit"]], root)

    bm = bmesh.new()
    if S["fruit_kind"] == "dates":       # date clusters hanging from stalks that come out of the crown
        for k in range(R.randint(2, 3)):
            a = R.uniform(0, 2 * math.pi)
            out = Vector((math.cos(a), math.sin(a), 0))
            p0 = spine(0.95)                                    # starts inside the trunk
            p1 = p0 + out * (r1 + 0.28) + Vector((0, 0, 0.12))  # arches out
            p2 = p1 + out * 0.18 - Vector((0, 0, 0.55))         # and hangs down
            tube(bm, p0, p1, 0.045, 0.035, mi=1, sides=4)
            tube(bm, p1, p2, 0.035, 0.02, mi=1, sides=4)
            for j in range(11):                                 # dates packed around the hanging part
                u = R.uniform(0.15, 1.0)
                c = p1.lerp(p2, u) + Vector((R.uniform(-.09, .09), R.uniform(-.09, .09), 0))
                bmesh.ops.create_icosphere(bm, subdivisions=1, radius=.07, matrix=Matrix.Translation(c))
    if len(bm.verts):
        new_obj(root.name + "_Fruit", bm, [S["fruit"], S["dead"]], root)
    else:
        bm.free()
    return root

# ---------------------------------------------------------------- build the sets
made = []
for i, seed in enumerate((11, 12, 13)):
    made.append(build("Desert", seed, Vector((i * 7.0, 0, 0))))
for i, seed in enumerate((21, 22, 23)):
    made.append(build("Volcanic", seed, Vector((i * 7.0, 40, 0))))

# preview ground (not part of the trees)
G = bpy.data.collections.get("PreviewOnly") or bpy.data.collections.new("PreviewOnly")
if G.name not in bpy.context.scene.collection.children: bpy.context.scene.collection.children.link(G)
def ground(name, rgb, center, rough):
    bm = bmesh.new()
    bmesh.ops.create_grid(bm, x_segments=14, y_segments=8, size=1, matrix=Matrix.Translation(center) @ Matrix.Diagonal((15, 9, 1, 1)))
    r = random.Random(5)
    for v in bm.verts: v.co.z += r.uniform(-.25, .15)
    me = bpy.data.meshes.new(name); bm.to_mesh(me); bm.free()
    me.materials.append(mat(name + "_Mat", rgb, rough))
    for p in me.polygons: p.use_smooth = False
    ob = bpy.data.objects.new(name, me); G.objects.link(ob)
ground("DesertGround", (0.70, 0.55, 0.32), Vector((7, 0, -.05)), 0.9)
ground("VolcanicGround", (0.07, 0.06, 0.06), Vector((7, 40, -.05)), 0.95)

def count(root):
    return sum(len(p.vertices) - 2 for c in root.children if c.type == "MESH" for p in c.data.polygons)
print("OK", [(r.name, count(r)) for r in made])
