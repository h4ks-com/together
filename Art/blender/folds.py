"""Painted fold shading: bakes soft occlusion into each mesh's vertex colours, so creases, seams and the insides of
folds carry a hand-shaded look into the game (the shader tints it violet). No UVs or textures needed."""
import bpy


def bake(objects, distance=0.22, samples=64, floor=0.3, gamma=0.55):
    sc = bpy.context.scene
    prev_engine = sc.render.engine
    sc.render.engine = 'CYCLES'
    try:
        sc.cycles.device = 'CPU'
    except Exception:
        pass
    sc.cycles.samples = samples
    if sc.world:
        sc.world.light_settings.distance = distance
    sc.render.bake.target = 'VERTEX_COLORS'
    bpy.context.view_layer.update()
    done = 0
    for ob in objects:
        me = ob.data
        ca = me.color_attributes.get('Col') or me.color_attributes.new('Col', 'BYTE_COLOR', 'CORNER')
        me.color_attributes.active_color = ca
        me.color_attributes.render_color_index = list(me.color_attributes).index(ca)
        for o in bpy.context.view_layer.objects:
            if o is not None:
                o.select_set(False)
        ob.hide_render = False
        ob.select_set(True)
        bpy.context.view_layer.objects.active = ob
        bpy.ops.object.bake(type='AO', target='VERTEX_COLORS')
        if True:   # open the shadows up: deep folds stay readable, never black
            for d in ca.data:
                v = floor + (1.0 - floor) * (d.color[0] ** gamma)
                d.color = (v, v, v, 1.0)
        soften(ob)
        done += 1
    sc.render.engine = prev_engine
    return done


def soften(ob, passes=2):
    """Blends each vertex's baked shade with its neighbours' so the fold shading reads as brushed-in, not speckled."""
    import bmesh
    bm = bmesh.new()
    bm.from_mesh(ob.data)
    layer = bm.loops.layers.color.get('Col')
    if layer is None:
        bm.free()
        return ob
    val = {v: sum(l[layer][0] for l in v.link_loops) / max(1, len(v.link_loops)) for v in bm.verts}
    for _ in range(passes):
        nxt = {}
        for v in bm.verts:
            nb = [e.other_vert(v) for e in v.link_edges]
            nxt[v] = 0.5 * val[v] + 0.5 * (sum(val[n] for n in nb) / len(nb)) if nb else val[v]
        val = nxt
    for v in bm.verts:
        for l in v.link_loops:
            l[layer] = (val[v], val[v], val[v], 1.0)
    bm.to_mesh(ob.data)
    bm.free()
    return ob
